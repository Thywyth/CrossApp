using System.Reflection;
using Core;
using Core.Abstractions;
using Core.Configuration;
using Core.Domain;
using Core.Dto;
using Core.Events;
using Core.Import;
using Core.Reports;
using Core.Services;
using Core.Storage;
using Microsoft.Extensions.Configuration;

Console.OutputEncoding = System.Text.Encoding.UTF8;

// ===== ЛР9: конфігурація. Пізніше додане джерело перекриває попереднє:
// appsettings.json → appsettings.{Environment}.json → user-secrets → змінні CROSSAPP_* → аргументи --Ключ=значення
var envName = Environment.GetEnvironmentVariable("CROSSAPP_ENVIRONMENT") ?? "Development";
var config = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)   // файли налаштувань шукаються поруч із програмою, а не в поточному каталозі
    .AddJsonFile("appsettings.json", optional: false, reloadOnChange: false)
    .AddJsonFile($"appsettings.{envName}.json", optional: true)
    .AddUserSecrets(Assembly.GetExecutingAssembly(), optional: true)
    .AddEnvironmentVariables(prefix: "CROSSAPP_")
    .AddCommandLine(Array.FindAll(args, a => a.StartsWith("--") && a.Contains('=')))   // лише пари --Ключ=значення
    .Build();
var options = config.Get<AppOptions>() ?? new AppOptions();

// Проста змінна CROSSAPP_DATA_PATH перекриває розділ Storage
var legacyDataPath = Environment.GetEnvironmentVariable("CROSSAPP_DATA_PATH");
var storage = new StorageOptions
{
    DataPath = string.IsNullOrWhiteSpace(legacyDataPath) ? options.Storage.DataPath : legacyDataPath,
    FileName = options.Storage.FileName
};
string dataPath = storage.ResolveFullPath(AppContext.BaseDirectory);   // відносний шлях — від каталогу програми, не від cwd
string? apiKey = config["Integration:ApiKey"];                         // secret: друкуємо лише факт наявності

if (args.Contains("--info") || args.Contains("--env"))
{
    PrintEnvironmentInfo();
    return 0;
}

// ЛР7: підкоманди звітів report-*. Аргументи, що починаються з "--" (наприклад --file), назвою звіту не є
string? command = args.FirstOrDefault(a => !a.StartsWith("--"));
bool isReport = command is not null && command.StartsWith("report", StringComparison.OrdinalIgnoreCase);

// ЛР8: асинхронний імпорт — import [шлях] або import-big; прапорці --timeout <мс>, --stream, --file
bool isImport = command is "import" or "import-big" or "import-data";

// ЛР9: config — показати налаштування; export — записати каталог у файл даних; add — додати товар у файл даних
if (command is "config" or "export" or "add")
{
    PrintConfigHeader(options, storage, dataPath, apiKey, envName, config);
    try
    {
        var fileStore = new FileCatalogStore(dataPath);
        return command switch
        {
            "export" => RunExport(fileStore),
            "add" => RunAdd(new CatalogService(fileStore), fileStore, args, options.Warehouse.DefaultUnit),
            _ => PrintStoredCount(fileStore)
        };
    }
    catch (InvalidDataException ex)   // зіпсований JSON у файлі даних — повідомлення, а не stack trace
    {
        Console.WriteLine($"Помилка: {ex.Message}");
        return 1;
    }
    catch (DomainException ex)
    {
        Console.WriteLine($"Дані відхилено: {ex.Message}");
        return 1;
    }
}

// ЛР6 (без аргументів), ЛР5 (--lab5), ЛР7 (report-*), ЛР8 (import): сервісний шар; --file / --cache / --factory / --empty обирають сховище
if (args.Length == 0 || isReport || isImport || args.Contains("--lab5") || args.Contains("--file") || args.Contains("--cache") || args.Contains("--factory"))
{
    try
    {
        // ===== Composition root: єдине місце, де створюються конкретні класи і зв'язуються між собою =====
        bool useFile = args.Contains("--file");

        ICatalogStore store;
        if (args.Contains("--factory"))
        {
            store = StoreFactory.Create(args, dataPath);     // додаткове завдання 3: той самий вибір через фабрику
        }
        else
        {
            store = useFile
                ? new FileCatalogStore(dataPath)
                : args.Contains("--empty") || isImport
                    ? new InMemoryCatalogStore()                     // ЛР7: порожнє джерело; ЛР8: імпорт у порожнє сховище
                    : new InMemoryCatalogStore(SampleData.Products());

            if (args.Contains("--cache"))
                store = new CachingCatalogStore(store);      // додаткове завдання 1: декоратор
        }

        var service = new CatalogService(store);         // ручний DI: залежність передається через конструктор

        if (isReport)
        {
            RunReport(command!, service);
            return 0;
        }

        if (isImport)
        {
            if (command == "import-data")
            {
                PrintConfigHeader(options, storage, dataPath, apiKey, envName, config);
            }
            return await RunImportAsync(service, command!, args, dataPath);   // top-level await: Main стає async Task<int>
        }

        if (args.Contains("--lab5"))
        {
            RunCatalogDemo(service, store, useFile ? dataPath : null);
            return 0;
        }

        // ЛР6: журнал подій. Шлях через Path.Combine, каталог створює код
        string logPath = Path.Combine(AppContext.BaseDirectory, "logs", "app.log");
        Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);

        // Додаткове завдання 1: приймачі сповіщень передаються другому сервісу через конструктор
        string sinkLogPath = Path.Combine(AppContext.BaseDirectory, "logs", "sinks.log");
        INotificationSink[] sinks = [new ConsoleSink(), new FileSink(sinkLogPath)];
        var sinkService = new CatalogService(store, sinks);
        // ===== кінець composition root =====

        RunEventsDemo(service, sinkService, store, logPath, sinkLogPath);
        return 0;
    }
    // ЛР9: зіпсований файл даних у будь-якому режимі з --file — зрозуміле повідомлення, а не stack trace
    catch (InvalidDataException ex)
    {
        Console.WriteLine($"Помилка: {ex.Message}");
        return 1;
    }
}

