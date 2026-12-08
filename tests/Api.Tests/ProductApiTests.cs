using System.Net;
using System.Net.Http.Json;
using System.Text;
using Core.Abstractions;
using Core.Domain;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Api.Tests;

// Інтеграційні тести (тиждень 10, додаткове завдання 4). WebApplicationFactory<Program> піднімає весь Api в пам'яті
// (без реального порту) з тим самим конвеєром: маршрути, валідація, обробник винятків, DI.
// Тиждень 11: кожен тест отримує ВЛАСНИЙ тимчасовий файл SQLite (ApiFactory) — робоча src/Api/data/app.db
// не змінюється, тести не залежать один від одного; файл видаляється після тесту.
public class ProductApiTests
{
    private sealed record ProductResponse(string Id, string Sku, string Name, string Unit, int Quantity);
    private sealed record BatchResponse(int Id, int Amount, DateTimeOffset ReceivedAt);

    // Api на окремій тимчасовій БД. Рядок підключення перекривається через конфігурацію — так само,
    // як це зробила б змінна середовища ConnectionStrings__AppDb
    public sealed class ApiFactory(string? dbPath = null) : WebApplicationFactory<Program>
    {
        public string DbPath { get; } = dbPath ?? Path.Combine(Path.GetTempPath(), $"crossapp-api-{Guid.NewGuid():N}.db");
        public bool DeleteOnDispose { get; init; } = dbPath is null;

        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
            builder.UseSetting("ConnectionStrings:AppDb", $"Data Source={DbPath}");

        public void Migrate()
        {
            using var scope = Services.CreateScope();
            scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.Migrate();
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (DeleteOnDispose)
            {
                SqliteConnection.ClearAllPools();   // SQLite тримає файл відкритим у пулі з'єднань
                foreach (var file in new[] { DbPath, DbPath + "-wal", DbPath + "-shm" })
                {
                    File.Delete(file);
                }
            }
        }
    }

    private static object Body(string sku = "SKU-T1", string name = "Тестовий товар", string unit = "шт", int quantity = 10) =>
        new { sku, name, unit, quantity };

    [Fact]   // POST дає 201, GET за отриманим Location — 200 з тими самими даними
    public async Task Post_Returns201_AndGetByLocation_Returns200()
    {
        using var api = new ApiFactory();
        using var client = api.CreateClient();

        var post = await client.PostAsJsonAsync("/api/products", Body());

        Assert.Equal(HttpStatusCode.Created, post.StatusCode);
        Assert.NotNull(post.Headers.Location);
        var created = await post.Content.ReadFromJsonAsync<ProductResponse>();

        var get = await client.GetAsync(post.Headers.Location);

        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        Assert.Equal(created, await get.Content.ReadFromJsonAsync<ProductResponse>());
    }

    [Fact]   // валідація: 400 зі словником помилок за полями
    public async Task Post_InvalidFields_Returns400_WithFieldErrors()
    {
        using var api = new ApiFactory();
        using var client = api.CreateClient();

        var response = await client.PostAsJsonAsync("/api/products", Body(sku: "", unit: "", quantity: -1));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal(new[] { "Quantity", "Sku", "Unit" }, problem.Errors.Keys.Order());
    }

    [Fact]   // «quantity»: "abc" — тіло не розібралося, але це 400, а не 500
    public async Task Post_WrongFieldType_Returns400()
    {
        using var api = new ApiFactory();
        using var client = api.CreateClient();
        using var content = new StringContent("""{"sku":"S","name":"N","unit":"шт","quantity":"abc"}""", Encoding.UTF8, "application/json");

        var response = await client.PostAsync("/api/products", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]   // PUT з порожньою назвою — 400; PUT з коректними даними — 200 і новий стан
    public async Task Put_ValidatesAndReplaces()
    {
        using var api = new ApiFactory();
        using var client = api.CreateClient();

        var bad = await client.PutAsJsonAsync("/api/products/P-001", Body(name: ""));
        var ok = await client.PutAsJsonAsync("/api/products/P-001", Body(name: "Молоко 3.2%", quantity: 99));

        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var replaced = await ok.Content.ReadFromJsonAsync<ProductResponse>();
        Assert.Equal(new ProductResponse("P-001", "SKU-T1", "Молоко 3.2%", "шт", 99), replaced);
    }

    [Fact]   // DELETE — 204, повторний GET — 404, повторний DELETE — 404
    public async Task Delete_ThenGet_Returns404()
    {
        using var api = new ApiFactory();
        using var client = api.CreateClient();

        var delete = await client.DeleteAsync("/api/products/P-002");
        var get = await client.GetAsync("/api/products/P-002");
        var again = await client.DeleteAsync("/api/products/P-002");

        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);
    }

    [Fact]   // додаткове завдання 3: DomainException (видача понад залишок) — 409 Conflict з ProblemDetails
    public async Task Issue_MoreThanStock_Returns409()
    {
        using var api = new ApiFactory();
        using var client = api.CreateClient();

        var response = await client.PostAsJsonAsync("/api/products/P-008/issue", new { quantity = 1000 });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Contains("Не можна видати", problem!.Detail);
    }

    [Fact]   // додаткове завдання 1: пагінація і пошук
    public async Task GetList_Paginates()
    {
        using var api = new ApiFactory();
        using var client = api.CreateClient();

        var page = await client.GetFromJsonAsync<PageResponse>("/api/products?page=2&pageSize=3&search=кг");

        Assert.NotNull(page);
        Assert.Equal(5, page.Total);
        Assert.Equal(new[] { "P-011", "P-015" }, page.Items.Select(i => i.Id));
    }

