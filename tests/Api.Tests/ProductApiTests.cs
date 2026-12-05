using System.Net;
using System.Net.Http.Json;
using System.Text;
using Core.Abstractions;
using Core.Domain;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Api.Tests;

// Додаткове завдання 4: інтеграційні тести. WebApplicationFactory<Program> піднімає весь Api в пам'яті
// (без реального порту) з тим самим конвеєром: маршрути, валідація, обробник винятків, DI.
// Кожен тест створює власну фабрику — у кожного своє сховище-Singleton, тести не залежать один від одного.
public class ProductApiTests
{
    private sealed record ProductResponse(string Id, string Sku, string Name, string Unit, int Quantity);

    private static HttpClient NewClient() => new WebApplicationFactory<Program>().CreateClient();

    private static object Body(string sku = "SKU-T1", string name = "Тестовий товар", string unit = "шт", int quantity = 10) =>
        new { sku, name, unit, quantity };

    [Fact]   // POST дає 201, GET за отриманим Location — 200 з тими самими даними
    public async Task Post_Returns201_AndGetByLocation_Returns200()
    {
        using var client = NewClient();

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
        using var client = NewClient();

        var response = await client.PostAsJsonAsync("/api/products", Body(sku: "", unit: "", quantity: -1));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal(new[] { "Quantity", "Sku", "Unit" }, problem.Errors.Keys.Order());
    }

    [Fact]   // «quantity»: "abc" — тіло не розібралося, але це 400, а не 500
    public async Task Post_WrongFieldType_Returns400()
    {
        using var client = NewClient();
        using var content = new StringContent("""{"sku":"S","name":"N","unit":"шт","quantity":"abc"}""", Encoding.UTF8, "application/json");

        var response = await client.PostAsync("/api/products", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]   // PUT з порожньою назвою — 400; PUT з коректними даними — 200 і новий стан
    public async Task Put_ValidatesAndReplaces()
    {
        using var client = NewClient();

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
        using var client = NewClient();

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
        using var client = NewClient();

        var response = await client.PostAsJsonAsync("/api/products/P-008/issue", new { quantity = 1000 });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Contains("Не можна видати", problem!.Detail);
    }

    [Fact]   // додаткове завдання 1: пагінація і пошук
    public async Task GetList_Paginates()
    {
        using var client = NewClient();

        var page = await client.GetFromJsonAsync<PageResponse>("/api/products?page=2&pageSize=3&search=кг");

        Assert.NotNull(page);
        Assert.Equal(5, page.Total);
        Assert.Equal(new[] { "P-011", "P-015" }, page.Items.Select(i => i.Id));
    }

    [Fact]   // неочікуваний виняток — 500 у форматі ProblemDetails, без stack trace і без тексту винятку
    public async Task UnexpectedException_Returns500_WithoutDetails()
    {
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.AddSingleton<ICatalogStore, ThrowingStore>()));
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
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseEnvironment("Production"));
        using var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/openapi/v1.json")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/scalar/v1")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/products/P-001")).StatusCode);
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
