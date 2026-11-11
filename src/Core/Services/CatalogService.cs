using Core.Abstractions;
using Core.Domain;

namespace Core.Services;

// Сервіс бізнес-операцій складу. Не знає слів «File» і «Dictionary»:
// залежить лише від інтерфейсу ICatalogStore, який отримує через конструктор (Dependency Injection).
public sealed class CatalogService(ICatalogStore store)
{
    private readonly ICatalogStore _store = store ?? throw new ArgumentNullException(nameof(store));

    public Product Add(string sku, string name, string unit, int quantity)
    {
        var product = Product.Create(Guid.NewGuid().ToString("N")[..8], sku, name, unit, quantity);
        _store.Add(product);   // інваріанти вже перевірив Product.Create, сховище перевіряє лише унікальність id
        return product;
    }

    // Прихід товару
    public void Receive(string id, int quantity)
    {
        var product = GetRequired(id);
        product.RegisterArrival(quantity);   // метод сутності з тижня 4
        _store.Update(product);
    }

    // Видача товару
    public void Issue(string id, int quantity)
    {
        var product = GetRequired(id);
        product.Issue(quantity);
        _store.Update(product);
    }

    public bool Remove(string id) => _store.Remove(id);

    public IReadOnlyList<Product> All() => _store.List();

    public Product? Find(string id) => _store.GetById(id);

    // Додаткове завдання 2: пошук за довільною умовою. Умову передає той, хто викликає,
    // тому для нових видів пошуку не треба додавати методи ні в сервіс, ні в інтерфейс сховища.
    public IReadOnlyList<Product> Search(Func<Product, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        return _store.List().Where(predicate).ToList();
    }

    private Product GetRequired(string id) =>
        _store.GetById(id) ?? throw new InvalidOperationException($"Немає запису з id={id}.");
}
