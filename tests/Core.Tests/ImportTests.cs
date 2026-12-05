using System.Runtime.CompilerServices;
using System.Text.Json;
using Core.Abstractions;
using Core.Domain;
using Core.Dto;
using Core.Events;
using Core.Services;
using Core.Storage;

namespace Core.Tests;

public class ImportTests
{
    [Fact]   // 5) скасування: уже скасований токен — імпорт навіть не відкриває файл
    public async Task ImportAsync_WhenAlreadyCancelled_Throws()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var service = new CatalogService(new InMemoryCatalogStore());

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.ImportAsync(new JsonCatalogImporter(), "any.json", cts.Token));
    }

    [Fact]   // 6) зіпсований запис у тимчасовому файлі — DomainException з номером запису; файл видаляється у finally
    public async Task ImportAsync_InvalidRecord_ThrowsDomainException()
    {
        var path = Path.Combine(Path.GetTempPath(), $"crossapp-{Guid.NewGuid():N}.json");
        try
        {
            ProductDto[] dtos =
            [
                new("A-1", "SKU-A1", "Товар 1", "шт", 5),
                new("A-2", "", "Товар без SKU", "шт", 5)
            ];
            await File.WriteAllTextAsync(path, JsonSerializer.Serialize(dtos));
            var service = new CatalogService(new InMemoryCatalogStore());

            var ex = await Assert.ThrowsAsync<DomainException>(
                () => service.ImportAsync(new JsonCatalogImporter(), path));

            Assert.StartsWith("Запис 2:", ex.Message);
            Assert.IsType<ArgumentException>(ex.InnerException);   // технічна причина збережена
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]   // події піднімаються для кожного доданого запису; повторний імпорт нічого не додає (ідемпотентність)
    public async Task ImportAsync_AddsItems_RaisesEvents_AndIsIdempotent()
    {
        var store = new InMemoryCatalogStore();
        var service = new CatalogService(store);
        var importer = new FakeImporter(TestData.Items());
        var events = new List<CatalogChangedEventArgs>();
        service.Changed += (_, e) => events.Add(e);

        var first = await service.ImportAsync(importer, "fake");
        var second = await service.ImportAsync(importer, "fake");

        Assert.Equal(5, first);
        Assert.Equal(0, second);
        Assert.Equal(5, events.Count);
        Assert.All(events, e => Assert.Equal(CatalogChangeKind.Added, e.Kind));
        Assert.Equal(5, store.List().Count);
    }

    [Fact]   // додаткове завдання 3: IProgress<int> отримує зростаючі відсотки і завершується на 100
    public async Task ImportAsync_ReportsProgressUpTo100()
    {
        var service = new CatalogService(new InMemoryCatalogStore());
        var progress = new ListProgress();

        await service.ImportAsync(new FakeImporter(TestData.Items()), "fake", progress: progress);

        Assert.Equal(new[] { 20, 40, 60, 80, 100 }, progress.Values);
    }

    [Fact]   // додаткове завдання 2: зв'язані токени — спрацював саме таймаут, а не користувач
    public async Task ImportWithTimeout_WhenTimeoutFires_ThrowsTimeoutException()
    {
        var service = new CatalogService(new InMemoryCatalogStore());
        using var user = new CancellationTokenSource();   // користувач нічого не скасовує

        var ex = await Assert.ThrowsAsync<TimeoutException>(
            () => service.ImportWithTimeoutAsync(new HangingImporter(), "slow", TimeSpan.FromMilliseconds(50), user.Token));

        Assert.False(user.IsCancellationRequested);
        Assert.IsAssignableFrom<OperationCanceledException>(ex.InnerException);
    }

    [Fact]   // додаткове завдання 2: скасування користувачем лишається OperationCanceledException, а не таймаутом
    public async Task ImportWithTimeout_WhenUserCancels_ThrowsOperationCanceled()
    {
        var service = new CatalogService(new InMemoryCatalogStore());
        using var user = new CancellationTokenSource();
        user.CancelAfter(50);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.ImportWithTimeoutAsync(new HangingImporter(), "slow", TimeSpan.FromSeconds(30), user.Token));
    }

    [Fact]   // додаткове завдання 1: потоковий імпорт через IAsyncEnumerable читає тимчасовий файл
    public async Task ImportStreamAsync_ReadsAllRecords()
    {
        var path = Path.Combine(Path.GetTempPath(), $"crossapp-{Guid.NewGuid():N}.json");
        try
        {
            await File.WriteAllTextAsync(path, JsonSerializer.Serialize(TestData.Items().Select(p => p.ToDto())));
            var service = new CatalogService(new InMemoryCatalogStore());

            var added = await service.ImportStreamAsync(new JsonCatalogImporter(), path);

            Assert.Equal(5, added);
        }
        finally
        {
            File.Delete(path);
        }
    }

    // Підставний імпортер: повертає готовий список без диска
    private sealed class FakeImporter(IReadOnlyList<Product> items) : ICatalogImporter
    {
        public Task<IReadOnlyList<Product>> LoadAsync(string path, CancellationToken ct = default) => Task.FromResult(items);

        public async IAsyncEnumerable<Product> StreamAsync(string path, [EnumeratorCancellation] CancellationToken ct = default)
        {
            foreach (var item in items)
            {
                ct.ThrowIfCancellationRequested();
                yield return item;
            }
            await Task.CompletedTask;
        }
    }

    // «Завислий» імпортер: чекає, доки не скасують токен — для тестів таймауту
    private sealed class HangingImporter : ICatalogImporter
    {
        public async Task<IReadOnlyList<Product>> LoadAsync(string path, CancellationToken ct = default)
        {
            await Task.Delay(Timeout.Infinite, ct);
            return [];
        }

        public async IAsyncEnumerable<Product> StreamAsync(string path, [EnumeratorCancellation] CancellationToken ct = default)
        {
            await Task.Delay(Timeout.Infinite, ct);
            yield break;
        }
    }

    // Синхронний IProgress, що запам'ятовує всі значення
    private sealed class ListProgress : IProgress<int>
    {
        public List<int> Values { get; } = [];
        public void Report(int value) => Values.Add(value);
    }
}