// Прапорець --convert: детальний вивід конвертації ImportResult у доменні сутності (за замовчуванням data/sample.csv)
if (args.Contains("--convert"))
{
    string convertPath = args.FirstOrDefault(a => a != "--" && !a.StartsWith('-')) ?? Path.Combine("data", "sample.csv");
    return RunConversionDemo(convertPath);
}

// Прапорець --extra: демонстрація додаткових завдань 2 і 3 ЛР4
if (args.Contains("--extra"))
{
    RunExtraTasksDemo();
    return 0;
}

// Прапорець --domain або --lab4 — демонстрація ЛР4
if (args.Contains("--domain") || args.Contains("--lab4"))
{
    RunDomainDemo();
    return 0;
}

// Пошук аргументу шляху до файлу імпорту: пропускаємо розділювач "--" та будь-які прапорці "-"
string? inputPath = args.FirstOrDefault(a => a != "--" && !a.StartsWith('-'));

if (!string.IsNullOrEmpty(inputPath))
{
    if (!File.Exists(inputPath))
    {
        Console.WriteLine($"Помилка: файл не знайдено за шляхом: {Path.GetFullPath(inputPath)}");
        return 1;
    }

    string fileName = Path.GetFileName(inputPath).ToLowerInvariant();
    string extension = Path.GetExtension(inputPath).ToLowerInvariant();

    switch (extension)
    {
        case ".csv" when fileName.Contains("mixed"):
            ProcessMixedCsv(inputPath);
            break;

        case ".csv":
            ProcessProductImport(ProductCsvImporter.Load(inputPath), "CSV");
            break;

        case ".json":
            ProcessProductImport(ProductJsonImporter.Load(inputPath), "JSON");
            break;

        default:
            Console.WriteLine($"Помилка: непідтримуваний формат файлу '{extension}'. Очікується .csv або .json");
            return 1;
    }
} 

return 0;

static void RunCatalogDemo(CatalogService service, ICatalogStore store, string? dataPath)
{
    Console.WriteLine("=== ЛАБОРАТОРНА РОБОТА 5: СЕРВІСНИЙ ШАР, ДВА СХОВИЩА, РУЧНИЙ DI ===");
    Console.WriteLine($"Сховище: {(store is CachingCatalogStore ? store.ToString() : store.GetType().Name)}");
    if (dataPath is not null)
    {
        Console.WriteLine($"Файл даних: {dataPath}");
    }

    Console.WriteLine($"Записів на початку: {service.All().Count}");
    Console.WriteLine();

    Console.WriteLine("--- Сценарій 1: додати, змінити, знайти, показати список ---");
    Product created = service.Add("SKU-201", "Сметана 20% 350г", "шт", 50);
    Console.WriteLine($"Додано           : {created}");

    service.Receive(created.Id, 25);
    Console.WriteLine($"Прихід (+25)     : {service.Find(created.Id)}");

    service.Issue(created.Id, 10);
    Console.WriteLine($"Видача (-10)     : {service.Find(created.Id)}");

    Console.WriteLine($"Пошук id={created.Id}: {service.Find(created.Id)?.ToString() ?? "запису немає"}");
    Console.WriteLine($"Пошук id=NONE    : {service.Find("NONE")?.ToString() ?? "запису немає (null)"}");

    if (service.Find("P-016") is not null)
    {
        Console.WriteLine($"Видалено P-016   : {service.Remove("P-016")}");
    }

    Console.WriteLine();
    IReadOnlyList<Product> all = service.All();
    Console.WriteLine($"Список товарів ({all.Count}):");
    Console.WriteLine($"  {"Id",-9} {"SKU",-9} {"Назва",-36} {"К-сть",6} Од.");
    foreach (Product p in all)
    {
        Console.WriteLine($"  {p.Id,-9} {p.Sku,-9} {p.Name,-36} {p.Quantity,6} {p.Unit}");
    }

    Console.WriteLine();
    Console.WriteLine("--- Сценарій 2: відмови з людським повідомленням ---");
    TryDo("Прихід для неіснуючого id", () => service.Receive("NONE", 5));
    TryDo("Дубль id у сховищі", () => store.Add(service.Find(created.Id)!));
    TryDo("Видача понад залишок", () => service.Issue(created.Id, 10_000));
    TryDo("Додавання товару з порожнім SKU", () => service.Add("", "Товар без артикула", "шт", 1));

    Console.WriteLine();
    Console.WriteLine("--- Додаткове завдання 2: пошук за умовою Func<Product, bool> ---");
    IReadOnlyList<Product> lowStock = service.FindAll(p => p.Quantity < 50);
    Console.WriteLine($"Залишок < 50 ({lowStock.Count}): {string.Join(", ", lowStock.Select(p => $"{p.Sku}={p.Quantity}"))}");
    IReadOnlyList<Product> byKg = service.FindAll(p => p.Unit == "кг");
    Console.WriteLine($"Одиниця «кг» ({byKg.Count}): {string.Join(", ", byKg.Select(p => p.Sku))}");

    if (store is CachingCatalogStore cache)
    {
        Console.WriteLine();
        Console.WriteLine("--- Додаткове завдання 1: декоратор CachingCatalogStore ---");
        Console.WriteLine($"Читань з кешу: {cache.Hits}, звернень до внутрішнього сховища: {cache.Misses}");
    }

    Console.WriteLine();
    Console.WriteLine(dataPath is null
        ? $"Записів наприкінці: {service.All().Count}. Дані в пам'яті — після виходу з програми вони зникнуть."
        : $"Записів наприкінці: {service.All().Count}. Дані збережено у файл — повторний запуск з --file їх побачить.");
}

