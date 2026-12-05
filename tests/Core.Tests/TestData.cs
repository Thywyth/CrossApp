using Core.Domain;

namespace Core.Tests;

// Маленький фіксований набір для тестів — оголошений тут, а не взятий із SampleData,
// щоб зміна демо-даних у Core не ламала тести. Кожен виклик створює нові об'єкти (немає спільного стану).
internal static class TestData
{
    public static IReadOnlyList<Product> Items() =>
    [
        Product.Create("T-1", "SKU-BIG", "Великий запас", "шт", 100),
        Product.Create("T-2", "SKU-MIX", "Середній запас (другий)", "кг", 50),
        Product.Create("T-3", "SKU-MID", "Середній запас", "шт", 50),   // той самий залишок, що й SKU-MIX
        Product.Create("T-4", "SKU-LOW", "Малий запас", "кг", 5),
        Product.Create("T-5", "SKU-TINY", "Майже немає", "шт", 3)
    ];
}
