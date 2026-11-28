namespace Core.Events;

// Дані події: що сталося з товаром. Успадковує EventArgs за угодою .NET для подій.
// Усі властивості лише для читання — підписник не може змінити дані події.
public sealed class CatalogChangedEventArgs(
    string id, CatalogChangeKind kind, int delta, int quantityAfter) : EventArgs
{
    public string Id { get; } = id;
    public CatalogChangeKind Kind { get; } = kind;
    public int Delta { get; } = delta;                  // на скільки змінилась кількість
    public int QuantityAfter { get; } = quantityAfter;  // залишок після зміни
    public DateTimeOffset At { get; } = DateTimeOffset.Now;
}