static void RunDomainDemo()
{
    Console.WriteLine("=== ЛАБОРАТОРНА РОБОТА 4: ДЕМОНСТРАЦІЯ ДОМЕННОЇ МОДЕЛІ ===");
    Console.WriteLine();

    Console.WriteLine("--- Сценарій 1: Успішна робота з доменною сутністю ---");
    Product product = Product.Create("P-001", "sku-101", "Молоко пастеризоване 2.5%", "пак", 100);
    Console.WriteLine($"Створено об'єкт   : {product}");

    product.RegisterArrival(50);
    Console.WriteLine($"Після приходу (+50): {product}");

    product.Issue(110);
    Console.WriteLine($"Після видачі (-110): {product}"); // Потім буде статус LowStock (<50)

    // Демонстрація мапінгу ToDto та FromDto
    ProductDto dto = product.ToDto();
    Product restored = Product.FromDto(dto);
    Console.WriteLine($"Відновлено з DTO  : {restored}");
    Console.WriteLine();

    Console.WriteLine("--- Сценарій 2: Порушення інваріантів домену ---");
    TryDo("Видача більша за залишок", () => product.Issue(1000));
    TryDo("Прихід з від'ємною кількістю", () => product.RegisterArrival(-10));
    TryDo("Створення з порожнім SKU", () => Product.Create("P-002", "", "Хліб пшеничний", "шт", 10));
    TryDo("Створення з від'ємним залишком", () => Product.Create("P-003", "SKU-103", "Сир Гауда", "кг", -5));

    Console.WriteLine();
    Console.WriteLine($"Фінальний стан об'єкта не змінився після відмов: {product}");
    Console.WriteLine();

    Console.WriteLine("--- Сценарій 3 (Додаткове завдання): Конвертація DTO 3-го тижня у Домен ---");
    ImportResult<ProductDto> csvResult = ProductCsvImporter.Load(Path.Combine("data", "sample.csv"));
    var (domainProducts, domainErrors) = Product.CreateFromImport(csvResult);

    Console.WriteLine($"Успішно перетворено в доменні сутності: {domainProducts.Count} записів");
    Console.WriteLine($"Усього помилок (включаючи інваріанти): {domainErrors.Count}");
}

static void RunExtraTasksDemo()
{
    Console.WriteLine("=== ЛАБОРАТОРНА РОБОТА 4: ДОДАТКОВІ ЗАВДАННЯ 2 І 3 ===");
    Console.WriteLine();

    Console.WriteLine("--- Додаткове завдання 2: інваріант двох сутностей (Warehouse + Product) ---");
    var receiving = new StockReceivingService();
    Warehouse warehouse = Warehouse.Create("W-01", "Холодильний термінал", "Корпус Б", 500);
    Product milk = Product.Create("P-001", "SKU-101", "Молоко пастеризоване 2.5%", "пак", 100);
    Product cheese = Product.Create("P-003", "SKU-103", "Сир Гауда", "кг", 45);
    Product bread = Product.Create("P-002", "SKU-102", "Хліб пшеничний", "шт", 10);

    receiving.Place(warehouse, milk);
    receiving.Place(warehouse, cheese);
    Console.WriteLine($"Розміщено 2 товари      : {warehouse}");

    receiving.Receive(warehouse, milk, 200);
    Console.WriteLine($"Прихід молока (+200)    : {warehouse}");

    TryDo("Прихід понад місткість складу", () => receiving.Receive(warehouse, cheese, 300));
    TryDo("Повторне розміщення того ж SKU", () => receiving.Place(warehouse, milk));
    TryDo("Прихід товару, якого немає на складі", () => receiving.Receive(warehouse, bread, 10));

    Console.WriteLine($"Стан складу після відмов: {warehouse}");
    foreach (Product product in warehouse.Products)
    {
        Console.WriteLine($"  {product}");
    }

    Console.WriteLine();

    Console.WriteLine("--- Додаткове завдання 3: enum OrderStatus (Draft, Confirmed, Cancelled) і допустимі переходи ---");
    Order order = Order.Create("O-001", "C-015");
    Console.WriteLine($"Створено                : {order}");
    TryDo("Підтвердження порожнього замовлення", () => order.Confirm());

    order.AddLine("sku-101", "Молоко пастеризоване 2.5%", 42.50m, 20);
    order.AddLine("SKU-103", "Сир Гауда", 389.90m, 2);
    TryDo("Рядок з нульовою кількістю", () => order.AddLine("SKU-102", "Хліб пшеничний", 28.00m, 0));
    Console.WriteLine($"Додано 2 рядки          : {order}");
    foreach (OrderLine line in order.Lines)
    {
        Console.WriteLine($"  {line.Sku} {line.Name} — {line.Quantity} x {line.Price:F2} = {line.Total:F2} грн");
    }

    order.Confirm();
    Console.WriteLine($"Confirm()               : стан {order.Status}");
    TryDo("Додавання рядка до підтвердженого замовлення", () => order.AddLine("SKU-102", "Хліб пшеничний", 28.00m, 5));
    TryDo("Повторне підтвердження", () => order.Confirm());

    order.Cancel();
    Console.WriteLine($"Cancel()                : стан {order.Status}");
    TryDo("Підтвердження скасованого замовлення", () => order.Confirm());
    TryDo("Повторне скасування", () => order.Cancel());

    Console.WriteLine();

    Console.WriteLine("--- Додатково: стан товару ProductState і допустимі переходи (switch expression) ---");
    Product yogurt = Product.Create("P-020", "SKU-120", "Йогурт полуничний 2.5%", "шт", 30);
    Console.WriteLine($"Створено                : {yogurt.Sku}, стан {yogurt.State}, залишок {yogurt.Quantity}");

    yogurt.Suspend();
    Console.WriteLine($"Suspend()               : стан {yogurt.State}");
    TryDo("Видача призупиненого товару", () => yogurt.Issue(5));
    TryDo("Повторне призупинення", () => yogurt.Suspend());

    yogurt.Resume();
    Console.WriteLine($"Resume()                : стан {yogurt.State}");
    TryDo("Зняття з обліку товару із залишком", () => yogurt.Discontinue());

    yogurt.Issue(30);
    yogurt.Discontinue();
    Console.WriteLine($"Issue(30) + Discontinue(): стан {yogurt.State}, залишок {yogurt.Quantity}");

    TryDo("Повернення знятого з обліку товару", () => yogurt.Resume());
    TryDo("Прихід на знятий з обліку товар", () => yogurt.RegisterArrival(10));
}

