namespace Core.Reports;

// Додаткове завдання 1: друга колекція для Join / GroupJoin — переміщення товару (прихід «+», видача «−»)
public sealed record StockMovement(string ProductId, DateOnly Date, int Delta);

// Результат Join: один рядок на кожне переміщення, до якого знайшовся товар
public sealed record MovementLine(DateOnly Date, string Sku, string Name, int Delta);

// Результат GroupJoin: один рядок на кожен товар, навіть якщо переміщень у нього немає
public sealed record MovementSummary(string Sku, string Name, int Movements, int NetDelta);
