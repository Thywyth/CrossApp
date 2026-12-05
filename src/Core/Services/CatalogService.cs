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

    // Тиждень 10 (PUT у Api): повна заміна товару з тим самим id. Сутність не мутується —
    // створюється новий валідний Product (інваріанти перевіряє Product.Create). null — запису немає.
    public Product? Replace(string id, string sku, string name, string unit, int quantity)
    {
        Product? existing = _store.GetById(id);
        if (existing is null)
        {
            return null;
        }

        var replacement = Product.Create(id, sku, name, unit, quantity);
        _store.Update(replacement);
        OnChanged(replacement, CatalogChangeKind.Updated, quantity - existing.Quantity);
        return replacement;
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

    // ===== Тиждень 8: асинхронний імпорт =====

    // Імпортер приходить параметром (ручний DI тижня 5); для кожного доданого запису піднімається подія Added (тиждень 6).
    // Токен передається в LoadAsync і перевіряється в циклі. progress (додаткове завдання 3) отримує відсоток обробки.
    public async Task<int> ImportAsync(ICatalogImporter importer, string path,
                                       CancellationToken ct = default, IProgress<int>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(importer);

        var items = await importer.LoadAsync(path, ct);
        var added = 0;
        var lastPercent = -1;
        for (var i = 0; i < items.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            if (TryAddImported(items[i]))
            {
                added++;
            }

            var percent = (i + 1) * 100 / items.Count;
            if (percent != lastPercent)   // звітуємо лише про зміну відсотка, а не про кожен запис
            {
                progress?.Report(percent);
                lastPercent = percent;
            }
        }

        return added;
    }

    // Додаткове завдання 1: потоковий імпорт через await foreach. Записи додаються, щойно прочитані,
    // без проміжного списку на весь файл; токен передається в StreamAsync через WithCancellation.
    public async Task<int> ImportStreamAsync(ICatalogImporter importer, string path, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(importer);

        var added = 0;
        await foreach (Product item in importer.StreamAsync(path).WithCancellation(ct))
        {
            if (TryAddImported(item))
            {
                added++;
            }
        }

        return added;
    }

    // Додаткове завдання 2: зв'язані токени. Імпорт зупиняє або користувач (userToken, напр. Ctrl+C), або таймаут.
    // Якщо спрацював саме таймаут, скасування перетворюється на TimeoutException — викликач бачить причину.
    public async Task<int> ImportWithTimeoutAsync(ICatalogImporter importer, string path, TimeSpan timeout,
                                                  CancellationToken userToken = default, IProgress<int>? progress = null)
    {
        using var timeoutCts = new CancellationTokenSource(timeout);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(userToken, timeoutCts.Token);
        try
        {
            return await ImportAsync(importer, path, linked.Token, progress);
        }
        catch (OperationCanceledException ex) when (timeoutCts.IsCancellationRequested && !userToken.IsCancellationRequested)
        {
            throw new TimeoutException($"Імпорт не завершився за {timeout.TotalMilliseconds:0} мс.", ex);
        }
    }

    // Ідемпотентність імпорту: запис з уже наявним id пропускається
    private bool TryAddImported(Product item)
    {
        if (_store.GetById(item.Id) is not null)
        {
            return false;
        }

        _store.Add(item);
        OnChanged(item, CatalogChangeKind.Added, item.Quantity);
        return true;
    }

    private Product GetRequired(string id) =>
        _store.GetById(id) ?? throw new DomainException($"Немає запису з id={id}.");
}