static int RunConversionDemo(string path)
{
    if (!File.Exists(path))
    {
        Console.WriteLine($"Помилка: файл не знайдено за шляхом: {Path.GetFullPath(path)}");
        return 1;
    }

    ImportResult<ProductDto> importResult = Path.GetExtension(path).ToLowerInvariant() == ".json"
        ? ProductJsonImporter.Load(path)
        : ProductCsvImporter.Load(path);

    var (products, errors) = Product.CreateFromImport(importResult);

    // CreateFromImport спочатку копіює помилки імпортера, а потім додає помилки інваріантів
    int importErrorCount = importResult.Errors.Count;
    IEnumerable<string> importErrors = errors.Take(importErrorCount);
    IEnumerable<string> invariantErrors = errors.Skip(importErrorCount);

    Console.WriteLine($"=== Конвертація ImportResult у доменні сутності: {Path.GetFileName(path)} ===");
    Console.WriteLine($"Записів після імпорту (DTO): {importResult.Items.Count}");
    Console.WriteLine();

    Console.WriteLine($"--- Доменні сутності Product: {products.Count} ---");
    foreach (Product product in products)
    {
        Console.WriteLine($"  {product}");
    }

    Console.WriteLine();
    Console.WriteLine($"--- Відхилено імпортером (розбір рядка, ЛР3): {importErrorCount} ---");
    foreach (string err in importErrors)
    {
        Console.WriteLine($"  ! {err}");
    }

    Console.WriteLine();
    Console.WriteLine($"--- Відхилено доменом (інваріанти Product, ЛР4): {errors.Count - importErrorCount} ---");
    foreach (string err in invariantErrors)
    {
        Console.WriteLine($"  ! {err}");
    }

    Console.WriteLine(new string('-', 68));
    Console.WriteLine($"[СТАТИСТИКА КОНВЕРТАЦІЇ] Сутностей: {products.Count} | Помилок імпорту: {importErrorCount} | Порушень інваріантів: {errors.Count - importErrorCount}");
    return 0;
}

// ЛР8: асинхронний імпорт з Ctrl+C, таймаутом і роздільною обробкою скасування, доменних і технічних помилок.
// Ланцюжок токена: cts.Token (Cli) -> service.ImportAsync -> importer.LoadAsync -> DeserializeAsync
static async Task<int> RunImportAsync(CatalogService service, string command, string[] args, string dataFilePath)
{
    // Позиційні аргументи (без прапорців "--…" і без значення після --timeout): [0] — команда, [1] — шлях
    var positional = new List<string>();
    int? timeoutMs = null;
    for (int i = 0; i < args.Length; i++)
    {
        if (args[i] == "--timeout" && i + 1 < args.Length && int.TryParse(args[i + 1], out int ms))
        {
            timeoutMs = ms;
            i++;
        }
        else if (!args[i].StartsWith("--"))
        {
            positional.Add(args[i]);
        }
    }

    bool stream = args.Contains("--stream");
    string path = command switch
    {
        "import-big" => Path.Combine(AppContext.BaseDirectory, "data", "big.json"),
        "import-data" => dataFilePath,   // ЛР9: імпорт колекції з файлу даних, шлях якого задає конфігурація
        _ => positional.Count > 1 ? positional[1] : Path.Combine("data", "import.json")
    };

    using var cts = new CancellationTokenSource();
    ConsoleCancelEventHandler onCancelKey = (_, e) =>
    {
        e.Cancel = true;   // не завершувати процес — лише подати сигнал скасування
        cts.Cancel();
    };
    Console.CancelKeyPress += onCancelKey;

    int events = 0;
    service.Changed += (_, _) => events++;
    var importer = new JsonCatalogImporter();
    var progress = new ConsoleProgress();

    try
    {
        if (command == "import-big" && !File.Exists(path))
        {
            Console.WriteLine($"Генерую великий файл для демонстрації скасування: {path}");
            await GenerateBigFileAsync(path, 1_000_000, cts.Token);
        }

        Console.WriteLine($"=== ЛР8: асинхронний імпорт {Path.GetFullPath(path)} ===");
        Console.WriteLine(stream
            ? "Режим: потоковий (IAsyncEnumerable + await foreach)"
            : timeoutMs is int t ? $"Режим: зі списку, таймаут {t} мс (зв'язані токени)" : "Режим: зі списку");
        Console.WriteLine("Ctrl+C — скасувати імпорт");

        int added;
        if (stream)
        {
            if (timeoutMs is int streamTimeout)
            {
                cts.CancelAfter(streamTimeout);   // таймаут через сам CancellationTokenSource
            }
            added = await service.ImportStreamAsync(importer, path, cts.Token);
        }
        else if (timeoutMs is int ms)
        {
            added = await service.ImportWithTimeoutAsync(importer, path, TimeSpan.FromMilliseconds(ms), cts.Token, progress);
        }
        else
        {
            added = await service.ImportAsync(importer, path, cts.Token, progress);
        }

        progress.Finish();
        Console.WriteLine($"Імпортовано записів: {added}");
        Console.WriteLine($"Подій Added: {events}; записів у сховищі: {service.All().Count}");
        return 0;
    }
    // Порядок важливий: скасування — очікувана ситуація, а не збій, тому воно обробляється першим
    catch (OperationCanceledException)
    {
        progress.Finish();
        Console.WriteLine("Імпорт скасовано.");
        Console.WriteLine($"До скасування додано записів: {events}");
        return 2;
    }
    catch (TimeoutException ex)
    {
        progress.Finish();
        Console.WriteLine($"Імпорт скасовано: {ex.Message}");
        Console.WriteLine($"До скасування додано записів: {events}");
        return 2;
    }
    catch (DomainException ex)
    {
        progress.Finish();
        Console.WriteLine($"Дані відхилено: {ex.Message}");
        return 1;
    }
    catch (FileNotFoundException)
    {
        Console.WriteLine($"Файл не знайдено: {Path.GetFullPath(path)}");
        return 1;
    }
    catch (System.Text.Json.JsonException ex)
    {
        progress.Finish();
        Console.WriteLine($"Файл не є коректним JSON: {ex.Message}");
        return 1;
    }
    finally
    {
        Console.CancelKeyPress -= onCancelKey;   // обробник не має пережити cts
    }
}

