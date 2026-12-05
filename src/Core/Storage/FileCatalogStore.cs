using System.Text.Encodings.Web;
using System.Text.Json;
using Core.Abstractions;
using Core.Domain;
using Core.Dto;

namespace Core.Storage;

// Файлове сховище: той самий контракт, інша механіка.
// Кеш у пам'яті, дозавантаження з JSON при першому зверненні, запис на диск після кожної зміни.
// На диск ідуть ProductDto (тиждень 3), а не сутності: мапінг робить Product.ToDto / Product.FromDto.
// Тиждень 9: шлях приходить з конфігурації (StorageOptions.ResolveFullPath), ключі JSON у camelCase,
// кирилиця без \uXXXX, запис атомарний (.tmp + File.Move).
public sealed class FileCatalogStore(string path) : ICatalogStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,   // запис: "id", "sku", "name", "unit", "quantity"
        PropertyNameCaseInsensitive = true,                 // читання: підходять і старі файли з "Id", "Sku" …
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping   // кирилиця як є; файл не вбудовується в HTML
    };

    private readonly Dictionary<string, Product> _cache = new(StringComparer.OrdinalIgnoreCase);
    private readonly string _path = Path.GetFullPath(path);
    private bool _loaded;

    public string FilePath => _path;

    private void EnsureLoaded()
    {
        if (_loaded) return;
        if (!File.Exists(_path))
        {
            _loaded = true;
            return;
        }

        List<ProductDto> dtos;
        try
        {
            dtos = JsonSerializer.Deserialize<List<ProductDto>>(File.ReadAllText(_path), Options) ?? [];
        }
        catch (JsonException ex)
        {
            // Технічна помилка формату: зрозуміле повідомлення з назвою файлу, початковий виняток — в InnerException
            throw new InvalidDataException($"Файл даних {_path} пошкоджено: {ex.Message}", ex);
        }

        _cache.Clear();
        for (var i = 0; i < dtos.Count; i++)
        {
            try
            {
                var product = Product.FromDto(dtos[i]);   // повторно перевіряє інваріанти
                _cache[product.Id] = product;
            }
            catch (ArgumentException ex)
            {
                throw new DomainException($"Файл даних {Path.GetFileName(_path)}, запис {i + 1}: {ex.Message.Split('\n')[0].Trim()}", ex);
            }
        }

        _loaded = true;
    }

    // Атомарний запис: спершу повний вміст у тимчасовий файл, потім одна операція заміни.
    // Якщо програма впаде посеред запису, зіпсованим буде лише .tmp, а основний файл лишиться цілим.
    private void Flush()
    {
        var dtos = _cache.Values.Select(product => product.ToDto()).ToList();
        var tmp = _path + ".tmp";
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        File.WriteAllText(tmp, JsonSerializer.Serialize(dtos, Options));
        File.Move(tmp, _path, overwrite: true);
    }

    public IReadOnlyList<Product> List()
    {
        EnsureLoaded();
        return _cache.Values.ToList();
    }

    public Product? GetById(string id)
    {
        EnsureLoaded();
        return _cache.GetValueOrDefault(id);
    }

    public void Add(Product item)
    {
        ArgumentNullException.ThrowIfNull(item);
        EnsureLoaded();

        if (_cache.ContainsKey(item.Id))
            throw new DomainException($"Запис з id={item.Id} уже існує.");

        _cache.Add(item.Id, item);
        Flush();
    }

    public void Update(Product item)
    {
        ArgumentNullException.ThrowIfNull(item);
        EnsureLoaded();
        _cache[item.Id] = item;
        Flush();
    }

    public bool Remove(string id)
    {
        EnsureLoaded();

        if (!_cache.Remove(id)) return false;

        Flush();
        return true;
    }
}
