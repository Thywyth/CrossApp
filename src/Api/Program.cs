using System.Text.Encodings.Web;
using Api.Contracts;
using Api.Endpoints;
using Api.Errors;
using Api.Validation;
using Core;
using Core.Abstractions;
using Core.Services;
using Core.Storage;
using FluentValidation;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();                                   // документ /openapi/v1.json
builder.Services.AddProblemDetails();                            // формат помилок RFC 9457
builder.Services.AddExceptionHandler<ApiExceptionHandler>();     // DomainException → 409, кривий JSON → 400

// Кирилиця й апострофи в JSON-відповідях без \uXXXX. Відповіді API не вбудовуються в HTML-сторінку,
// тож послаблене екранування тут безпечне (так само, як для файлу даних на тижні 9)
builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping);

// Сховище — Singleton: один екземпляр на весь час роботи, тому дані живуть між запитами.
// InMemoryCatalogStore потокобезпечний (lock), бо запити обробляються паралельно.
builder.Services.AddSingleton<ICatalogStore>(_ => new InMemoryCatalogStore(SampleData.Products()));
builder.Services.AddSingleton<CatalogService>();                 // ICatalogStore DI передає в конструктор сам

// Валідатори FluentValidation (додаткове завдання 2): без стану, тому Singleton
builder.Services.AddSingleton<IValidator<SaveProductRequest>, SaveProductRequestValidator>();
builder.Services.AddSingleton<IValidator<StockChangeRequest>, StockChangeRequestValidator>();

var app = builder.Build();

app.UseExceptionHandler();      // виняток → ProblemDetails без stack trace
app.UseStatusCodePages();       // порожні 404/405/415 теж отримують тіло ProblemDetails

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();                   // /openapi/v1.json
    app.MapScalarApiReference();        // /scalar/v1
}

// Тиждень 6 → 10: подію Changed тепер слухає логер Api
var catalog = app.Services.GetRequiredService<CatalogService>();
catalog.Changed += (_, e) => app.Logger.LogInformation(
    "Каталог: {Kind} {Id} {Delta:+0;-0} → залишок {QuantityAfter}", e.Kind, e.Id, e.Delta, e.QuantityAfter);

app.MapProducts();
app.MapGet("/health", () => TypedResults.Ok(new { status = "ok" })).WithTags("Service");

app.Run();

// Для інтеграційних тестів (WebApplicationFactory<Program>, додаткове завдання 4)
public partial class Program;
