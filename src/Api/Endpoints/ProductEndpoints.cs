using Api.Mapping;
using CrossApp.Contracts;
using Api.Validation;
using Core.Abstractions;
using Core.Reports;
using Core.Services;
using Infrastructure;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Api.Endpoints;

// Маршрути /api/products. Залежності (ICatalogStore, CatalogService) приходять параметрами делегата з DI.
// Читання йде напряму через сховище, зміни — через CatalogService: там бізнес-правила і подія Changed (тиждень 6).
// Results<…> перелічує всі можливі відповіді — компілятор перевіряє їх, а OpenAPI описує кожну.
public static class ProductEndpoints
{
    public static void MapProducts(this WebApplication app)
    {
        var group = app.MapGroup("/api/products").WithTags("Products");

        // GET /api/products?page=1&pageSize=20&search=…&sort=… — список (тиждень 10: пагінація і пошук;
        // тиждень 12, додаткове завдання 2: сортування на боці Api — sku, name, quantity; мінус спереду — за спаданням)
        group.MapGet("/", Results<Ok<PagedResult<ProductDto>>, ValidationProblem>
            (ICatalogStore store, int page = 1, int pageSize = 20, string? search = null, string? sort = null) =>
            {
                var errors = new Dictionary<string, string[]>();
                if (page < 1) errors["page"] = ["Номер сторінки — від 1."];
                if (pageSize is < 1 or > 100) errors["pageSize"] = ["Розмір сторінки — від 1 до 100."];
                var key = (sort ?? "id").TrimStart('-').ToLowerInvariant();
                if (key is not ("id" or "sku" or "name" or "quantity"))
                    errors["sort"] = ["Сортування: id, sku, name або quantity (мінус спереду — за спаданням)."];
                if (errors.Count > 0) return TypedResults.ValidationProblem(errors);

                var filtered = store.List()
                    .Where(p => string.IsNullOrWhiteSpace(search)
                                || p.Name.Contains(search, StringComparison.OrdinalIgnoreCase)
                                || p.Sku.Contains(search, StringComparison.OrdinalIgnoreCase));
                var descending = sort?.StartsWith('-') == true;
                var sorted = key switch
                {
                    "sku" => descending ? filtered.OrderByDescending(p => p.Sku, StringComparer.Ordinal) : filtered.OrderBy(p => p.Sku, StringComparer.Ordinal),
                    "name" => descending ? filtered.OrderByDescending(p => p.Name, StringComparer.CurrentCulture) : filtered.OrderBy(p => p.Name, StringComparer.CurrentCulture),
                    "quantity" => descending ? filtered.OrderByDescending(p => p.Quantity) : filtered.OrderBy(p => p.Quantity),
                    _ => descending ? filtered.OrderByDescending(p => p.Id, StringComparer.Ordinal) : filtered.OrderBy(p => p.Id, StringComparer.Ordinal)
                };
                var all = sorted.ThenBy(p => p.Id, StringComparer.Ordinal).ToList();   // другий ключ — стабільний порядок сторінок
                var items = all.Skip((page - 1) * pageSize).Take(pageSize).Select(p => p.ToContract()).ToList();
                return TypedResults.Ok(new PagedResult<ProductDto>(items, all.Count, page, pageSize));
            })
            .WithSummary("Список товарів: пагінація, пошук за назвою або SKU, сортування");

        // GET /api/products/low-stock?threshold=5 — варіант «Склад»: дефіцит (звіт тижня 7)
        group.MapGet("/low-stock", Results<Ok<IReadOnlyList<StockLine>>, ValidationProblem>
            (ICatalogStore store, int threshold = 5) =>
                threshold < 0
                    ? TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["threshold"] = ["Поріг не може бути від'ємним."] })
                    : TypedResults.Ok(ReportService.LowStock(store.List(), threshold)))
            .WithSummary("Товари із залишком менше порогу");

        // GET /api/products/{id}
        group.MapGet("/{id}", Results<Ok<ProductDto>, NotFound>
            (string id, ICatalogStore store) =>
                store.GetById(id) is { } found
                    ? TypedResults.Ok(found.ToContract())
                    : TypedResults.NotFound())
            .WithName("GetProduct")
            .WithSummary("Товар за id");

        // POST /api/products — 201 Created + заголовок Location
        group.MapPost("/", Results<Created<ProductDto>, ValidationProblem>
            (SaveProductRequest request, CatalogService catalog) =>
            {
                var created = catalog.Add(request.Sku, request.Name, request.Unit, request.Quantity);
                return TypedResults.Created($"/api/products/{created.Id}", created.ToContract());
            })
            .WithValidation<SaveProductRequest>()
            .WithSummary("Створити товар");

        // PUT /api/products/{id} — повна заміна (ідемпотентна)
        group.MapPut("/{id}", Results<Ok<ProductDto>, NotFound, ValidationProblem>
            (string id, SaveProductRequest request, CatalogService catalog) =>
                catalog.Replace(id, request.Sku, request.Name, request.Unit, request.Quantity) is { } replaced
                    ? TypedResults.Ok(replaced.ToContract())
                    : TypedResults.NotFound())
            .WithValidation<SaveProductRequest>()
            .WithSummary("Замінити товар");

        // DELETE /api/products/{id} — 204 No Content або 404
        group.MapDelete("/{id}", Results<NoContent, NotFound>
            (string id, CatalogService catalog) =>
                catalog.Remove(id)
                    ? TypedResults.NoContent()
                    : TypedResults.NotFound())
            .WithSummary("Видалити товар");

        // GET /api/products/{id}/batches — тиждень 11: журнал надходжень товару (зв'язок 1:N, таблиця Batches)
        group.MapGet("/{id}/batches", Results<Ok<IReadOnlyList<BatchDto>>, NotFound>
            (string id, ICatalogStore store, BatchJournal journal) =>
            {
                if (store.GetById(id) is null) return TypedResults.NotFound();
                IReadOnlyList<BatchDto> batches = journal.ForProduct(id)
                    .Select(b => new BatchDto(b.Id, b.Amount, b.ReceivedAt))
                    .ToList();
                return TypedResults.Ok(batches);
            })
            .WithSummary("Партії надходжень товару");

        // POST /api/products/{id}/receive і /issue — прихід і видача.
        // Видача понад залишок — DomainException, яку ApiExceptionHandler перетворює на 409 Conflict (додаткове завдання 3)
        group.MapPost("/{id}/receive", Results<Ok<ProductDto>, NotFound, ValidationProblem, ProblemHttpResult>
            (string id, StockChangeRequest request, CatalogService catalog) =>
            {
                if (catalog.Find(id) is null) return TypedResults.NotFound();
                catalog.Receive(id, request.Quantity);
                return TypedResults.Ok(catalog.Find(id)!.ToContract());
            })
            .WithValidation<StockChangeRequest>()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithSummary("Прихід товару");

        group.MapPost("/{id}/issue", Results<Ok<ProductDto>, NotFound, ValidationProblem, ProblemHttpResult>
            (string id, StockChangeRequest request, CatalogService catalog) =>
            {
                if (catalog.Find(id) is null) return TypedResults.NotFound();
                catalog.Issue(id, request.Quantity);
                return TypedResults.Ok(catalog.Find(id)!.ToContract());
            })
            .WithValidation<StockChangeRequest>()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithSummary("Видача товару (409, якщо понад залишок)");
    }
}