    [Fact]   // неочікуваний виняток — 500 у форматі ProblemDetails, без stack trace і без тексту винятку
    public async Task UnexpectedException_Returns500_WithoutDetails()
    {
        using var api = new ApiFactory();
        using var factory = api.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.AddScoped<ICatalogStore, ThrowingStore>()));
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/products");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.DoesNotContain("Exception", body);
        Assert.DoesNotContain("секретний", body);
    }

    [Fact]   // OpenAPI і Scalar — лише в Development
    public async Task Production_HidesOpenApiAndScalar()
    {
        using var api = new ApiFactory();
        using var factory = api.WithWebHostBuilder(b => b.UseEnvironment("Production"));
        using var client = factory.CreateClient();
        using (var scope = factory.Services.CreateScope())   // у Production міграції не застосовуються автоматично
        {
            scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.Migrate();
        }

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/openapi/v1.json")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/scalar/v1")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/products/P-001")).StatusCode);
    }

    // ===== Тиждень 11: SQLite =====

    [Fact]   // дані переживають «перезапуск»: друга фабрика (новий процес Api) на тому самому файлі БД бачить запис
    public async Task Data_SurvivesRestart()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"crossapp-api-{Guid.NewGuid():N}.db");
        try
        {
            string id;
            using (var first = new ApiFactory(dbPath))
            using (var client = first.CreateClient())
            {
                var post = await client.PostAsJsonAsync("/api/products", Body(sku: "SKU-PERSIST", name: "Цемент М400", unit: "мішок", quantity: 40));
                id = (await post.Content.ReadFromJsonAsync<ProductResponse>())!.Id;
            }

            using var second = new ApiFactory(dbPath);
            using var client2 = second.CreateClient();
            var found = await client2.GetFromJsonAsync<ProductResponse>($"/api/products/{id}");

            Assert.Equal(new ProductResponse(id, "SKU-PERSIST", "Цемент М400", "мішок", 40), found);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            foreach (var file in new[] { dbPath, dbPath + "-wal", dbPath + "-shm" })
            {
                File.Delete(file);
            }
        }
    }

    [Fact]   // повторний артикул — керована помилка 409, а не 500 з «UNIQUE constraint failed»
    public async Task Post_DuplicateSku_Returns409()
    {
        using var api = new ApiFactory();
        using var client = api.CreateClient();

        var response = await client.PostAsJsonAsync("/api/products", Body(sku: "SKU-101"));   // SKU-101 уже є в БД

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.DoesNotContain("UNIQUE", await response.Content.ReadAsStringAsync());
    }

    [Fact]   // зв'язок 1:N: прихід записує партію в таблицю Batches, звичайний PUT — ні
    public async Task Receive_RecordsBatch_ButPutDoesNot()
    {
        using var api = new ApiFactory();
        using var client = api.CreateClient();

        await client.PostAsJsonAsync("/api/products/P-003/receive", new { quantity = 15 });
        await client.PostAsJsonAsync("/api/products/P-003/receive", new { quantity = 5 });
        await client.PutAsJsonAsync("/api/products/P-003", Body(sku: "SKU-103", name: "Сир Гауда", unit: "кг", quantity: 999));
        var batches = await client.GetFromJsonAsync<List<BatchResponse>>("/api/products/P-003/batches");

        Assert.NotNull(batches);
        Assert.Equal(new[] { 15, 5 }, batches.Select(b => b.Amount));
    }

    // ===== Тиждень 12 =====

    [Fact]   // CORS: заголовок дозволу отримує лише origin Web з конфігурації (Cors:WebOrigin)
    public async Task Cors_AllowsOnlyWebOrigin()
    {
        using var api = new ApiFactory();
        using var client = api.CreateClient();

        using var allowed = new HttpRequestMessage(HttpMethod.Get, "/api/products/P-001");
        allowed.Headers.Add("Origin", "http://localhost:5090");
        using var other = new HttpRequestMessage(HttpMethod.Get, "/api/products/P-001");
        other.Headers.Add("Origin", "http://evil.example");

        var okResponse = await client.SendAsync(allowed);
        var otherResponse = await client.SendAsync(other);

        Assert.Equal("http://localhost:5090", okResponse.Headers.GetValues("Access-Control-Allow-Origin").Single());
        Assert.False(otherResponse.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]   // додаткове завдання 2 тижня 12: сортування на боці Api
    public async Task GetList_SortsByQuantityDescending()
    {
        using var api = new ApiFactory();
        using var client = api.CreateClient();

        var page = await client.GetFromJsonAsync<PageResponse>("/api/products?pageSize=3&sort=-quantity");
        var bad = await client.GetAsync("/api/products?sort=price");

        Assert.Equal(new[] { 350, 300, 240 }, page!.Items.Select(i => i.Quantity));
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
    }

    private sealed record PageResponse(List<ProductResponse> Items, int Total, int Page, int PageSize);

    // Сховище, що завжди падає: імітує неочікувану технічну помилку з чутливим текстом
    private sealed class ThrowingStore : ICatalogStore
    {
        private static Exception Boom() => new InvalidOperationException("секретний шлях D:/internal/db.json недоступний");
        public IReadOnlyList<Product> List() => throw Boom();
        public Product? GetById(string id) => throw Boom();
        public void Add(Product item) => throw Boom();
        public void Update(Product item) => throw Boom();
        public bool Remove(string id) => throw Boom();
    }
}
