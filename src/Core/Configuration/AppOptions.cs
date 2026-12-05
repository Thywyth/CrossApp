namespace Core.Configuration;

// Налаштування застосунку (тиждень 9). Звичайні класи без залежності від пакетів конфігурації:
// Cli заповнює їх через config.Get<AppOptions>(), а Core лише читає значення.
public sealed class AppOptions
{
    public StorageOptions Storage { get; init; } = new();
    public LoggingOptions Logging { get; init; } = new();
    public WarehouseOptions Warehouse { get; init; } = new();
    public string EnvironmentName { get; init; } = "Development";
}

public sealed class StorageOptions
{
    public string DataPath { get; init; } = "data";
    public string FileName { get; init; } = "items.json";

    // Відносний DataPath рахується від явно переданого базового каталогу (не від поточного робочого),
    // тому запуск з будь-якого cwd дає той самий файл. Абсолютний DataPath використовується як є.
    public string ResolveFullPath(string baseDir)
    {
        var root = Path.IsPathRooted(DataPath) ? DataPath : Path.Combine(baseDir, DataPath);
        Directory.CreateDirectory(root);
        return Path.GetFullPath(Path.Combine(root, FileName));
    }
}

public sealed class LoggingOptions
{
    public string MinimumLevel { get; init; } = "Information";

    public bool IsDebug => MinimumLevel.Equals("Debug", StringComparison.OrdinalIgnoreCase)
                        || MinimumLevel.Equals("Trace", StringComparison.OrdinalIgnoreCase);
}

// Варіант «Склад»: одиниця виміру, яка підставляється, якщо її не вказали при додаванні товару
public sealed class WarehouseOptions
{
    public string DefaultUnit { get; init; } = "шт";
}
