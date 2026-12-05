namespace Core.Reports;

// Рядок звіту (DTO). record — незмінний і порівнюється за значенням, тому зручний для тестів тижня 8.
// Звіт віддає саме його, а не Product: контракт звіту не залежить від внутрішньої будови сутності.
public sealed record StockLine(string Sku, string Name, int Quantity, string Unit);
