namespace Core.Domain;

// Рядок замовлення: незмінне значення всередині агрегату Order.
// Правила рядка (кількість > 0, ціна >= 0) перевіряє Order.AddLine перед створенням.
public sealed record OrderLine(string Sku, string Name, decimal Price, int Quantity)
{
    public decimal Total => Price * Quantity;
}