// ===== ЛР9: конфігурація, експорт і додавання у файл даних =====

static void PrintConfigHeader(AppOptions options, StorageOptions storage, string dataPath, string? apiKey,
                              string envName, IConfigurationRoot config)
{
    Console.WriteLine($"Середовище : {options.EnvironmentName} (CROSSAPP_ENVIRONMENT={envName}), лог: {options.Logging.MinimumLevel}");
    Console.WriteLine($"Файл даних : {dataPath}");
    Console.WriteLine(apiKey is null ? "ApiKey: не заданий" : $"ApiKey: присутній, довжина {apiKey.Length}");

    if (options.Logging.IsDebug)   // детальніший вивід лише в профілі Development (MinimumLevel = Debug)
    {
        Console.WriteLine($"[debug] Storage:DataPath = {storage.DataPath}, Storage:FileName = {storage.FileName}, " +
                          $"CROSSAPP_DATA_PATH = {Environment.GetEnvironmentVariable("CROSSAPP_DATA_PATH") ?? "(не задано)"}");
        Console.WriteLine($"[debug] Warehouse:DefaultUnit = {options.Warehouse.DefaultUnit}");
        Console.WriteLine($"[debug] Поточний каталог (cwd)  : {Environment.CurrentDirectory}");
        Console.WriteLine($"[debug] Каталог програми        : {AppContext.BaseDirectory}");
        Console.WriteLine($"[debug] Джерела конфігурації    : {string.Join(" → ", config.Providers.Select(p => p.ToString()))}");
    }
}

static int PrintStoredCount(FileCatalogStore store)
{
    Console.WriteLine($"Записів у файлі даних: {store.List().Count}");
    return 0;
}

// Експорт усієї колекції в JSON: каталог складу записується у файл даних через FileCatalogStore
// (атомарний запис, camelCase, кирилиця як є). Наявні записи оновлюються, нові додаються.
static int RunExport(FileCatalogStore store)
{
    IReadOnlyList<Product> catalog = SampleData.Products();
    foreach (Product product in catalog)
    {
        if (store.GetById(product.Id) is null)
        {
            store.Add(product);
        }
        else
        {
            store.Update(product);
        }
    }

    Console.WriteLine($"Експортовано {catalog.Count} записів.");
    Console.WriteLine($"Записів у файлі: {store.List().Count}");
    Console.WriteLine($"{Path.GetFileName(store.FilePath)} (перший запис):");
    foreach (string line in File.ReadLines(store.FilePath).Take(9))
    {
        Console.WriteLine($"  {line}");
    }
    Console.WriteLine("  …");
    return 0;
}

// add <sku> <назва> <кількість> [одиниця] — якщо одиницю не вказано, береться Warehouse:DefaultUnit
static int RunAdd(CatalogService service, FileCatalogStore store, string[] args, string defaultUnit)
{
    var positional = Array.FindAll(args, a => !a.StartsWith("--"));
    if (positional.Length < 4 || !int.TryParse(positional[3], out int quantity))
    {
        Console.WriteLine("Використання: add <sku> <назва> <кількість> [одиниця]");
        return 1;
    }

    string unit = positional.Length > 4 ? positional[4] : defaultUnit;
    try
    {
        Product added = service.Add(positional[1], positional[2], unit, quantity);
        Console.WriteLine($"Додано: {added}{(positional.Length > 4 ? "" : $"  (одиниця з Warehouse:DefaultUnit)")}");
        Console.WriteLine($"Записів у файлі: {store.List().Count}");
        return 0;
    }
    catch (ArgumentException ex)
    {
        Console.WriteLine($"Некоректні дані: {ex.Message.Split('\n')[0].Trim()}");
        return 1;
    }
}

