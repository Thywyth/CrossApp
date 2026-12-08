# CrossApp — Практикум з крос-платформного програмування

**Студент:** Ціздин Роман, група ФЕІ-35  
**Семестровий проєкт:** Наскрізна розробка модульної системи обліку (тижні 1–16).

---

## 1. Предметна область (Domain)

- **Назва:** Склад (Warehouse Management System — продовольчі товари).
- **Призначення:** Облік надходження, руху та зберігання партій продовольчої продукції, контроль залишків і термінів придатності між різними складськими локаціями.
- **Ключові сутності:**
  * `Product` — доменна сутність номенклатури товарів із захищеними інваріантами залишку та бізнес-операціями.
  * `StockBatch` — партія продукції з фіксацією дати надходження, терміну придатності та собівартості.
  * `Warehouse` — складське приміщення чи зона зберігання (наприклад, сухий склад, холодильний термінал).
  * `Movement` — транзакція переміщення партій товарів між складами, оприбуткування або списання.

---

## 2. Архітектура та структура рішення (Solution)

Проєкт організовано за принципом відокремлення інтерфейсу користувача від ядра бізнес-логіки:

```text
CrossApp/
├── CrossApp.slnx            # Файл рішення нового формату (.slnx)
├── README.md                # Інженерна документація проєкту
├── .gitignore               # Правила виключення артефактів збірки (bin/, obj/, publish/)
├── data/                    # Тестові набори даних для імпорту
│   ├── sample.csv           # Базовий CSV-файл (10+ валідних записів, 3 тестові дефекти)
│   ├── sample.json          # Тестовий JSON-файл товарів
│   ├── mixed.csv            # Поліморфний CSV з префіксами (товари 'P' та склади 'W')
│   ├── import.json          # 17 товарів для асинхронного імпорту (ЛР8)
│   └── import_bad.json      # Імпорт із некоректним записом №3 (ЛР8)
├── tests/
│   ├── Core.Tests/          # xUnit-тести Core (ЛР8); посилання лише на Core
│   │   ├── TestData.cs            # Власний маленький набір даних для тестів
│   │   ├── CatalogServiceTests.cs # Інваріанти, DomainException, подія Changed
│   │   ├── ReportServiceTests.cs  # Звіти: [Theory], детермінований топ-N, порожнє джерело
│   │   ├── ImportTests.cs         # Async-імпорт: скасування, таймаут, прогрес, потік, зіпсований файл
│   │   └── StorageTests.cs        # Шляхи з конфігурації, атомарний JSON (ЛР9)
│   ├── Api.Tests/           # Інтеграційні тести Api на WebApplicationFactory (ЛР10, дод. завдання 4)
│   │   └── ProductApiTests.cs
│   └── Web.Tests/           # Тести клієнта Api з Web: 400 / 404 / 409 / недоступний Api (ЛР12)
│       └── ProductsApiClientTests.cs
├── docs/web-products.png    # Скріншот сторінки товарів (ЛР12)
└── src/
    ├── Contracts/           # ЛР12, дод. завдання 3: спільні DTO для Api і Web (без залежностей)
    │                        # ProductDto, SaveProductRequest, StockChangeRequest, PagedResult<T>, BatchDto
    │
    ├── Web/                 # ЛР12: Blazor Web App (Interactive Server) — клієнт Api; посилання лише на Contracts
    │   ├── Program.cs       # AddHttpClient<ProductsApiClient> з Api:BaseUrl
    │   ├── appsettings.json # Api:BaseUrl, Ui:LowStockThreshold
    │   ├── Contracts/       # ProductModel (форма, DataAnnotations), ApiResult
    │   ├── Services/ProductsApiClient.cs # Типізований HttpClient: список, пошук, CRUD, обробка помилок
    │   ├── Components/Pages/Products.razor    # /products — таблиця, пошук, сортування, видалення
    │   └── Components/Pages/ProductEdit.razor # /products/new і /products/{id} — форма
    │
    ├── Api/                 # HTTP API на Minimal API (ЛР10); посилання на Core та Infrastructure (ЛР11)
    │   ├── Program.cs       # DI, ProblemDetails, обробник винятків, OpenAPI + Scalar (лише Development)
    │   ├── Api.http         # Готові запити: повний цикл create-read-update-delete і помилки
    │   ├── Mapping/         # Product → ProductDto (самі DTO з ЛР12 — у src/Contracts)
    │   ├── Endpoints/ProductEndpoints.cs # Маршрути /api/products
    │   ├── Validation/      # FluentValidation-валідатори і фільтр ValidationFilter<T> (дод. завдання 2)
    │   ├── Errors/ApiExceptionHandler.cs # DomainException → 409, кривий JSON → 400 (дод. завдання 3)
    │   ├── Properties/launchSettings.json # Порт http://localhost:5080
    │   └── data/app.db      # База SQLite (створюється міграціями, у .gitignore) (ЛР11)
    │
    ├── Infrastructure/      # ЛР11: усе, що знає про EF Core; посилання на Core
    │   ├── Persistence/     # ProductRow, BatchRow (1:N), AppDbContext (Fluent API)
    │   ├── EfCatalogStore.cs # ICatalogStore на SQLite: Row ↔ Product через Product.Create
    │   ├── BatchJournal.cs  # Журнал надходжень (таблиця Batches)
    │   └── Migrations/      # Міграція InitialCreate + знімок моделі (у git)
    │
    ├── Core/                # Бібліотека класів (.NET Class Library)
    │   ├── Core.csproj      # Конфігурація (multi-targeting: net8.0;net10.0)
    │   ├── EnvironmentInfo.cs # Збір системних параметрів середовища
    │   ├── DomainException.cs # Виняток порушення бізнес-правила (ЛР8)
    │   ├── Configuration/
    │   │   └── AppOptions.cs  # Налаштування: Storage, Logging, Warehouse, EnvironmentName (ЛР9)
    │   ├── SampleData.cs    # 20 товарів, переміщення і генератор 100 000 записів (ЛР5, ЛР7)
    │   │
    │   ├── Abstractions/    # Контракти (ЛР5)
    │   │   ├── ICatalogStore.cs # Інтерфейс сховища: List / GetById / Add / Update / Remove
    │   │   ├── ICatalogImporter.cs # Асинхронний контракт імпорту: LoadAsync / StreamAsync (ЛР8)
    │   │   └── INotificationSink.cs # Приймач сповіщень (ЛР6, дод. завдання 1)
    │   │
    │   ├── Events/          # Доменні події (ЛР6)
    │   │   ├── CatalogChangeKind.cs      # enum Added / Received / Issued / Removed
    │   │   └── CatalogChangedEventArgs.cs # Дані події: Id, Kind, Delta, QuantityAfter, At
    │   │
    │   ├── Reports/         # Звіти через LINQ (ЛР7)
    │   │   ├── StockLine.cs            # record-DTO рядка звіту
    │   │   ├── GroupSummary.cs         # record-DTO групи
    │   │   ├── ReportService.cs        # Усі запити: LowStock, TopByQuantity, ByUnit, Totals (+ додаткові)
    │   │   ├── EnumerableExtensions.cs # Метод-розширення TopBy<T> (дод. завдання 2)
    │   │   ├── Movements.cs            # Переміщення і DTO для Join / GroupJoin (дод. завдання 1)
    │   │   └── ReportBenchmark.cs      # Замір часу Stopwatch (дод. завдання 4)
    │   │
    │   ├── Storage/         # Реалізації сховища (ЛР5)
    │   │   ├── InMemoryCatalogStore.cs # Словник у пам'яті
    │   │   ├── FileCatalogStore.cs     # JSON-файл (кеш + запис після кожної зміни)
    │   │   ├── JsonCatalogImporter.cs  # Async-імпорт JSON: FileStream(useAsync), DeserializeAsync (ЛР8)
    │   │   └── CachingCatalogStore.cs  # Декоратор-кеш над іншим сховищем (дод. завдання 1)
    │   │
    │   ├── Services/        # Сервісний шар (ЛР5)
    │   │   └── CatalogService.cs # Бізнес-операції + подія Changed (ЛР6) + FindAll(Func<Product, bool>)
    │   │
    │   ├── Domain/          # Доменна модель із поведінкою та інкапсуляцією (ЛР4)
    │   │   ├── Product.cs   # Багата доменна сутність (Rich Domain Model)
    │   │   ├── ProductState.cs # Стан життєвого циклу товару
    │   │   ├── Order.cs     # Замовлення на відвантаження (агрегат Order + OrderLine)
    │   │   ├── OrderLine.cs # Рядок замовлення
    │   │   ├── OrderStatus.cs # enum Draft / Confirmed / Cancelled (дод. завдання 3)
    │   │   ├── Warehouse.cs # Склад із захищеною колекцією товарів
    │   │   └── StockReceivingService.cs # Правило місткості складу (дод. завдання 2)
    │   │
    │   ├── Dto/             # Незмінні моделі передачі даних (record-типи)
    │   │   ├── ProductDto.cs
    │   │   ├── WarehouseDto.cs
    │   │   └── ImportResult.cs
    │   │
    │   └── Import/          # Логіка парсингу та імпорту даних
    │       ├── ProductCsvImporter.cs # Розбір CSV через switch expression та патерни
    │       ├── ProductJsonImporter.cs # Розбір JSON через System.Text.Json
    │       └── MixedCsvImporter.cs    # Розбір поліморфних записів за префіксами
    │
    └── Cli/                 # Консольний застосунок (.NET Console Executable)
        ├── Cli.csproj       # ProjectReference на Core, пакети конфігурації, UserSecretsId (ЛР9)
        ├── appsettings.json             # Базові налаштування, без secrets (ЛР9)
        ├── appsettings.Development.json # Профіль Development: детальний лог (ЛР9)
        ├── appsettings.Production.json  # Профіль Production: лише попередження (ЛР9)
        ├── StoreFactory.cs  # Фабрика сховища StoreFactory.Create(args) (ЛР5, дод. завдання 3)
        ├── ConsoleProgress.cs # IProgress<int> — відсотки імпорту в консолі (ЛР8, дод. завдання 3)
        ├── Notifications/   # ЛР6: формат рядка журналу і приймачі сповіщень
        │   ├── ChangeLog.cs   # Спільний формат рядка події
        │   ├── ConsoleSink.cs # INotificationSink → консоль (дод. завдання 1)
        │   └── FileSink.cs    # INotificationSink → файл logs/sinks.log (дод. завдання 1)
        └── Program.cs       # Composition root, підписка на події (ЛР6), демонстрації ЛР4–5, імпорт
```

