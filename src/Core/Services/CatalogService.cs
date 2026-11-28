using Core.Abstractions;
using Core.Domain;
using Core.Events;

namespace Core.Services;

// Сервіс бізнес-операцій складу. Не знає слів «File» і «Dictionary»:
// залежить лише від інтерфейсу ICatalogStore, який отримує через конструктор (Dependency Injection).
// Тиждень 6: після кожної успішної зміни піднімає подію Changed. Сам нічого не виводить і не пише в журнал —
// як обробити сповіщення, вирішують підписники в Cli.
public sealed class CatalogService(ICatalogStore store, IEnumerable<INotificationSink>? sinks = null)
{
    private readonly ICatalogStore _store = store ?? throw new ArgumentNullException(nameof(store));

    // Додаткове завдання 1: приймачі сповіщень, передані через конструктор (за замовчуванням — жодного)
    private readonly INotificationSink[] _sinks = sinks?.ToArray() ?? [];

    // Подія: ззовні можна лише підписатися (+=) або відписатися (-=); викликати її може тільки цей клас
    public event EventHandler<CatalogChangedEventArgs>? Changed;

    // Єдине місце підняття події. Викликається лише ПІСЛЯ успішної зміни стану.
    // quantityAfter задається явно лише для видалення (товару вже немає, залишок 0)
    private void OnChanged(Product p, CatalogChangeKind kind, int delta, int? quantityAfter = null)
    {
        var args = new CatalogChangedEventArgs(p.Id, kind, delta, quantityAfter ?? p.Quantity);
        Changed?.Invoke(this, args);   // немає підписників — Changed == null, виклику не буде

        foreach (INotificationSink sink in _sinks)
        {
            sink.Notify(args);
        }
    }

    public Product Add(string sku, string name, string unit, int quantity)
    {
        var product = Product.Create(Guid.NewGuid().ToString("N")[..8], sku, name, unit, quantity);
        _store.Add(product);   // інваріанти вже перевірив Product.Create, сховище перевіряє лише унікальність id
        OnChanged(product, CatalogChangeKind.Added, quantity);   // після зміни, не до
        return product;
    }

    // Прихід товару
    public void Receive(string id, int quantity)
    {
        var product = GetRequired(id);
        product.RegisterArrival(quantity);   // якщо інваріант кине виняток — до OnChanged не дійде, події не буде
        _store.Update(product);
        OnChanged(product, CatalogChangeKind.Received, quantity);
    }

    // Видача товару
    public void Issue(string id, int quantity)
    {
        var product = GetRequired(id);
        product.Issue(quantity);
        _store.Update(product);
        OnChanged(product, CatalogChangeKind.Issued, -quantity);
    }

    public bool Remove(string id)
    {
        Product? product = _store.GetById(id);
        if (product is null || !_store.Remove(id))
        {
            return false;   // нічого не видалено — і події немає
        }

        OnChanged(product, CatalogChangeKind.Removed, -product.Quantity, quantityAfter: 0);
        return true;
    }

    public IReadOnlyList<Product> All() => _store.List();

    public Product? Find(string id) => _store.GetById(id);

    // Поруч із Find(id): тут критерій задає той, хто викликає. Потрібне значення у відповідь,
    // тому це делегат Func, а не подія.
    public IReadOnlyList<Product> FindAll(Func<Product, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        return _store.List().Where(predicate).ToList();
    }

    private Product GetRequired(string id) =>
        _store.GetById(id) ?? throw new InvalidOperationException($"Немає запису з id={id}.");
}
