namespace Core.Domain;

// Замовлення на відвантаження товарів зі складу (агрегат Order + OrderLine)
public sealed class Order
{
    private readonly List<OrderLine> _lines = [];

    public string Id { get; }
    public string CustomerId { get; }

    // Стан читається звідусіль, змінюється лише методами Confirm / Cancel
    public OrderStatus Status { get; private set; } = OrderStatus.Draft;

    // Назовні — лише представлення для читання: рядок можна додати тільки через AddLine
    public IReadOnlyList<OrderLine> Lines => _lines.AsReadOnly();

    public decimal Total => _lines.Sum(l => l.Total);

    private Order(string id, string customerId)
    {
        Id = id;
        CustomerId = customerId;
    }

    public static Order Create(string id, string customerId)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("Номер замовлення обов'язковий", nameof(id));

        if (string.IsNullOrWhiteSpace(customerId))
            throw new ArgumentException("Ідентифікатор клієнта обов'язковий", nameof(customerId));

        return new Order(id.Trim(), customerId.Trim());
    }

    public void AddLine(string sku, string name, decimal price, int quantity)
    {
        if (string.IsNullOrWhiteSpace(sku))
            throw new ArgumentException("SKU у рядку замовлення не може бути порожнім", nameof(sku));

        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), quantity, "Кількість у рядку має бути більшою за нуль");

        if (price < 0)
            throw new ArgumentOutOfRangeException(nameof(price), price, "Ціна не може бути від'ємною");

        if (Status != OrderStatus.Draft)
            throw new InvalidOperationException($"Замовлення {Id} у стані {Status}, рядки додавати не можна");

        _lines.Add(new OrderLine(sku.Trim().ToUpperInvariant(), name?.Trim() ?? string.Empty, price, quantity));
    }

    public void Confirm()
    {
        EnsureTransition(OrderStatus.Confirmed);

        if (_lines.Count == 0)
            throw new InvalidOperationException($"Не можна підтвердити порожнє замовлення {Id}");

        Status = OrderStatus.Confirmed;
    }

    public void Cancel()
    {
        EnsureTransition(OrderStatus.Cancelled);
        Status = OrderStatus.Cancelled;
    }

    // Додаткове завдання 3: перевірка допустимих переходів через switch expression по парі (поточний, новий)
    private void EnsureTransition(OrderStatus target)
    {
        bool allowed = (Status, target) switch
        {
            (OrderStatus.Draft, OrderStatus.Confirmed) => true,
            (OrderStatus.Draft, OrderStatus.Cancelled) => true,
            (OrderStatus.Confirmed, OrderStatus.Cancelled) => true,
            _ => false
        };

        if (!allowed)
            throw new InvalidOperationException($"Недопустимий перехід стану замовлення {Id}: {Status} -> {target}");
    }

    public override string ToString() => $"Замовлення {Id} (клієнт {CustomerId}) — {Status}, рядків: {_lines.Count}, сума: {Total:F2} грн";
}
