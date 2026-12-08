using System.Net;
using System.Text;
using System.Text.Json;
using Web.Contracts;
using Web.Services;

namespace Web.Tests;

// Тести клієнта Api з Web. Замість мережі — підставний HttpMessageHandler: він повертає заздалегідь задану
// відповідь і запам'ятовує запит. Так перевіряється, як Web трактує 200 / 400 / 404 / 409 і недоступний Api,
// без запуску src/Api.
public class ProductsApiClientTests
{
    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public HttpRequestMessage? LastRequest { get; private set; }
        public string? LastBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            LastRequest = request;
            LastBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(ct);
            return respond(request);
        }
    }

    private static (ProductsApiClient Client, StubHandler Handler) Create(Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        var handler = new StubHandler(respond);
        var http = new HttpClient(handler) { BaseAddress = new Uri("http://api.test/") };
        return (new ProductsApiClient(http), handler);
    }

    private static HttpResponseMessage Json(HttpStatusCode code, string json, string mediaType = "application/json") =>
        new(code) { Content = new StringContent(json, Encoding.UTF8, mediaType) };

    private static ProductModel Model() => new() { Id = "P-1", Sku = "A-100", Name = "Цемент М400", Unit = "мішок", Quantity = 40 };

    [Fact]   // список: JSON сторінки Api (camelCase) розбирається в контракт; пошук і сортування йдуть у query
    public async Task ListAsync_ParsesPage_AndSendsSearchAndSort()
    {
        var (client, handler) = Create(_ => Json(HttpStatusCode.OK,
            """{"items":[{"id":"P-1","sku":"A-100","name":"Цемент М400","unit":"мішок","quantity":40}],"total":1,"page":1,"pageSize":100}"""));

        var page = await client.ListAsync("цем", "-quantity");

        var item = Assert.Single(page.Items);
        Assert.Equal(("A-100", "Цемент М400", 40), (item.Sku, item.Name, item.Quantity));
        var query = Uri.UnescapeDataString(handler.LastRequest!.RequestUri!.Query);
        Assert.Contains("search=цем", query);
        Assert.Contains("sort=-quantity", query);
    }

    [Fact]   // 404 на неіснуючому id — не виняток, а null («немає такого»)
    public async Task FindAsync_NotFound_ReturnsNull()
    {
        var (client, _) = Create(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

        Assert.Null(await client.FindAsync("no-such-id"));
    }

    [Fact]   // 400 ValidationProblem — словник помилок за полями для показу біля полів форми
    public async Task CreateAsync_BadRequest_ReturnsFieldErrors()
    {
        var (client, _) = Create(_ => Json(HttpStatusCode.BadRequest,
            """{"title":"One or more validation errors occurred.","status":400,"errors":{"Sku":["Артикул обов'язковий."],"Quantity":["Кількість не може бути від'ємною."]}}""",
            "application/problem+json"));

        var result = await client.CreateAsync(Model());

        Assert.False(result.Ok);
        Assert.Equal("Дані не пройшли перевірку.", result.Message);
        Assert.Equal(new[] { "Quantity", "Sku" }, result.Errors!.Keys.Order());
    }

    [Fact]   // 409 — бізнес-правило сервера: загальне повідомлення з detail, без помилок полів
    public async Task CreateAsync_Conflict_ReturnsServerMessage()
    {
        var (client, _) = Create(_ => Json(HttpStatusCode.Conflict,
            """{"title":"Порушення бізнес-правила","status":409,"detail":"Товар з артикулом A-100 уже існує."}""",
            "application/problem+json"));

        var result = await client.CreateAsync(Model());

        Assert.False(result.Ok);
        Assert.Equal("Товар з артикулом A-100 уже існує.", result.Message);
        Assert.Null(result.Errors);
    }

    [Fact]   // Api не запущений — зрозуміле повідомлення замість винятку
    public async Task CreateAsync_ApiUnavailable_ReturnsFriendlyMessage()
    {
        var (client, _) = Create(_ => throw new HttpRequestException("Connection refused"));

        var result = await client.CreateAsync(Model());

        Assert.False(result.Ok);
        Assert.Equal(ProductsApiClient.ApiUnavailable, result.Message);
    }

    [Fact]   // PUT іде на api/products/{id}; у тілі — вхідний контракт у camelCase, без id
    public async Task UpdateAsync_SendsPutWithContractBody()
    {
        var (client, handler) = Create(_ => Json(HttpStatusCode.OK, "{}"));

        var result = await client.UpdateAsync(Model());

        Assert.True(result.Ok);
        Assert.Equal(HttpMethod.Put, handler.LastRequest!.Method);
        Assert.Equal("/api/products/P-1", handler.LastRequest.RequestUri!.AbsolutePath);
        using var body = JsonDocument.Parse(handler.LastBody!);
        Assert.Equal("A-100", body.RootElement.GetProperty("sku").GetString());
        Assert.False(body.RootElement.TryGetProperty("id", out _));
    }

    [Fact]   // додаткове завдання 4: скасований токен — запит не виконується, кидається OperationCanceledException
    public async Task ListAsync_Cancelled_Throws()
    {
        var (client, handler) = Create(_ => Json(HttpStatusCode.OK, "{}"));
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.ListAsync(ct: cts.Token));
        Assert.Null(handler.LastRequest);
    }
}
