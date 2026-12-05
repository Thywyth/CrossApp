using Core.Abstractions;
using Core.Domain;

namespace Core.Storage;

// Сховище в пам'яті: словник за id, початкові дані — через конструктор.
// Після завершення процесу дані зникають; зручне для демо і для тестів (тиждень 8).
// Тиждень 10: Api реєструє його як Singleton, а HTTP-запити обробляються паралельно,
// тому кожна операція зі словником виконується під lock — Dictionary сам по собі не потокобезпечний.
public sealed class InMemoryCatalogStore(IEnumerable<Product>? seed = null) : ICatalogStore
{
    private readonly object _gate = new();
    private readonly Dictionary<string, Product> _items =
        (seed ?? []).ToDictionary(p => p.Id, StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<Product> List()
    {
        lock (_gate)
        {
            return _items.Values.ToList();   // копія: перебирати її можна без lock
        }
    }

    public Product? GetById(string id)
    {
        lock (_gate)
        {
            return _items.GetValueOrDefault(id);
        }
    }

    public void Add(Product item)
    {
        ArgumentNullException.ThrowIfNull(item);

        lock (_gate)
        {
            // Унікальність id — правило набору записів, тому його перевіряє сховище, а не сутність
            if (_items.ContainsKey(item.Id))
                throw new DomainException($"Запис з id={item.Id} уже існує.");

            _items.Add(item.Id, item);
        }
    }

    public void Update(Product item)
    {
        ArgumentNullException.ThrowIfNull(item);

        lock (_gate)
        {
            _items[item.Id] = item;
        }
    }

    public bool Remove(string id)
    {
        lock (_gate)
        {
            return _items.Remove(id);
        }
    }
}