// Великий JSON для демонстрації Ctrl+C і таймауту: записується асинхронно, з тим самим токеном
static async Task GenerateBigFileAsync(string path, int count, CancellationToken ct)
{
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    try
    {
        await using var file = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 4096, useAsync: true);
        await System.Text.Json.JsonSerializer.SerializeAsync(file, SampleData.Generate(count).Select(p => p.ToDto()), cancellationToken: ct);
    }
    catch (OperationCanceledException)
    {
        File.Delete(path);   // недописаний файл не залишаємо
        throw;
    }
}

// ЛР7: підкоманди звітів. Тут лише виклики ReportService і вивід — жодних Where / GroupBy
static void RunReport(string command, CatalogService service)
{
    IReadOnlyList<Product> items = service.All();
    Console.WriteLine($"=== ЛР7, {command}: записів у джерелі {items.Count} ===");

    switch (command)
    {
        case "report-top":
            Console.WriteLine("Топ-5 позицій за залишком (за спаданням; однаковий залишок — за SKU):");
            PrintLines(ReportService.TopByQuantity(items, 5));
            break;

        case "report-low":
            Console.WriteLine("Дефіцит: залишок менше 10 (за зростанням залишку):");
            PrintLines(ReportService.LowStock(items, 10));
            break;

        case "report-groups":
            Console.WriteLine("Групування за одиницею виміру (за спаданням сумарного залишку):");
            PrintGroups(ReportService.ByUnit(items));
            break;

        case "report-sum":
            var t = ReportService.Totals(items);
            Console.WriteLine($"  позицій {t.Items}, всього {t.Total}, середнє {t.Average:F2}, макс {t.Max}");
            break;

        case "report-lazy":
            RunLazyDemo(items);
            break;

        case "report-all":
            foreach (string sub in new[] { "report-top", "report-low", "report-groups", "report-sum" })
            {
                Console.WriteLine();
                RunReport(sub, service);
            }
            break;

        // Додаткове завдання 1: Join і GroupJoin двох колекцій (товари × переміщення)
        case "report-moves":
            IReadOnlyList<StockMovement> movements = SampleData.Movements();
            Console.WriteLine($"Join: переміщення з назвою товару (переміщень {movements.Count}, з товаром знайдено):");
            IReadOnlyList<MovementLine> lines = ReportService.MovementLines(items, movements);
            foreach (MovementLine l in lines)
            {
                Console.WriteLine($"  {l.Date:dd.MM.yyyy}  {l.Sku,-8} {l.Name,-36} {l.Delta,5:+0;-0}");
            }
            Console.WriteLine($"  рядків: {lines.Count} (переміщення товару P-099 відкинуто — такого товару немає)");
            Console.WriteLine();
            Console.WriteLine("GroupJoin + TopBy: топ-5 товарів за кількістю переміщень:");
            foreach (MovementSummary s in ReportService.TopMovers(items, movements, 5))
            {
                Console.WriteLine($"  {s.Sku,-8} {s.Name,-36} переміщень: {s.Movements,2}  разом: {s.NetDelta,5:+0;-0}");
            }
            break;

        // Додаткове завдання 3: той самий звіт у синтаксисі запитів
        case "report-groups-query":
            IReadOnlyList<GroupSummary> methodSyntax = ReportService.ByUnit(items);
            IReadOnlyList<GroupSummary> querySyntax = ReportService.ByUnitQuery(items);
            Console.WriteLine("Синтаксис запитів (from … group … by … into g … select):");
            PrintGroups(querySyntax);
            Console.WriteLine($"Результат збігається з методним синтаксисом (ByUnit): {methodSyntax.SequenceEqual(querySyntax)}");
            break;

        // Додаткове завдання 4: замір часу на 100 000 згенерованих записів
        case "report-bench":
            const int count = 100_000;
            IReadOnlyList<Product> generated = SampleData.Generate(count);
            Console.WriteLine($"Звіт «дефіцит < 50» на {count:N0} згенерованих записів, середнє з 5 запусків:");
            foreach (BenchmarkResult r in ReportBenchmark.Run(generated, 50))
            {
                Console.WriteLine($"  {r.Variant,-40} рядків: {r.Rows,6}  час: {r.Milliseconds,8:F2} мс");
            }
            break;

        default:
            Console.WriteLine("Підкоманди: report-top | report-low | report-groups | report-sum | report-lazy | report-all");
            Console.WriteLine("Додаткові:  report-moves | report-groups-query | report-bench");
            Console.WriteLine("Прапорці:   --file (файлове сховище), --empty (порожнє джерело)");
            break;
    }

    static void PrintLines(IReadOnlyList<StockLine> lines)
    {
        if (lines.Count == 0)
        {
            Console.WriteLine("  (немає позицій)");
            return;
        }

        Console.WriteLine($"  {"SKU",-10} {"Назва",-36} {"К-сть",6} Од.");
        foreach (StockLine l in lines)
        {
            Console.WriteLine($"  {l.Sku,-10} {l.Name,-36} {l.Quantity,6} {l.Unit}");
        }
    }

    static void PrintGroups(IReadOnlyList<GroupSummary> groups)
    {
        if (groups.Count == 0)
        {
            Console.WriteLine("  (немає груп)");
            return;
        }

        foreach (GroupSummary g in groups)
        {
            Console.WriteLine($"  {g.Key,-6} позицій: {g.Count,3}  сумарно: {g.TotalQuantity,6}");
        }
    }
}