### Призначення компонентів:

- **`src/Core` (Class Library):**
  * Компілюється у файл `.dll` і не має самостійної точки входу (`Main`).
  * Інкапсулює доменні сутності (`Domain/`), моделі DTO (`Dto/`) та логіку розбору вхідних файлів (`Import/`).
  * Не має залежностей від консолі чи файлової системи у доменній частині, що дозволяє підключати цей проєкт до Web API чи UI.
  * **Правило залежностей:** `Cli` -> `Core` (відсутні циклічні зв'язки).

- **`src/Cli` (Console Application):**
  * Виконуваний модуль (`.exe`), що взаємодіє з користувачем через консоль.
  * Відповідає за демонстрацію доменної моделі, обробку винятків, зчитування аргументів (`args`), перевірку наявності файлів та виведення таблиць і статистики.

---

## 3. Інструкція зі збірки та запуску

### Збірка всієї системи
```bash
dotnet build
```

### Збірка окремо бібліотеки Core (перевірка multi-targeting)
```bash
dotnet build src/Core/Core.csproj
```

### Сценарії запуску застосунку

```bash
# ЛР12: Blazor-клієнт — два процеси в двох терміналах
dotnet run --project src/Api --urls http://localhost:5080     # термінал 1: Api
dotnet run --project src/Web --urls http://localhost:5090     # термінал 2: Web → http://localhost:5090/products

# ЛР11: міграції бази SQLite (src/Api/data/app.db)
dotnet tool install --global dotnet-ef --version "10.*"      # один раз на машину
dotnet ef database update --project src/Infrastructure --startup-project src/Api

# ЛР10: HTTP API (порт 5080; Scalar UI — http://localhost:5080/scalar/v1)
dotnet run --project src/Api --urls http://localhost:5080
dotnet test                                                   # Core.Tests + Api.Tests

# ЛР9: конфігурація, експорт / імпорт колекції в JSON (файл даних — з appsettings.json)
dotnet run --project src/Cli -- config                     # показати налаштування, шлях до даних, наявність ApiKey
dotnet run --project src/Cli -- export                     # записати каталог (20 товарів) у data/items.json
dotnet run --project src/Cli -- import-data                # імпортувати колекцію з data/items.json
dotnet run --project src/Cli -- add SKU-401 "Борошно житнє" 12   # одиниця береться з Warehouse:DefaultUnit
dotnet run --project src/Cli -- config --Storage:FileName=other.json   # перевизначення аргументом

# ЛР8: unit-тести Core
dotnet test

# ЛР8: асинхронний імпорт (у порожнє сховище в пам'яті; з --file — у файлове сховище)
dotnet run --project src/Cli -- import                          # data/import.json → «Імпортовано записів: 17»
dotnet run --project src/Cli -- import data/import_bad.json     # «Дані відхилено: Запис 3: …»
dotnet run --project src/Cli -- import-big                      # 1 000 000 записів; натисніть Ctrl+C → «Імпорт скасовано.»
dotnet run --project src/Cli -- import-big --timeout 2000       # таймаут (зв'язані токени) → «Імпорт скасовано: …»
dotnet run --project src/Cli -- import-big --stream --timeout 300   # потоковий імпорт, скасування посеред файлу

# ЛР7: звіти через LINQ (прапорці --file і --empty обирають джерело, назвою звіту не вважаються)
dotnet run --project src/Cli -- report-top        # топ-5 за залишком
dotnet run --project src/Cli -- report-low        # дефіцит: залишок < 10
dotnet run --project src/Cli -- report-groups     # групування за одиницею виміру
dotnet run --project src/Cli -- report-sum        # кількість, сума, середнє, максимум
dotnet run --project src/Cli -- report-lazy       # демо відкладеного виконання
dotnet run --project src/Cli -- report-all        # чотири основні звіти поспіль
dotnet run --project src/Cli -- report-sum --empty   # порожнє джерело — без винятків
dotnet run --project src/Cli -- report-moves         # дод. 1: Join / GroupJoin
dotnet run --project src/Cli -- report-groups-query  # дод. 3: синтаксис запитів
dotnet run --project src/Cli -- report-bench         # дод. 4: Stopwatch на 100 000 записів

# ЛР6: доменні події — підписка, відписка, журнал bin/Debug/net10.0/logs/app.log (за замовчуванням, сховище в пам'яті)
dotnet run --project src/Cli

# ЛР6 з файловим сховищем (прапорці вибору сховища ЛР5 працюють і тут)
dotnet run --project src/Cli -- --file

# ЛР5: сервісний шар зі сховищем у пам'яті — дані зникають після виходу
dotnet run --project src/Cli -- --lab5

# ЛР5: файлове сховище — дані у файлі з конфігурації (з ЛР9: bin/Debug/net10.0/data/items.json), накопичуються між запусками
dotnet run --project src/Cli -- --lab5 --file

# ЛР5, додаткове завдання 1: декоратор-кеш над будь-яким сховищем
dotnet run --project src/Cli -- --lab5 --cache
dotnet run --project src/Cli -- --lab5 --file --cache

# ЛР5, додаткове завдання 3: вибір сховища через StoreFactory.Create(args)
dotnet run --project src/Cli -- --lab5 --factory --file

# ЛР4: демонстрація доменної моделі та інваріантів
dotnet run --project src/Cli -- --domain

# Детальна конвертація ImportResult у доменні сутності Product (за замовчуванням data/sample.csv)
dotnet run --project src/Cli -- --convert

# Конвертація файлу, де частину рядків відхиляє імпортер, а частину — інваріанти домену
dotnet run --project src/Cli -- --convert data/domain_test.csv

# Додаткові завдання 2 і 3: місткість складу, OrderStatus (Draft/Confirmed/Cancelled), стан товару
dotnet run --project src/Cli -- --extra

# Імпорт CSV-файлу з передачею аргументу шляху
dotnet run --project src/Cli -- data/sample.csv

# Імпорт JSON-файлу (автоматичний вибір парсера за розширенням .json)
dotnet run --project src/Cli -- data/sample.json

# Імпорт змішаного CSV-файлу товарів та складів (префікси P і W)
dotnet run --project src/Cli -- data/mixed.csv

# Перегляд системної діагностичної інформації середовища
dotnet run --project src/Cli -- --info
```

---

## 4. Доменна модель, інваріанти та інкапсуляція (ЛР4)

У межах 4-го тижня створено багату доменну модель (Rich Domain Model) для сутності `Product` (`src/Core/Domain/Product.cs`).

### Особливості архітектури сутності:
- **Інкапсуляція стану:** стан об'єкта захищено приватним полем `_quantity` та властивостями лише для читання (`{ get; }`). Зовнішній код не може довільно змінити залишок.
- **Приватний конструктор і фабрика:** конструктор оголошено як `private`, що унеможливлює створення об'єкта в обхід перевірок. Єдиний спосіб конструювання — статичний фабричний метод `Product.Create(...)`.
- **Контроль змін:** оприбуткування та видача товару виконуються виключно через бізнес-методи `RegisterArrival(amount)` та `Issue(amount)`.
- **Динамічний статус (Enum):** статус запасу `StockStatus` (`OutOfStock`, `LowStock`, `InStock`) обчислюється автоматично через `switch expression` на основі поточного заливочного обсягу.
- **Мапінг DTO:** методи `ToDto()` та `FromDto(dto)` забезпечують зв'язок із форматом даних 3-го тижня. При цьому `FromDto` гарантовано викликає фабрику `Create(...)`, проганяючи відновлені дані через усі доменні перевірки.

### Перелік доменних інваріантів (бізнес-правил)

1. **Обов'язковість ідентифікаторів та текстових полів:**
   * Поля `Id`, `Sku`, `Name` та `Unit` обов'язкові та не можуть бути порожніми або містити лише пробіли.
   * *Тип винятку:* `ArgumentException`.
2. **Невід'ємність початкового залишку:**
   * Початковий залишок товару `quantity` при створенні не може бути меншим за нуль (`< 0`).
   * *Тип винятку:* `ArgumentOutOfRangeException`.
3. **Коректність кількості в операціях:**
   * Кількість оприбуткування чи видачі `amount` має бути суворо більшою за нуль (`> 0`).
   * *Тип винятку:* `ArgumentOutOfRangeException`.
4. **Захист від перевитрати (списання понад залишок):**
   * Кількість видачі `amount` не може перевищувати поточний залишок `_quantity`.
   * *Тип винятку:* `InvalidOperationException`.
5. **Операції лише для активного товару:**
   * Прихід і видача неможливі, якщо товар у стані `Suspended` або `Discontinued`.
   * *Тип винятку:* `InvalidOperationException`.
6. **Допустимі переходи стану (`ProductState`):**
   * `Active` → `Suspended` / `Discontinued`; `Suspended` → `Active` / `Discontinued`; `Discontinued` — кінцевий стан. Зняти з обліку можна лише товар із нульовим залишком.
   * Перевірка — switch expression по парі `(State, target)` у `Product.ChangeState`.
   * *Тип винятку:* `InvalidOperationException`.
7. **Інваріант двох сутностей — місткість складу (`Warehouse` + `Product`):**
   * Сумарний залишок товарів на складі не перевищує `Capacity`; один SKU розміщується на складі лише один раз.
   * Перевіряється в `StockReceivingService` (`Place`, `Receive`), бо ні товар, ні склад окремо не мають усього потрібного стану. На 5-му тижні сервіс отримає сховища.
   * *Тип винятку:* `InvalidOperationException`.
8. **Стан замовлення `OrderStatus` (додаткове завдання 3):**
   * Переходи: `Draft` → `Confirmed` / `Cancelled`; `Confirmed` → `Cancelled`; `Cancelled` — кінцевий стан.
   * Перевірка — switch expression по парі `(Status, target)` у `Order.EnsureTransition`.
   * Не можна підтвердити порожнє замовлення; рядки додаються лише в стані `Draft`.
   * Кількість у рядку > 0, ціна ≥ 0 (`ArgumentOutOfRangeException`); решта — `InvalidOperationException`.

---

## 5. Специфікація форматів вхідних даних та обробка помилок

- **Кодування:** UTF-8 (забезпечує крос-платформну сумісність та коректне відображення кирилиці на Windows, Linux і macOS).
- **Роздільник колонок CSV:** крапка з комою (`;`) — виключає розрив структури при наявності ком у текстових назвах та примітках товарів.
- **Заголовок:** перший рядок таблиці містить назви полів (`id;sku;name;unit;quantity;note`) та автоматично пропускається парсером за правилом `line.StartsWith("id", StringComparison.OrdinalIgnoreCase)`.
- **Культура числових даних:** конвертація чисел виконується із застосуванням `CultureInfo.InvariantCulture`, що гарантує стабільний парсинг незалежно від мовних параметрів ОС.

### Відмовостійкість імпорту:
- Застосунок не падає при виявленні пошкоджених рядків.
- Результат повертається у контейнері `ImportResult<T>`, що містить успішно оброблені записи `Items` та перелік локалізованих повідомлень про помилки `Errors` із точним номером рядка.
- Розбір реалізовано через `switch expression` із патернами властивостей `{ Length: < 5 }`, патернами списків `[_, "", ..]`, охоронними умовами `when` та безпечним `int.TryParse`.

---

## 6. Дослідження режимів публікації (.NET Publish)

Під час виконання лабораторної роботи досліджено механізми доставки застосунку на цільову платформу Windows x64 (`win-x64`).

### Порівняльна характеристика підходів

- **Self-contained:** публікація пакує ваш код, залежності NuGet та повну копію .NET Runtime під конкретний ідентифікатор платформи (RID). Застосунок повністю автономний і запускається на ПК без встановленого .NET, але має значний розмір.
- **Framework-dependent:** публікація містить лише збірки проєкту. Має мінімальний розмір, але вимагає наявності відповідного встановленого .NET Runtime на машині користувача.
- **Single-File (`PublishSingleFile=true`):** об'єднує всі залежності та бінарники середовища в єдиний монолітний файл `.exe`.
- **Trimming (`PublishTrimmed=true`):** аналізатор видаляє невикористані класи та методи самого фреймворку .NET. Дозволяє критично зменшити розмір автономного файлу, проте потребує обережності при роботі з типами, що використовують рефлексію (наприклад, стандартна серіалізація JSON генерує попередження `IL2026`).

### Результати вимірювань розмірів публікацій (RID: win-x64)

| Режим публікації | Команда розгортання | Розмір каталогу | Кількість файлів | Потрібен .NET Runtime |
| :--- | :--- | :--- | :--- | :--- |
| **Framework-dependent** | `dotnet publish src/Cli -c Release -r win-x64 --self-contained false` | 199 КБ | 7 | Так (.NET 10) |
| **Self-contained** | `dotnet publish src/Cli -c Release -r win-x64 --self-contained true` | 76.6 МБ | 194 | Ні |
| **Single-File** | `... --self-contained true -p:PublishSingleFile=true` | 70.1 МБ | 2 (`.exe`, `.pdb`) | Ні |
| **Trimmed (Single-File)** | `... -p:PublishSingleFile=true -p:PublishTrimmed=true` | 12.5 МБ | 3 | Ні |

### Прямий запуск скомпільованого бінарника

Запуск безпосередньо з каталогу публікації (без утиліти `dotnet run`):

```cmd
# Прямий виклик автономного файлу
.\publish\self-contained\Cli.exe

# Прямий виклик з файлом даних
.\publish\self-contained\Cli.exe ..\..\data\sample.csv
```

---

## 7. Multi-targeting та умовна компіляція

Бібліотеку `src/Core` налаштовано на збірку під дві версії платформи одночасно за допомогою тегу `<TargetFrameworks>net8.0;net10.0</TargetFrameworks>` у файлі `Core.csproj`.

У коді реалізовано умовну директиву препроцесора:

```csharp
#if NET10_0_OR_GREATER
    private const string CurrentBuildNote = "Збірка під net10.0";
#else
    private const string CurrentBuildNote = "Збірка під net8.0";
#endif
```

При компіляції формуються незалежні бінарні каталоги `bin/Debug/net8.0/` та `bin/Debug/net10.0/`.

---

## 8. Сервісний шар, два сховища та ручний DI (ЛР5)

- **Інтерфейс сховища:** `ICatalogStore` (`src/Core/Abstractions/ICatalogStore.cs`) — `List()`, `GetById(id)`, `Add(item)`, `Update(item)`, `Remove(id)`.
- **Реалізації:**
  * `InMemoryCatalogStore` — словник у пам'яті з початковими даними `SampleData.Products()`; після виходу з програми дані зникають.
  * `FileCatalogStore` — JSON-файл у каталозі збірки (`AppContext.BaseDirectory`; з ЛР9 шлях задає конфігурація — `data/items.json`); кеш у пам'яті, дозавантаження при першому зверненні, запис на диск після кожної зміни. На диск пишуться `ProductDto`, мапінг — `Product.ToDto()` / `Product.FromDto()`.
- **Сервіс:** `CatalogService` (`src/Core/Services/CatalogService.cs`) — `Add`, `Receive` (прихід), `Issue` (видача), `Remove`, `All`, `Find`, `FindAll(Func<Product, bool>)`. Залежить лише від `ICatalogStore`, який отримує через первинний конструктор.
- **Composition root:** `src/Cli/Program.cs` — єдине місце, де створюються конкретні класи; реалізація обирається аргументом `--file`.
- **Схема залежностей:** `Cli (Program.cs) → CatalogService → ICatalogStore ← InMemoryCatalogStore | FileCatalogStore`.
- `Microsoft.Extensions.DependencyInjection` не підключено — впровадження залежностей ручне, через `new` у точці входу.

### Додаткові завдання ЛР5
1. **Декоратор `CachingCatalogStore`** — приймає інший `ICatalogStore`, кешує читання і скидає кеш при зміні; прапорець `--cache`.
2. **Пошук `CatalogService.FindAll(Func<Product, bool>)`** (у ЛР5 називався `Search`, перейменовано в ЛР6 за методичкою) — умову передає викликач, інтерфейс сховища не розширюється.
3. **Фабрика `StoreFactory.Create(args)`** (`src/Cli/StoreFactory.cs`) — той самий вибір реалізації, винесений з `Program.cs`; прапорець `--factory`.

---

## 9. Доменні події, делегати Action/Func, лямбди (ЛР6)

- **Тип даних події:** `CatalogChangedEventArgs : EventArgs` (`src/Core/Events/`) — `Id`, `Kind` (`CatalogChangeKind`: `Added`, `Received`, `Issued`, `Removed`), `Delta`, `QuantityAfter`, `At`.
- **Подія:** `public event EventHandler<CatalogChangedEventArgs>? Changed;` у `CatalogService`. Піднімається одним приватним методом `OnChanged` через `Changed?.Invoke(this, args)` — лише **після** успішної зміни стану. Якщо інваріант кинув виняток, події немає.
- **Core не пише в консоль і не пише в журнал** — пошук `Console` і `logs` у `src/Core` нічого не знаходить.
- **Підписники в Cli** (`RunEventsDemo` у `Program.cs`):
  1. локальний метод `OnCatalogChanged` — рядок у консоль і в `logs/app.log`;
  2. лямбда-лічильник `(_, _) => changes++` із замиканням над локальною змінною.
- **Відписка:** `service.Changed -= OnCatalogChanged;` — наступна операція виконується, але рядка журналу немає; лічильник збільшується лише від лямбди.
- **Журнал:** `Path.Combine(AppContext.BaseDirectory, "logs", "app.log")`, каталог створюється `Directory.CreateDirectory`. Кожен запуск дописує рядок-заголовок `--- запуск … ---`.
- **Func замість події:** `service.FindAll(p => p.Quantity < 10)` — потрібне значення у відповідь, тому делегат, а не подія.
- **Сценарій відмови:** від'ємна кількість, неіснуючий id, видача понад залишок — виняток виводиться, рядка події немає, лічильник не змінюється.

Формат рядка журналу:
```text
23:20:10 Added    bab85421  +50 → залишок 50
23:20:10 Received bab85421  +25 → залишок 75
23:20:10 Issued   bab85421  -10 → залишок 65
```

### Додаткові завдання ЛР6
1. **`INotificationSink`** (`src/Core/Abstractions/`) з реалізаціями `ConsoleSink` і `FileSink` (`src/Cli/Notifications/`, файл `logs/sinks.log`). Cli передає їх другому екземпляру `CatalogService` через конструктор (ручний DI тижня 5).
2. **`Action<string>` у методі імпорту:** `ProductCsvImporter.Load(path, onSkipped)` викликає делегат для кожного пропущеного рядка; Cli передає лямбду, яка виводить і рахує пропуски.

---

## 10. Звіти через LINQ (ЛР7)

Логіка звітів — у `src/Core/Reports/ReportService.cs`. Методи приймають `IEnumerable<Product>`, повертають `IReadOnlyList` з DTO (`StockLine`, `GroupSummary`) і нічого не виводять. У `Program.cs` немає жодного `Where` / `GroupBy`: лише вибір підкоманди через `switch` і вивід.

| Метод | Питання, на яке відповідає | Оператори |
|---|---|---|
| `LowStock(source, threshold)` | Яких товарів не вистачає? | `Where`, `OrderBy`, `ThenBy`, `Select`, `ToList` |
| `TopByQuantity(source, n)` | Яких товарів найбільше? | `TopBy` (`OrderByDescending`, `ThenBy`, `Take`), `Select` |
| `ByUnit(source)` | Як залишки розподілені за одиницями? | `GroupBy`, `Count`, `Sum`, `Select`, `OrderByDescending` |
| `Totals(source)` | Скільки позицій, усього, в середньому, максимум? | `ToList`, `Count`, `Sum`, `Average`, `Max` |

- **Стабільний топ-N:** другий ключ сортування — SKU (`StringComparer.Ordinal`). У даних два товари із залишком 150 (`SKU-101`, `SKU-119`); у топ-5 завжди потрапляє `SKU-101`.
- **Порожнє джерело:** `Totals` перевіряє `list.Count == 0` до виклику `Average` / `Max` і повертає нулі; інші звіти повертають порожній список. Перевірка: `report-sum --empty`.
- **SampleData:** 20 записів, 6 одиниць виміру, 3 позиції із залишком менше 10.

### Коли виконується запит (відкладене виконання)
`Where`, `OrderBy`, `GroupBy` і `Select` лише описують запит; джерело перебирається, коли викликається завершальний оператор — у звітах це `ToList()` наприкінці ланцюжка, тому кожен звіт виконується рівно один раз і повертає готовий список. Демо `report-lazy` бере невиконаний запит `ReportService.LowStockQuery` над локальним списком: перший `query.Count()` дав **3**, а після додавання в список товару із залишком 3 той самий `query.Count()` дав **4**, бо `Count()` виконав запит заново на зміненому джерелі. Знімок `query.ToList()` після `source.Clear()` так і лишився з **4** рядками, тоді як сам запит повернув **0**.

### Додаткові завдання ЛР7
1. **Join / GroupJoin** (`report-moves`): товари × переміщення (`SampleData.Movements()`). `Join` дає рядок на кожне переміщення з назвою товару й відкидає переміщення неіснуючого товару `P-099`; `GroupJoin` дає рядок на кожен товар (навіть без переміщень) з кількістю переміщень і сумою.
2. **Метод-розширення `TopBy<T>(this IEnumerable<T>, Func<T,int>, int, Func<T,string>)`** (`EnumerableExtensions.cs`) — використовується у двох звітах: `TopByQuantity` і `TopMovers`.
3. **Синтаксис запитів** (`ByUnitQuery`, `report-groups-query`) дає той самий результат, що й `ByUnit` (`SequenceEqual` = `True`). Для групування він читається природніше — `group … by … into g` і `let total` називають проміжні значення словами. Але `group by` не приймає `StringComparer`, а для ланцюжків `Where → OrderBy → ThenBy → Take` методний синтаксис коротший і читається зліва направо, тому основні звіти лишились у методному синтаксисі.
4. **Stopwatch на 100 000 записів** (`report-bench`, середнє з 5 запусків після прогріву):

| Варіант | Час |
|---|---|
| Без `ToList` у середині ланцюжка | ≈ 4,6 мс |
| `ToList` після кожного кроку | ≈ 4,6 мс |
| Сортування **до** фільтра | ≈ 46 мс |

`ToList` у середині ланцюжка тут майже нічого не коштує, бо після `Where` лишається лише ~10 % елементів, але й нічого не дає — це зайві копії. У 10 разів повільніше, коли сортування стоїть перед `Where`: `OrderBy` буферизує й сортує всі 100 000 елементів замість ~10 000.

---

## 11. async/await, скасування, доменні винятки, unit-тести (ЛР8)

### Що стало асинхронним
- **Імпорт каталогу з файлу** — `ICatalogImporter.LoadAsync` / `StreamAsync` (`JsonCatalogImporter`) і `CatalogService.ImportAsync`. Це тривала операція введення-виведення: справжнє асинхронне читання через `FileStream(..., useAsync: true)` і `JsonSerializer.DeserializeAsync`, без `Task.Run`.
- **Точка входу Cli** — top-level `await`, тож `Main` стала `async Task<int>`; `.Result` і `.Wait()` у розв'язку немає.
- **Синхронними лишились** операції над даними в пам'яті (`Add`, `Receive`, `Issue`, звіти ЛР7) і `ICatalogStore` тижня 5 — вони не чекають на диск чи мережу; асинхронне сховище з'явиться разом з EF Core (`ToListAsync`, `SaveChangesAsync`) на тижні 11.

### Скасування
Ланцюжок токена: `CancellationTokenSource` у Cli → `service.ImportAsync(..., cts.Token)` → `importer.LoadAsync(path, ct)` → `DeserializeAsync(..., ct)`; у циклах — `ct.ThrowIfCancellationRequested()`. Cli ловить `OperationCanceledException` **першим** catch і друкує «Імпорт скасовано.», без stack trace.

**Як перевірити скасування:**
1. `dotnet run --project src/Cli -- import-big` (перший запуск генерує `bin/Debug/net10.0/data/big.json` на 1 000 000 записів), під час прогресу натиснути **Ctrl+C** → `Імпорт скасовано.`
2. `dotnet run --project src/Cli -- import-big --timeout 2000` → `Імпорт скасовано: Імпорт не завершився за 2000 мс.`
3. Тести `ImportAsync_WhenAlreadyCancelled_Throws`, `ImportWithTimeout_*`.

### DomainException і ArgumentException
- **`DomainException`** (`src/Core/DomainException.cs`) — порушення бізнес-правила, коли самі аргументи коректні: видача понад залишок (`Product.Issue`), недопустимий перехід стану, дубль id у сховищі, прихід для неіснуючого товару, некоректний запис в імпортованому файлі («Запис 3: …», початковий виняток збережено в `InnerException`).
- **`ArgumentException` / `ArgumentOutOfRangeException`** — некоректний аргумент методу: порожній SKU, від'ємна кількість у `RegisterArrival`.
- **Технічні** `FileNotFoundException`, `JsonException` не маскуються під доменні — Cli обробляє їх окремими catch.

### Тести
`dotnet test` → **18 тестів** (xUnit), `Passed!  - Failed: 0`. Проєкт `tests/Core.Tests` посилається лише на `Core`. Сховище — `InMemoryCatalogStore`, дані — власний `TestData.Items()`; лише два тести пишуть тимчасовий файл у `Path.GetTempPath()` і видаляють його у `finally`.

| Тест | Що перевіряє |
|---|---|
| `Receive_WithNegativeQuantity_Throws_AndKeepsState` | інваріант: виняток і незмінний залишок |
| `Add_RaisesChangedExactlyOnce` | рівно одна подія `Added` |
| `Issue_MoreThanStock_ThrowsDomainException_AndRaisesNoEvent` | бізнес-правило → `DomainException`, подій немає |
| `Receive_UnknownId_ThrowsDomainException`, `Issue_RaisesIssuedWithNegativeDelta` | помилка відсутнього запису; дані події |
| `LowStock_CountsOnlyBelowThreshold` (`[Theory]` × 3) | звіт на кількох порогах |
| `TopByQuantity_IsDeterministic`, `Totals_OnEmptySource_ReturnsZeros`, `ByUnit_GroupsAndSums` | топ-N з другим ключем; порожнє джерело; групування |
| `ImportAsync_WhenAlreadyCancelled_Throws` | скасований токен → `OperationCanceledException` |
| `ImportAsync_InvalidRecord_ThrowsDomainException` | тимчасовий файл із зіпсованим записом |
| `ImportAsync_AddsItems_RaisesEvents_AndIsIdempotent` | події для кожного запису; повторний імпорт додає 0 |
| `ImportAsync_ReportsProgressUpTo100` | `IProgress<int>`: 20, 40, 60, 80, 100 |
| `ImportWithTimeout_WhenTimeoutFires_ThrowsTimeoutException`, `..._WhenUserCancels_ThrowsOperationCanceled` | зв'язані токени: відрізняють таймаут від користувача |
| `ImportStreamAsync_ReadsAllRecords` | `IAsyncEnumerable` + `await foreach` |

### Додаткові завдання ЛР8
1. **`IAsyncEnumerable<Product>`** — `JsonCatalogImporter.StreamAsync` з `[EnumeratorCancellation]` і `JsonSerializer.DeserializeAsyncEnumerable`; `CatalogService.ImportStreamAsync` використовує `await foreach … WithCancellation(ct)`. Прапорець `--stream`.
2. **Зв'язані токени** — `CatalogService.ImportWithTimeoutAsync`: `CreateLinkedTokenSource(userToken, timeoutToken)`; якщо спрацював таймаут, кидається `TimeoutException` (з `OperationCanceledException` у `InnerException`). Тест доводить, що це саме таймаут: токен користувача не скасований.
3. **`IProgress<int>`** — `ImportAsync(..., progress)` звітує про зміну відсотка; `ConsoleProgress` у Cli малює `Прогрес: 47% [#########           ]`.
4. **Покриття:** `dotnet test --collect:"XPlat Code Coverage"` → Core **28 %** рядків загалом. Ключова логіка тижнів 5–8 покрита добре: `CatalogService` 78 %, `JsonCatalogImporter` 94 %, `InMemoryCatalogStore` 88 %, `EnumerableExtensions` 100 %. Не покриті імпортери CSV тижня 3, агрегати `Order` / `Warehouse` тижня 4, `FileCatalogStore`, `CachingCatalogStore`, `EnvironmentInfo`, генератор `SampleData` і `ReportBenchmark` — це демонстраційний код попередніх тижнів або код, що працює з реальним диском і перевірявся запуском Cli; для мети цього тижня (сервіс, події, звіти, async-імпорт) це прийнятно.

---

## 12. Шляхи, JSON, конфігурація, Secrets (ЛР9)

- **Жодних абсолютних шляхів у коді:** усі шляхи будуються через `Path.Combine`; файл даних — `StorageOptions.ResolveFullPath(AppContext.BaseDirectory)` (`src/Core/Configuration/AppOptions.cs`). Відносний `DataPath` рахується від каталогу програми, а не від поточного робочого каталогу, тому запуск з кореня solution і з `src/Cli` дає той самий файл (перевірка: `config` друкує обидва каталоги в профілі Development).
- **Конфігурація** збирається в `src/Cli/Program.cs`; пакети `Microsoft.Extensions.Configuration.*` підключені лише до Cli, Core отримує звичайний об'єкт `AppOptions` через `config.Get<AppOptions>()`.
- **Порядок джерел (пізніше перекриває раніше):** `appsettings.json` → `appsettings.{CROSSAPP_ENVIRONMENT}.json` → user-secrets → змінні `CROSSAPP_*` → аргументи `--Ключ=значення`; окремо проста змінна `CROSSAPP_DATA_PATH` перекриває `Storage:DataPath`.
- **FileCatalogStore:** JSON-масив `ProductDto` з ключами `id, sku, name, unit, quantity, note` (camelCase), кирилиця без `\uXXXX`, **атомарний запис** — `items.json.tmp` + `File.Move(..., overwrite: true)`. Зіпсований файл → `Помилка: Файл даних … пошкоджено: …` замість stack trace.

### Профілі
| Профіль | Як увімкнути | Лог | Дані |
|---|---|---|---|
| Development (типово) | `CROSSAPP_ENVIRONMENT` не задано або `Development` | `Debug`: додатково друкуються cwd, каталог програми, джерела конфігурації | `bin/Debug/net10.0/data/items.json` |
| Production | `CROSSAPP_ENVIRONMENT=Production` | `Warning`: лише основні рядки | той самий файл або шлях із `CROSSAPP_DATA_PATH` |

### Ключі конфігурації
| Ключ (appsettings.json) | Змінна середовища | Типово | Призначення |
|---|---|---|---|
| `EnvironmentName` | `CROSSAPP_EnvironmentName` | `Production` / `Development` (з профілю) | назва середовища |
| `Logging:MinimumLevel` | `CROSSAPP_Logging__MinimumLevel` | `Warning` / `Debug` | детальність виводу |
| `Storage:DataPath` | `CROSSAPP_Storage__DataPath` або `CROSSAPP_DATA_PATH` | `data` | каталог даних (відносний — від каталогу програми) |
| `Storage:FileName` | `CROSSAPP_Storage__FileName` | `items.json` | ім'я файлу даних |
| `Warehouse:DefaultUnit` | `CROSSAPP_Warehouse__DefaultUnit` | `шт` | одиниця для `add`, якщо її не вказано |
| `Integration:ApiKey` | `CROSSAPP_Integration__ApiKey` | — (**не в appsettings.json**) | secret; друкується лише «присутній, довжина N» |

### Приклади перевизначення
PowerShell:
```powershell
$env:CROSSAPP_DATA_PATH = "$env:TEMP\crossapp-data"
$env:CROSSAPP_ENVIRONMENT = "Production"
$env:CROSSAPP_Integration__ApiKey = "from-env"
dotnet run --project src/Cli -- export
Remove-Item Env:CROSSAPP_DATA_PATH, Env:CROSSAPP_ENVIRONMENT, Env:CROSSAPP_Integration__ApiKey
```
bash:
```bash
CROSSAPP_DATA_PATH=/tmp/crossapp-data dotnet run --project src/Cli -- export
CROSSAPP_ENVIRONMENT=Production CROSSAPP_Storage__FileName=stock.json dotnet run --project src/Cli -- config
```

### Secret (user-secrets)
```bash
dotnet user-secrets init --project src/Cli                                 # UserSecretsId у Cli.csproj (комітиться)
dotnet user-secrets set "Integration:ApiKey" "local-dev-key" --project src/Cli
dotnet user-secrets list --project src/Cli
```
Значення зберігається **поза репозиторієм**: Windows — `%APPDATA%\Microsoft\UserSecrets\<UserSecretsId>\secrets.json`, Linux / macOS — `~/.microsoft/usersecrets/<UserSecretsId>/secrets.json`. `git status` після `set` чистий; на CI або сервері замість user-secrets використовується змінна `CROSSAPP_Integration__ApiKey`.

---

## 13. Minimal API: CRUD над Core, валідація, OpenAPI (ЛР10)

Друга точка входу `src/Api` використовує той самий Core, що й Cli; Core не залежить від ASP.NET Core.

**Запуск:** `dotnet run --project src/Api --urls http://localhost:5080` (той самий порт зафіксовано в `src/Api/Properties/launchSettings.json`).
У Development: документ OpenAPI — http://localhost:5080/openapi/v1.json, Scalar UI — http://localhost:5080/scalar/v1. У Production обидва маршрути вимкнені.

### Маршрути
| Метод | Шлях | Тіло | Відповіді |
|---|---|---|---|
| GET | `/api/products?page=1&pageSize=20&search=…` | — | 200 `{ items, total, page, pageSize }`, 400 |
| GET | `/api/products/{id}` | — | 200 `ProductDto`, 404 |
| POST | `/api/products` | `SaveProductRequest` | 201 + `Location`, 400 |
| PUT | `/api/products/{id}` | `SaveProductRequest` | 200, 400, 404 |
| DELETE | `/api/products/{id}` | — | 204, 404 |
| GET | `/api/products/low-stock?threshold=5` | — | 200 (список `StockLine`), 400 |
| POST | `/api/products/{id}/receive` | `{ "quantity": n }` | 200, 400, 404 |
| POST | `/api/products/{id}/issue` | `{ "quantity": n }` | 200, 400, 404, 409 |
| GET | `/health` | — | 200 |

- **DTO:** назовні віддається `Api.Contracts.ProductDto` (`id, sku, name, unit, quantity`), а не `Product`; вхідний — `SaveProductRequest`.
- **Валідація:** FluentValidation + фільтр `ValidationFilter<T>` → 400 `ValidationProblem` зі словником «поле → повідомлення». Кривий JSON / порожнє тіло → 400, не 500.
- **Помилки:** `AddProblemDetails` + `UseExceptionHandler` + `ApiExceptionHandler`: `DomainException` → 409, невідомий виняток → 500 ProblemDetails без stack trace.
- **DI:** на тижні 10 `ICatalogStore` (InMemoryCatalogStore) і `CatalogService` були **Singleton**; з тижня 11 — **Scoped** `EfCatalogStore` над SQLite (див. розділ 14). Валідатори — Singleton (без стану). Залежності приходять параметрами делегата маршруту.
- **Подія тижня 6:** `CatalogService.Changed` слухає логер Api (`Каталог: Added 3988442e +40 → залишок 40`).

### Приклади curl
```bash
curl -i -X POST http://localhost:5080/api/products -H "Content-Type: application/json" \
  -d '{"sku":"SKU-501","name":"Гречка ядриця 1кг","unit":"пак","quantity":40}'
# HTTP/1.1 201 Created   Location: /api/products/3988442e
# {"id":"3988442e","sku":"SKU-501","name":"Гречка ядриця 1кг","unit":"пак","quantity":40}

curl -i http://localhost:5080/api/products/3988442e                       # 200
curl -i -X PUT http://localhost:5080/api/products/3988442e -H "Content-Type: application/json" \
  -d '{"sku":"SKU-501","name":"","unit":"пак","quantity":35}'               # 400 errors.Name
curl -i -X POST http://localhost:5080/api/products/3988442e/issue -H "Content-Type: application/json" \
  -d '{"quantity":1000}'                                                    # 409 Conflict
curl -i -X DELETE http://localhost:5080/api/products/3988442e              # 204
curl -i http://localhost:5080/api/products/3988442e                       # 404

curl -i -X POST http://localhost:5080/api/products -H "Content-Type: application/json" \
  -d '{"sku":"","name":"X","unit":"","quantity":-1}'
# 400 {"title":"One or more validation errors occurred.","status":400,
#      "errors":{"Sku":["Артикул обов'язковий."],"Unit":["Одиниця виміру обов'язкова, до 20 символів."],"Quantity":["Кількість не може бути від'ємною."]}}
```
> У Git Bash на Windows кирилицю в `-d '…'` curl може передати не в UTF-8 (сервер відповість 400 «Некоректний запит»). Тоді покладіть тіло у файл UTF-8 і передайте `--data-binary @body.json`, або користуйтеся `src/Api/Api.http` чи Scalar.

### Додаткові завдання ЛР10
1. **Пагінація і пошук:** `GET /api/products?page=&pageSize=&search=` → `{ items, total, page, pageSize }`; некоректні `page` / `pageSize` → 400.
2. **FluentValidation через `AddEndpointFilter`:** `SaveProductRequestValidator`, `StockChangeRequestValidator`, `ValidationFilter<T>` (`.WithValidation<T>()`).
3. **`DomainException` → 409 Conflict** окремим `IExceptionHandler` (`ApiExceptionHandler`); там же некоректне тіло → 400.
4. **Інтеграційні тести** (`tests/Api.Tests`, `WebApplicationFactory<Program>`, 9 тестів): POST → 201, GET за `Location` → 200; 400 за полями і за кривим JSON; PUT; DELETE → 404; 409; пагінація; 500 без деталей; OpenAPI/Scalar вимкнені в Production.

---

## 14. EF Core + SQLite: міграції, зв'язок 1:N (ЛР11)

Сховище Api тепер — база SQLite. Маршрути, DTO і формат відповідей тижня 10 **не змінилися**: змінилася лише реєстрація в DI.

**Напрямок залежностей:** `Core` (домен та інтерфейси, **без EF Core**) ← `Infrastructure` (EF Core, реалізує `ICatalogStore`) ← `Api` (реєструє реалізації). Cli лишається на сховищах тижнів 5 і 9.

- **Моделі зберігання** (`src/Infrastructure/Persistence`): `ProductRow` 1:N `BatchRow`. `Product` не змінювався і навігацій не має; `ProductRow` → `Product` лише через `Product.Create` (інваріанти перевіряються і для даних з БД).
- **`AppDbContext` (Fluent API):** string-ключ `Id` (до 32), обов'язкові `Sku` (до 32, **унікальний індекс**), `Name` (до 200), `Unit` (до 20); зовнішній ключ `Batches.ProductId` → `Products.Id`, `DeleteBehavior.Cascade`. Стартові 20 товарів потрапляють у міграцію (`HasData`).
- **`EfCatalogStore`:** читання — `AsNoTracking`, запис — `SaveChanges`; повторний артикул → `DomainException` → **409**, а не 500 з `UNIQUE constraint failed`.
- **Партії (`BatchRow`)** — незмінний журнал надходжень: рядок пише прихід (`POST /api/products/{id}/receive`, подія `Received` тижня 6), звичайний `PUT` партію не створює. Перегляд: `GET /api/products/{id}/batches`.
- **DI:** `AddDbContext<AppDbContext>` (Scoped), `AddScoped<ICatalogStore, EfCatalogStore>()`, `CatalogService` — теж Scoped.

### Рядок підключення
| Ключ | Значення за замовчуванням | Змінна середовища |
|---|---|---|
| `ConnectionStrings:AppDb` | `Data Source=data/app.db` (у `src/Api/appsettings.json`) | `ConnectionStrings__AppDb` |

Відносний шлях рахується від `ContentRootPath` Api (каталог `src/Api`), тож файл — `src/Api/data/app.db` незалежно від того, з якого каталогу запущено `dotnet run` чи `dotnet ef`; каталог `data` створюється кодом.

### Команди міграцій
```bash
dotnet tool install --global dotnet-ef --version "10.*"        # або: dotnet tool update --global dotnet-ef --version "10.*"
dotnet ef migrations add <Назва> --project src/Infrastructure --startup-project src/Api
dotnet ef database update        --project src/Infrastructure --startup-project src/Api
dotnet ef migrations list        --project src/Infrastructure --startup-project src/Api
dotnet ef migrations script      --project src/Infrastructure --startup-project src/Api   # SQL-скрипт
```
У Development Api сам застосовує міграції при старті (`Database.Migrate()`); у Production — лише командою `database update`.

### Як скинути базу
```bash
dotnet ef database drop --force --project src/Infrastructure --startup-project src/Api   # або видалити src/Api/data/app.db*
dotnet ef database update       --project src/Infrastructure --startup-project src/Api   # схема і 20 товарів відтворюються з міграцій
```

### Перевірка збереження між запусками
```bash
dotnet run --project src/Api --urls http://localhost:5080
# POST /api/products (Scalar або Api.http) → 201, id = 91c9c21a
# Ctrl+C, знову dotnet run …
curl -s http://localhost:5080/api/products/91c9c21a     # запис на місці
```
Переглянути таблиці: DB Browser for SQLite / розширення «SQLite Viewer» у VS Code, або `sqlite3 src/Api/data/app.db ".tables"` → `Batches  Products  __EFMigrationsHistory  …`.

**Тести:** `tests/Api.Tests` (12 тестів) запускають Api на окремому тимчасовому файлі SQLite на кожен тест (`ConnectionStrings:AppDb` перекривається), тому робоча `app.db` не змінюється; додано тести збереження після «перезапуску», 409 на повторний артикул і запису партії при приході.

---

## 15. Blazor-клієнт до власного API (ЛР12)

`src/Web` — **Blazor Web App** у режимі **Interactive Server** (`dotnet new blazor --interactivity Server --all-interactive`; режим задано глобально в `Components/App.razor`: `<Routes @rendermode="InteractiveServer" />`).

**Де виконується код:** C#-код компонентів працює **на сервері Web** (процес на порту 5090). Браузер отримує лише HTML і оновлення інтерфейсу через з'єднання **SignalR**; кліки й введення йдуть тим самим з'єднанням на сервер. Запити до Api робить `ProductsApiClient` на сервері Web (server-to-server), тому браузер з Api напряму не спілкується. Web не має посилання на Infrastructure і не знає рядка підключення — лише базову адресу Api, маршрути і формат JSON.

![Сторінка товарів](docs/web-products.png)

### Запуск
```bash
dotnet run --project src/Api --urls http://localhost:5080     # термінал 1 — «Now listening on: http://localhost:5080»
dotnet run --project src/Web --urls http://localhost:5090     # термінал 2 — «Now listening on: http://localhost:5090»
# браузер: http://localhost:5090/products
```

### Ключі конфігурації
| Проєкт | Ключ | Значення | Призначення |
|---|---|---|---|
| Web | `Api:BaseUrl` | `http://localhost:5080` | базова адреса Api для `AddHttpClient<ProductsApiClient>` (у `.razor` адрес немає) |
| Web | `Ui:LowStockThreshold` | `10` | рядки з меншим залишком підсвічуються |
| Api | `Cors:WebOrigin` | `http://localhost:5090` | origin, якому дозволено браузерні запити (CORS) |

Змінні середовища: `Api__BaseUrl`, `Cors__WebOrigin` (наприклад, для розгортання на тижні 14).

### Сторінки
| Сторінка | Маршрут UI | Виклик Api | Відповіді |
|---|---|---|---|
| Список товарів | `/products` | `GET /api/products?page=1&pageSize=100&sort=…&search=…` | 200; Api недоступний → повідомлення |
| Новий товар | `/products/new` | `POST /api/products` | 201 → список; 400 → помилки біля полів; 409 → загальне повідомлення |
| Редагування | `/products/{id}` | `GET /api/products/{id}`, `PUT /api/products/{id}` | 200; 404 → «не знайдено»; 400; 409 |
| Видалення (у списку) | `/products` | `DELETE /api/products/{id}` | 204 → список оновлюється; 404 |

### CORS
`AddCors` + `UseCors("web")` у `src/Api/Program.cs` дозволяють origin `http://localhost:5090`. Для нашого Interactive Server CORS **не потрібен** — запити до Api робить сервер Web, а не браузер. Політика потрібна, якщо Web стане **Blazor WebAssembly** (HttpClient у браузері) або з'явиться інший браузерний клієнт: без `Access-Control-Allow-Origin` браузер **заблокує читання відповіді** скрипту зі сторінки іншого origin. Scalar працює без CORS, бо відкривається з того самого origin, що й Api.

### Валідація
`ProductModel` з DataAnnotations перевіряє форму в браузері (зручність користувача). Сервер усе одно перевіряє дані (FluentValidation + домен): помилки 400 з `ValidationProblem` показуються біля полів форми, 409 (наприклад, артикул уже існує) — загальним повідомленням. Перемикач «Перевіряти форму в браузері» на формі дозволяє вимкнути клієнтську перевірку і побачити помилки саме від сервера.

### Додаткові завдання ЛР12
1. **Видалення з підтвердженням** прямо в рядку таблиці; після видалення список запитується в Api заново — без перезавантаження сторінки.
2. **Пошук і сортування на боці Api:** `GET /api/products?search=…&sort=sku|name|quantity|-quantity` (некоректний `sort` → 400); UI лише передає параметри.
3. **Спільний проєкт `src/Contracts`** з DTO для Api і Web. Плюси: один опис JSON-контракту — зміна поля одразу видна обом сторонам ще під час компіляції, немає дублювання. Мінуси: Api і Web зв'язані збіркою — зміна контракту вимагає перезбирати й розгортати обидва; спокуса додати в контракти логіку або залежності. Тому `Contracts` не залежить ні від Core, ні від ASP.NET, мапінг `Product → ProductDto` лишився в Api, а модель форми з DataAnnotations (`ProductModel`) — у Web.
4. **Скасування запитів:** сторінки тримають `CancellationTokenSource` — новий пошук скасовує попередній запит, а вихід зі сторінки (`Dispose`) скасовує незавершене завантаження.

**Тести:** `tests/Web.Tests` (7) — клієнт Api з підставним `HttpMessageHandler`: розбір списку, 404 → null, 400 → поля, 409 → повідомлення, недоступний Api, PUT без id, скасування. `tests/Api.Tests` +2: CORS і сортування.
