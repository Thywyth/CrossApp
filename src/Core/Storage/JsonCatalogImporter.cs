using System.Runtime.CompilerServices;
using System.Text.Json;
using Core.Abstractions;
using Core.Domain;
using Core.Dto;

namespace Core.Storage;

// Асинхронний імпорт JSON-масиву ProductDto. Справжній асинхронний ввід-вивід: FileStream з useAsync: true
// і JsonSerializer.DeserializeAsync — без Task.Run навколо синхронного читання.
// Помилки: некоректний запис -> DomainException (з номером запису і InnerException);
// відсутній файл (FileNotFoundException) і зламаний JSON (JsonException) — технічні, передаються вище без змін;
// скасування (OperationCanceledException) проходить наскрізь.
public sealed class JsonCatalogImporter : ICatalogImporter
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    public async Task<IReadOnlyList<Product>> LoadAsync(string path, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();   // уже скасовано — навіть не відкриваємо файл

        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                                                FileShare.Read, 4096, useAsync: true);
        var dtos = await JsonSerializer.DeserializeAsync<List<ProductDto>>(stream, Options, ct)
                   ?? throw new DomainException($"Файл {Path.GetFileName(path)} не містить списку.");

        var result = new List<Product>(dtos.Count);
        for (var i = 0; i < dtos.Count; i++)
        {
            ct.ThrowIfCancellationRequested();   // кооперативне скасування в циклі
            result.Add(ToProduct(dtos[i], i + 1));
        }

        return result;
    }

    // Додаткове завдання 1: IAsyncEnumerable + await foreach. [EnumeratorCancellation] дозволяє передати токен
    // і через параметр, і через .WithCancellation(ct) у місці await foreach — компілятор об'єднає їх.
    public async IAsyncEnumerable<Product> StreamAsync(string path, [EnumeratorCancellation] CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                                                FileShare.Read, 4096, useAsync: true);
        var index = 0;
        await foreach (ProductDto? dto in JsonSerializer.DeserializeAsyncEnumerable<ProductDto>(stream, Options, ct))
        {
            ct.ThrowIfCancellationRequested();
            index++;
            yield return dto is null
                ? throw new DomainException($"Запис {index}: порожній запис (null).")
                : ToProduct(dto, index);
        }
    }

    private static Product ToProduct(ProductDto dto, int number)
    {
        try
        {
            return Product.FromDto(dto);   // ті самі інваріанти, що й у Product.Create
        }
        catch (ArgumentException ex)
        {
            // Некоректні дані у файлі — бізнес-помилка імпорту. Початковий виняток зберігається в InnerException
            // (з повідомлення беремо перший рядок: ArgumentOutOfRangeException дописує другий — «Actual value was …»)
            throw new DomainException($"Запис {number}: {ex.Message.Split('\n')[0].Trim()}", ex);
        }
    }
}
