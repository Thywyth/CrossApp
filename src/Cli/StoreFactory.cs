using Core;
using Core.Abstractions;
using Core.Storage;

// Додаткове завдання 3 (ЛР5): фабрика сховища. Та сама логіка вибору реалізації, що й у composition root
// Program.cs, але винесена в окремий клас. Фабрика лишається в Cli (а не в Core),
// бо вибір конкретних класів — відповідальність точки входу, а не доменної бібліотеки.
// ЛР9: шлях до файлу даних приходить з конфігурації, а не будується тут.
public static class StoreFactory
{
    public static ICatalogStore Create(string[] args, string dataPath)
    {
        ICatalogStore store = args.Contains("--file")
            ? new FileCatalogStore(dataPath)
            : new InMemoryCatalogStore(SampleData.Products());

        // Декоратор обгортає будь-яку з двох реалізацій
        return args.Contains("--cache") ? new CachingCatalogStore(store) : store;
    }
}
