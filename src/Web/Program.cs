using Web.Components;
using Web.Services;

var builder = WebApplication.CreateBuilder(args);

// Blazor Web App у режимі Interactive Server: компоненти виконуються на цьому сервері,
// браузер отримує оновлення інтерфейсу через з'єднання SignalR
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// Тиждень 12: типізований HttpClient до Api. Базова адреса — лише з конфігурації (Api:BaseUrl),
// у .razor-файлах адрес немає. Запити до Api виконує сервер Web (server-to-server), тому CORS для них не потрібен.
var apiBaseUrl = builder.Configuration["Api:BaseUrl"]
    ?? throw new InvalidOperationException("Не задано Api:BaseUrl у конфігурації Web.");
builder.Services.AddHttpClient<ProductsApiClient>(client =>
{
    client.BaseAddress = new Uri(apiBaseUrl);
    client.Timeout = TimeSpan.FromSeconds(10);
});

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
// UseHttpsRedirection прибрано: у курсі Web працює по HTTP (порт 5090); HTTPS з'явиться при розгортанні (тиждень 14)

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
