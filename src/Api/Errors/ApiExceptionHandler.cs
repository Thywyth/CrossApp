using Core;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Api.Errors;

// Додаткове завдання 3: окремий обробник винятків. Переводить відомі типи винятків у коректні HTTP-коди
// з ProblemDetails (RFC 9457). Невідомі винятки він не обробляє (false) — тоді стандартний
// UseExceptionHandler поверне 500 без stack trace і без внутрішніх деталей.
public sealed class ApiExceptionHandler(IProblemDetailsService problemDetails, ILogger<ApiExceptionHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken ct)
    {
        (int status, string title, string detail)? mapped = exception switch
        {
            // Порушення бізнес-правила (видача понад залишок, дубль id) — конфлікт зі станом ресурсу
            DomainException e => (StatusCodes.Status409Conflict, "Порушення бізнес-правила", e.Message),
            // Тіло не розібралося: порожнє, некоректний JSON, «quantity»: "abc"
            BadHttpRequestException e => (e.StatusCode, "Некоректний запит",
                "Тіло запиту відсутнє або не відповідає очікуваній структурі JSON."),
            // Інваріант сутності, який не перехопила валідація DTO
            ArgumentException e => (StatusCodes.Status400BadRequest, "Некоректні дані", e.Message.Split('\n')[0].Trim()),
            _ => null
        };

        if (mapped is not { } m)
        {
            logger.LogError(exception, "Необроблений виняток під час {Method} {Path}", httpContext.Request.Method, httpContext.Request.Path);
            return false;   // далі — стандартна відповідь 500 у форматі ProblemDetails
        }

        httpContext.Response.StatusCode = m.status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = new ProblemDetails { Status = m.status, Title = m.title, Detail = m.detail }
        });
    }
}
