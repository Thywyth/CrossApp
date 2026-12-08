using System.Text.Encodings.Web;
using CrossApp.Contracts;
using Api.Endpoints;
using Api.Errors;
using Api.Validation;
using Core.Abstractions;
using Core.Events;
using Core.Services;
using FluentValidation;
using Infrastructure;
using Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();                                   // документ /openapi/v1.json
builder.Services.AddProblemDetails();                            // формат помилок RFC 9457
builder.Services.AddExceptionHandler<ApiExceptionHandler>();     // DomainException → 409, кривий JSON → 400

// Кирилиця й апострофи в JSON-відповідях без \uXXXX. Відповіді API не вбудовуються в HTML-сторінку,
// тож послаблене екранування тут безпечне (так само, як для файлу даних на тижні 9)
builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping);

// ===== Тиждень 11: SQLite через EF Core =====
// Рядок підключення — з конфігурації (ConnectionStrings:AppDb). Відносний шлях до файлу БД рахується
// від ContentRootPath (каталог src/Api), а не від поточного каталогу терміналу; каталог створюється кодом.
var raw = builder.Configuration.GetConnectionString("AppDb") ?? "Data Source=data/app.db";
var csb = new SqliteConnectionStringBuilder(raw);
if (!Path.IsPathRooted(csb.DataSource))
{
    var full = Path.Combine(builder.Environment.ContentRootPath, csb.DataSource);
    Directory.CreateDirectory(Path.GetDirectoryName(full)!);
    csb.DataSource = full;
}

builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlite(csb.ConnectionString));   // DbContext — Scoped
builder.Services.AddScoped<ICatalogStore, EfCatalogStore>();     // було: Singleton InMemoryCatalogStore
builder.Services.AddScoped<BatchJournal>();

// CatalogService тепер Scoped (залежить від Scoped-сховища). Підписники події тижня 6 під'єднуються
// при створенні сервісу для кожного запиту: логер і журнал партій (прихід → рядок у таблиці Batches)
builder.Services.AddScoped(sp =>
{
    var service = new CatalogService(sp.GetRequiredService<ICatalogStore>());
    var logger = sp.GetRequiredService<ILoggerFactory>().CreateLogger("Catalog");
    var journal = sp.GetRequiredService<BatchJournal>();

    service.Changed += (_, e) => logger.LogInformation(
        "Каталог: {Kind} {Id} {Delta:+0;-0} → залишок {QuantityAfter}", e.Kind, e.Id, e.Delta, e.QuantityAfter);
    service.Changed += (_, e) =>
    {
        if (e.Kind == CatalogChangeKind.Received)
        {
            journal.Record(e.Id, e.Delta, e.At);
        }
    };
    return service;
});

// Валідатори FluentValidation (тиждень 10, додаткове завдання 2): без стану, тому Singleton
builder.Services.AddSingleton<IValidator<SaveProductRequest>, SaveProductRequestValidator>();
builder.Services.AddSingleton<IValidator<StockChangeRequest>, StockChangeRequestValidator>();

// ===== Тиждень 12: CORS для браузерних клієнтів =====
// Дозволяє JavaScript / Blazor WebAssembly зі сторінки Web (інший origin: http://localhost:5090) читати відповіді Api.
// Наш Web працює в режимі Interactive Server: його HttpClient звертається до Api з сервера, а не з браузера,
// тому для нього CORS не потрібен — політика потрібна для WASM-версії чи іншого браузерного клієнта.
var webOrigin = builder.Configuration["Cors:WebOrigin"] ?? "http://localhost:5090";
builder.Services.AddCors(o => o.AddPolicy("web", p => p
    .WithOrigins(webOrigin)
    .AllowAnyHeader()
    .AllowAnyMethod()));

var app = builder.Build();

// У Development схема БД оновлюється міграціями при старті; у Production — командою dotnet ef database update
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.Migrate();
}

app.UseExceptionHandler();      // виняток → ProblemDetails без stack trace
app.UseStatusCodePages();       // порожні 404/405/415 теж отримують тіло ProblemDetails
app.UseCors("web");             // обов'язково до MapProducts — інакше маршрути не отримають CORS-заголовків

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();                   // /openapi/v1.json
    app.MapScalarApiReference();        // /scalar/v1
}

app.MapProducts();
app.MapGet("/health", () => TypedResults.Ok(new { status = "ok" })).WithTags("Service");

app.Run();

// Для інтеграційних тестів (WebApplicationFactory<Program>)
public partial class Program;
