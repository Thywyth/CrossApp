namespace Core.Reports;

// Підсумок групи (DTO): ключ групи, кількість позицій і сумарний залишок
public sealed record GroupSummary(string Key, int Count, int TotalQuantity);
