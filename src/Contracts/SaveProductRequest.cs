namespace CrossApp.Contracts;

// Вхідний DTO для POST і PUT. Валідацію виконує SaveProductRequestValidator (FluentValidation)
// через фільтр ValidationFilter — до виклику обробника маршруту.
public sealed record SaveProductRequest(string Sku, string Name, string Unit, int Quantity);
