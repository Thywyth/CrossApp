using Core.Configuration;
using Core.Storage;

namespace Core.Tests;

// Тиждень 9: шляхи з конфігурації і файлове сховище. Кожен тест працює у власному тимчасовому каталозі
// і видаляє його у finally — репозиторний data/ не читається і не змінюється.
public class StorageTests
{
    [Fact]   // відносний DataPath рахується від переданого базового каталогу, каталог створюється кодом
    public void ResolveFullPath_RelativePath_UsesBaseDirectory_AndCreatesFolder()
    {
        var baseDir = NewTempDir();
        try
        {
            var options = new StorageOptions { DataPath = "data", FileName = "items.json" };

            var full = options.ResolveFullPath(baseDir);

            Assert.Equal(Path.Combine(baseDir, "data", "items.json"), full);
            Assert.True(Directory.Exists(Path.Combine(baseDir, "data")));
        }
        finally
        {
            Directory.Delete(baseDir, recursive: true);
        }
    }

    [Fact]   // абсолютний DataPath (як у CROSSAPP_DATA_PATH) використовується як є
    public void ResolveFullPath_AbsolutePath_IgnoresBaseDirectory()
    {
        var absolute = NewTempDir();
        try
        {
            var options = new StorageOptions { DataPath = absolute, FileName = "stock.json" };

            var full = options.ResolveFullPath(Path.Combine(absolute, "ignored"));

            Assert.Equal(Path.Combine(absolute, "stock.json"), full);
        }
        finally
        {
            Directory.Delete(absolute, recursive: true);
        }
    }

    [Fact]   // camelCase, кирилиця без \uXXXX, після атомарного запису не лишається .tmp, новий екземпляр читає те саме
    public void FileCatalogStore_WritesReadableJson_Atomically_AndReadsBack()
    {
        var dir = NewTempDir();
        try
        {
            var path = Path.Combine(dir, "items.json");
            var store = new FileCatalogStore(path);
            store.Add(Domain.Product.Create("C-1", "SKU-C1", "Цемент М400", "мішок", 40));

            var json = File.ReadAllText(path);
            Assert.Contains("\"name\": \"Цемент М400\"", json);
            Assert.DoesNotContain("\\u04", json);
            Assert.False(File.Exists(path + ".tmp"));

            var reloaded = new FileCatalogStore(path).GetById("C-1");
            Assert.NotNull(reloaded);
            Assert.Equal(40, reloaded.Quantity);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]   // зіпсований JSON — зрозумілий InvalidDataException з назвою файлу, JsonException збережено всередині
    public void FileCatalogStore_CorruptedJson_ThrowsInvalidDataException()
    {
        var dir = NewTempDir();
        try
        {
            var path = Path.Combine(dir, "items.json");
            File.WriteAllText(path, "[{\"id\": \"X\", oops");

            var ex = Assert.Throws<InvalidDataException>(() => new FileCatalogStore(path).List());

            Assert.Contains("items.json", ex.Message);
            Assert.IsType<System.Text.Json.JsonException>(ex.InnerException, exactMatch: false);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    private static string NewTempDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"crossapp-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        return dir;
    }
}
