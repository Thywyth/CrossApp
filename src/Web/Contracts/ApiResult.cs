namespace Web.Contracts;

// Результат операції зміни даних: успіх або повідомлення для користувача.
// Errors — словник «поле → помилки» з відповіді 400 ValidationProblem (показується біля полів форми).
public sealed record ApiResult(bool Ok, string? Message = null, Dictionary<string, string[]>? Errors = null)
{
    public bool IsNotFound { get; init; }
    public string? CreatedId { get; init; }
}

// Тіло відповіді-помилки Api (ProblemDetails / ValidationProblem, RFC 9457) — лише ті поля, які читає клієнт
public sealed record ProblemResponse(string? Title, string? Detail, int? Status, Dictionary<string, string[]>? Errors);
