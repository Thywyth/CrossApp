using Core;
using Core.Abstractions;
using Core.Storage;

// Додаткове завдання 3: фабрика сховища. Та сама логіка вибору реалізації, що й у composition root
// Program.cs, але винесена в окремий клас. Фабрика лишається в Cli (а не в Core),
// бо вибір конкретних класів — відповідальність точки входу, а не доменної бібліотеки.
public static class StoreFactory
{
    public static string DataPath => Path.Combine(AppContext.BaseDirectory, "data", "catalog.json");

    public static ICatalogStore Create(string[] args)
    {
        ICatalogStore store = args.Contains("--file")
            ? new FileCatalogStore(DataPath)
            : new InMemoryCatalogStore(SampleData.Products());

        // Декоратор обгортає будь-яку з двох реалізацій
        return args.Contains("--cache") ? new CachingCatalogStore(store) : store;
    }
}
