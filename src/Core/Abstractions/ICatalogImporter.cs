using Core.Domain;

namespace Core.Abstractions;

// Асинхронний контракт імпорту каталогу (тиждень 8). Сервіс отримує імпортер параметром (ручний DI тижня 5),
// тому в тестах замість файлового імпортера можна передати власну реалізацію.
public interface ICatalogImporter
{
    // Прочитати весь файл і повернути готовий список товарів
    Task<IReadOnlyList<Product>> LoadAsync(string path, CancellationToken ct = default);

    // Додаткове завдання 1: потоковий імпорт — товари віддаються по одному, щойно прочитані з файлу
    IAsyncEnumerable<Product> StreamAsync(string path, CancellationToken ct = default);
}
