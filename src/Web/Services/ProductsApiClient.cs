using System.Net;
using System.Net.Http.Json;
using CrossApp.Contracts;
using Web.Contracts;

namespace Web.Services;

// Типізований HTTP-клієнт до Api. Базову адресу (Api:BaseUrl) задає Program.cs через AddHttpClient<T>,
// тут — лише відносні маршрути контракту. Web не знає про базу даних: усе йде через HTTP.
// Помилки перетворюються на зрозумілі повідомлення: 400 — поля, 404 — «не знайдено», 409 — бізнес-правило,
// недоступний Api — окремий текст. Скасування (CancellationToken) прокидається в кожен запит.
public sealed class ProductsApiClient(HttpClient http)
{
    public const string ApiUnavailable = "Api недоступний. Перевірте, чи запущено src/Api.";

    // Список: пошук і сортування виконує Api (додаткове завдання 2), а не браузер.
    // HttpRequestException (Api не запущений) не перехоплюється тут — сторінка показує його як стан помилки.
    public async Task<PagedResult<ProductDto>> ListAsync(string? search = null, string? sort = null, CancellationToken ct = default)
    {
        var url = $"api/products?page=1&pageSize=100&sort={Uri.EscapeDataString(sort ?? "sku")}";
        if (!string.IsNullOrWhiteSpace(search))
        {
            url += $"&search={Uri.EscapeDataString(search.Trim())}";
        }

        return await http.GetFromJsonAsync<PagedResult<ProductDto>>(url, ct)
               ?? new PagedResult<ProductDto>([], 0, 1, 100);
    }

    // Один товар для форми редагування: 404 — це не виняток, а відповідь «немає такого» (null)
    public async Task<ProductModel?> FindAsync(string id, CancellationToken ct = default)
    {
        using var response = await http.GetAsync($"api/products/{Uri.EscapeDataString(id)}", ct);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        var dto = await response.Content.ReadFromJsonAsync<ProductDto>(ct);
        return dto is null
            ? null
            : new ProductModel { Id = dto.Id, Sku = dto.Sku, Name = dto.Name, Unit = dto.Unit, Quantity = dto.Quantity };
    }

    public Task<ApiResult> CreateAsync(ProductModel model, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Post, "api/products", ToRequest(model), ct);

    public Task<ApiResult> UpdateAsync(ProductModel model, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Put, $"api/products/{Uri.EscapeDataString(model.Id)}", ToRequest(model), ct);

    // Додаткове завдання 1: видалення
    public Task<ApiResult> DeleteAsync(string id, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Delete, $"api/products/{Uri.EscapeDataString(id)}", null, ct);

    // На сервер іде вхідний контракт SaveProductRequest — без id (його задає маршрут або сервер)
    private static SaveProductRequest ToRequest(ProductModel m) => new(m.Sku, m.Name, m.Unit, m.Quantity);

    private async Task<ApiResult> SendAsync(HttpMethod method, string url, SaveProductRequest? body, CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(method, url);
            if (body is not null)
            {
                request.Content = JsonContent.Create(body);
            }

            using var response = await http.SendAsync(request, ct);
            if (response.IsSuccessStatusCode)
            {
                var createdId = response.StatusCode == HttpStatusCode.Created
                    ? (await response.Content.ReadFromJsonAsync<ProductDto>(ct))?.Id
                    : null;
                return new ApiResult(true) { CreatedId = createdId };
            }

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return new ApiResult(false, "Запис не знайдено — можливо, його вже видалили.") { IsNotFound = true };
            }

            var problem = await ReadProblemAsync(response, ct);
            return response.StatusCode switch
            {
                // 400: словник помилок за полями (ValidationProblem) або загальна причина (некоректне тіло)
                HttpStatusCode.BadRequest => new ApiResult(false,
                    problem?.Errors is { Count: > 0 } ? "Дані не пройшли перевірку." : problem?.Detail ?? "Дані не пройшли перевірку.",
                    problem?.Errors),
                // 409: порушення бізнес-правила (дубль артикулу) — окремим загальним повідомленням
                HttpStatusCode.Conflict => new ApiResult(false, problem?.Detail ?? "Операцію відхилено бізнес-правилом."),
                _ => new ApiResult(false, $"Сервер повернув {(int)response.StatusCode}.")
            };
        }
        catch (HttpRequestException)   // Api не запущений або недоступний по мережі
        {
            return new ApiResult(false, ApiUnavailable);
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)   // спрацював тайм-аут HttpClient, а не наше скасування
        {
            return new ApiResult(false, "Api не відповів вчасно.");
        }
    }

    private static async Task<ProblemResponse?> ReadProblemAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<ProblemResponse>(ct);
        }
        catch (System.Text.Json.JsonException)   // тіло не є ProblemDetails
        {
            return null;
        }
    }
}
