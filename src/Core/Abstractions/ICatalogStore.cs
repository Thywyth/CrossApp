using Core.Domain;

namespace Core.Abstractions;

// Контракт сховища товарів: лише операції, які справді потрібні CatalogService.
// Сервіс знає тільки цей інтерфейс і не знає, де лежать дані — у пам'яті чи у файлі.
public interface ICatalogStore
{
    // IReadOnlyList — щоб зовнішній код не змінював сховище в обхід Add / Update / Remove
    IReadOnlyList<Product> List();

    // Product? — запису з таким id може не бути, це нормальний результат пошуку
    Product? GetById(string id);

    void Add(Product item);

    void Update(Product item);

    bool Remove(string id);
}