// ЛР7, крок 3: відкладене виконання. Запит будує ReportService.LowStockQuery (без ToList),
// а Cli лише рахує його результат до і після зміни джерела.
static void RunLazyDemo(IReadOnlyList<Product> items)
{
    var source = items.ToList();   // локальний список: service.All() щоразу повертає новий знімок
    IEnumerable<StockLine> query = ReportService.LowStockQuery(source, 10);   // запит побудовано, але не виконано

    Console.WriteLine($"Дефіцитних до змін: {query.Count()}");

    source.Add(Product.Create("tmp00001", "SKU-999", "Сіль кухонна 1кг", "пак", 3));
    Console.WriteLine("source.Add(Сіль кухонна, залишок 3)");
    Console.WriteLine($"Дефіцитних після змін: {query.Count()}   ← той самий запит, інше число: Count() виконав його заново");

    List<StockLine> snapshot = query.ToList();   // результат зафіксовано
    source.Clear();
    Console.WriteLine("snapshot = query.ToList(); source.Clear()");
    Console.WriteLine($"Запит після очищення джерела: {query.Count()}");
    Console.WriteLine($"У знімку лишилось: {snapshot.Count}   ← знімок не залежить від джерела");
}

static void RunEventsDemo(CatalogService service, CatalogService sinkService, ICatalogStore store, string logPath, string sinkLogPath)
{
    Console.WriteLine("=== ЛАБОРАТОРНА РОБОТА 6: ДОМЕННІ ПОДІЇ, ДЕЛЕГАТИ ACTION/FUNC, ЛЯМБДИ ===");
    Console.WriteLine($"Сховище: {(store is CachingCatalogStore ? store.ToString() : store.GetType().Name)}");
    Console.WriteLine($"Журнал подій: {logPath}");
    File.AppendAllText(logPath, $"--- запуск {DateTime.Now:yyyy-MM-dd HH:mm:ss} ---{Environment.NewLine}");
    Console.WriteLine();

    // Підписник 1: локальний метод. Має стале ім'я, тому його можна і підписати (+=), і відписати (-=)
    void OnCatalogChanged(object? sender, CatalogChangedEventArgs e)
    {
        var line = ChangeLog.Format(e);
        Console.WriteLine(line);
        try
        {
            File.AppendAllText(logPath, line + Environment.NewLine);
        }
        catch (IOException ex)
        {
            Console.WriteLine($"  (не вдалося записати журнал: {ex.Message})");   // збій журналу не ламає операцію
        }
    }

    Console.WriteLine("--- Підписка: два обробники ---");
    service.Changed += OnCatalogChanged;
    Console.WriteLine("service.Changed += OnCatalogChanged;      // підписник 1: консоль + logs/app.log");

    // Підписник 2: лямбда із замиканням — змінює змінну changes, оголошену поза лямбдою
    int changes = 0;
    service.Changed += (_, _) =>
    {
        changes++;
        Console.WriteLine($"         ↳ підписник 2 (лямбда): changes = {changes}");
    };
    Console.WriteLine("service.Changed += (_, _) => changes++;   // підписник 2: лямбда-лічильник");
    Console.WriteLine();

    Console.WriteLine("--- Операції: одна успішна зміна = одна подія; обробники викликаються в порядку підписки ---");
    Product created = service.Add("SKU-301", "Йогурт питний персиковий 1л", "шт", 50);
    service.Receive(created.Id, 25);
    service.Issue(created.Id, 10);
    Console.WriteLine($"Подій отримано: {changes}");
    Console.WriteLine();

    Console.WriteLine("--- Сценарій відмови: виняток є, рядка події немає ---");
    TryEvent("Прихід з від'ємною кількістю", () => service.Receive(created.Id, -5));
    TryEvent("Прихід для неіснуючого id", () => service.Receive("NONE", 5));
    TryEvent("Видача понад залишок", () => service.Issue(created.Id, 10_000));
    Console.WriteLine($"Подій отримано: {changes} (не змінилось — невдалі операції подій не дали)");
    Console.WriteLine();

    Console.WriteLine("--- Відписка: service.Changed -= OnCatalogChanged; ---");
    service.Changed -= OnCatalogChanged;
    Console.WriteLine("service.Receive(created.Id, 5);   // після відписки");
    service.Receive(created.Id, 5);   // тиха операція: дані змінюються, рядка журналу немає
    Console.WriteLine($"Receive(+5) виконано, залишок {service.Find(created.Id)!.Quantity}: рядка журналу немає, у файл нічого не записано");
    Console.WriteLine($"Подій отримано: {changes} (+1 лише від лямбди-лічильника)");
    Console.WriteLine();

    Console.WriteLine("--- Func замість події: service.FindAll(p => p.Quantity < 10) ---");
    IReadOnlyList<Product> low = service.FindAll(p => p.Quantity < 10);
    Console.WriteLine($"Знайдено: {low.Count}");
    foreach (Product p in low)
    {
        Console.WriteLine($"  {p}");
    }
    Console.WriteLine();

    Console.WriteLine("--- Додаткове завдання 1: INotificationSink (ConsoleSink + FileSink) через конструктор ---");
    Console.WriteLine($"Файл приймача: {sinkLogPath}");
    Product kefir = sinkService.Add("SKU-302", "Кефір 1% 900г", "пак", 20);
    sinkService.Issue(kefir.Id, 5);
    sinkService.Remove(kefir.Id);
    Console.WriteLine($"Подій service.Changed за цей час: {changes} — інший екземпляр сервісу, підписка на подію його не стосується");
    Console.WriteLine();

    Console.WriteLine("--- Додаткове завдання 2: Action<string> у методі імпорту (data/sample.csv) ---");
    string csvPath = Path.Combine("data", "sample.csv");
    if (!File.Exists(csvPath))
    {
        Console.WriteLine($"Файл не знайдено: {Path.GetFullPath(csvPath)} (запускайте з кореня репозиторію)");
    }
    else
    {
        int skipped = 0;
        ImportResult<ProductDto> result = ProductCsvImporter.Load(csvPath, message =>
        {
            skipped++;   // замикання: лямбда змінює змінну skipped з Cli
            Console.WriteLine($"  пропущено → {message}");
        });
        Console.WriteLine($"Імпортовано: {result.Items.Count}, пропущено: {skipped}");
    }

    Console.WriteLine();
    Console.WriteLine($"Журнал подій дописано у файл: {logPath}");

    static void TryEvent(string title, Action action)
    {
        try
        {
            action();
            Console.WriteLine($"  {title}: операція НЕ впала — це помилка моделі!");
        }
        catch (Exception ex)
        {
            string firstLine = ex.Message.Split('\n')[0].Trim();   // ArgumentOutOfRange додає другий рядок «Actual value»
            Console.WriteLine($"  {title}: {ex.GetType().Name} — {firstLine}");
        }
    }
}

static void TryDo(string title, Action action)
{
    try
    {
        action();
        Console.WriteLine($"  [ПОМИЛКА МОДЕЛІ] {title}: виняток НЕ спрацював, інваріант відсутній!");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"  [УСПІХ ІНВАРІАНТА] {title}: {ex.GetType().Name} — {ex.Message}");
    }
}

static void ProcessProductImport(ImportResult<ProductDto> result, string format)
{
    Console.WriteLine($"=== Результат імпорту товарів ({format}) ===");
    Console.WriteLine($"Завантажено записів: {result.Items.Count}");
    Console.WriteLine(new string('-', 68));
    Console.WriteLine($" {"ID",-6} {"Артикул",-10} {"Назва товару",-34} {"К-сть",6} {"Од.",-4}");
    Console.WriteLine(new string('-', 68));

    foreach (ProductDto p in result.Items.Take(5))
    {
        Console.WriteLine($" {p.Id,-6} {p.Sku,-10} {p.Name,-34} {p.Quantity,6} {p.Unit,-4}");
    }

    Console.WriteLine(new string('-', 68));

    if (result.Errors.Count > 0)
    {
        Console.WriteLine($"Пропущено рядків: {result.Errors.Count}");
        foreach (string err in result.Errors)
        {
            Console.WriteLine($" ! {err}");
        }
    }

    int accepted = result.Items.Count;
    int rejected = result.Errors.Count;
    int total = accepted + rejected;
    double rejectedPct = total > 0 ? (double)rejected / total * 100 : 0;
    double acceptedPct = total > 0 ? (double)accepted / total * 100 : 0;

    Console.WriteLine(new string('-', 68));
    Console.WriteLine($"[СТАТИСТИКА ІМПОРТУ] Усього: {total} | Прийнято: {accepted} ({acceptedPct:F1}%) | Пропущено: {rejected} ({rejectedPct:F1}%)");
}

static void ProcessMixedCsv(string path)
{
    MixedImportResult result = MixedCsvImporter.Load(path);
    Console.WriteLine("=== Результат імпорту поліморфного файлу (Товари + Склади) ===");
    Console.WriteLine($"Товарів завантажено: {result.Products.Count}");
    foreach (ProductDto p in result.Products)
    {
        Console.WriteLine($"  [ТОВАР] {p.Id} {p.Sku} {p.Name} ({p.Quantity} {p.Unit})");
    }

    Console.WriteLine($"\nСкладів завантажено: {result.Warehouses.Count}");
    foreach (WarehouseDto w in result.Warehouses)
    {
        Console.WriteLine($"  [СКЛАД] {w.Id} {w.Name} ({w.Location}, місткість: {w.Capacity})");
    }

    if (result.Errors.Count > 0)
    {
        Console.WriteLine($"\nПропущено помилкових рядків: {result.Errors.Count}");
        foreach (string err in result.Errors)
        {
            Console.WriteLine($"  ! {err}");
        }
    }

    int accepted = result.Products.Count + result.Warehouses.Count;
    int rejected = result.Errors.Count;
    int total = accepted + rejected;
    double errorPct = total > 0 ? (double)rejected / total * 100 : 0;

    Console.WriteLine(new string('-', 68));
    Console.WriteLine($"[СТАТИСТИКА ЗМІШАНОГО ІМПОРТУ] Усього: {total} | Успішно: {accepted} | Помилок: {rejected} ({errorPct:F1}%)");
}

static void PrintEnvironmentInfo()
{
    EnvironmentReport report = EnvironmentInfo.Collect();
    Console.WriteLine("CrossApp - системна інформація середовища");
    Console.WriteLine("Студент            : Ціздин Роман, група ФЕІ-35");
    Console.WriteLine(new string('-', 52));
    Console.WriteLine($"ОС (OSDescription) : {report.OsDescription}");
    Console.WriteLine($"ОС (Environment)   : {report.OsVersion}");
    Console.WriteLine($"Архітектура процесу: {report.ProcessArchitecture}");
    Console.WriteLine($"Версія .NET (CLR)  : {report.DotNetVersion}");
    Console.WriteLine($"Runtime            : {report.Runtime}");
    Console.WriteLine($"RID (визначено)    : {report.DetectedRid}");
    Console.WriteLine($"RID (від .NET)     : {report.ReportedRid}");
    Console.WriteLine($"Каталог застосунку : {report.AppDirectory}");
    Console.WriteLine($"Поточний каталог   : {report.CurrentDirectory}");
    Console.WriteLine(new string('-', 52));
    Console.WriteLine($"Предметна область  : {report.Domain}");
}