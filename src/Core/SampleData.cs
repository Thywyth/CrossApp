using Core.Domain;
using Core.Reports;

namespace Core;

// Початкові дані для демонстрації (тиждень 5) і для звітів (тиждень 7).
// Кожен виклик повертає нові об'єкти, щоб різні сховища не ділили ті самі екземпляри.
// Тиждень 7: 20 записів, 6 різних одиниць виміру, 3 позиції із залишком < 10 (P-008, P-012, P-016)
// і дві позиції з однаковим залишком 150 (P-001, P-019) — на них видно роль другого ключа в топ-5.
public static class SampleData
{
    public static IReadOnlyList<Product> Products() =>
    [
        Product.Create("P-001", "SKU-101", "Молоко пастеризоване 2.5% 900г", "пак", 150),
        Product.Create("P-002", "SKU-102", "Хліб пшеничний нарізний", "шт", 80),
        Product.Create("P-003", "SKU-103", "Сир твердий Гауда 45%", "кг", 45),
        Product.Create("P-004", "SKU-104", "Масло вершкове 82.5% 200г", "пач", 120),
        Product.Create("P-005", "SKU-105", "Яблука Голден свіжі", "кг", 350),
        Product.Create("P-006", "SKU-106", "Борошно пшеничне вищого ґатунку 2кг", "пак", 200),
        Product.Create("P-007", "SKU-107", "Цукор білий кристалічний 1кг", "пак", 300),
        Product.Create("P-008", "SKU-108", "Кава зернова Арабіка 1кг", "пач", 6),
        Product.Create("P-009", "SKU-109", "Чай чорний байховий 100г", "уп", 95),
        Product.Create("P-010", "SKU-110", "Вода мінеральна газована 1.5л", "пляш", 240),
        Product.Create("P-011", "SKU-111", "Крупа гречана ядриця 1кг", "пак", 130),
        Product.Create("P-012", "SKU-112", "Шоколад чорний 85% 90г", "шт", 8),
        Product.Create("P-013", "SKU-113", "Банани свіжі фасовані", "кг", 75),
        Product.Create("P-014", "SKU-114", "Олія соняшникова рафінована 1л", "пляш", 25),
        Product.Create("P-015", "SKU-115", "Рис довгозернистий 1кг", "пак", 30),
        Product.Create("P-016", "SKU-116", "Йогурт полуничний 2.5%", "шт", 0),
        Product.Create("P-017", "SKU-117", "Кефір 2.5% 900г", "пак", 70),
        Product.Create("P-018", "SKU-118", "Макарони спагеті 500г", "пак", 110),
        Product.Create("P-019", "SKU-119", "Сік апельсиновий 1л", "пляш", 150),
        Product.Create("P-020", "SKU-120", "Цибуля ріпчаста", "кг", 60)
    ];

    // Додаткове завдання 1 тижня 7: переміщення товарів для Join / GroupJoin.
    // Останній запис посилається на неіснуючий товар P-099 — Join його відкидає.
    public static IReadOnlyList<StockMovement> Movements() =>
    [
        new("P-001", new DateOnly(2026, 11, 2), +60),
        new("P-001", new DateOnly(2026, 11, 3), -40),
        new("P-001", new DateOnly(2026, 11, 5), -20),
        new("P-005", new DateOnly(2026, 11, 2), +100),
        new("P-005", new DateOnly(2026, 11, 4), -50),
        new("P-008", new DateOnly(2026, 11, 3), -34),
        new("P-010", new DateOnly(2026, 11, 4), +120),
        new("P-010", new DateOnly(2026, 11, 5), -30),
        new("P-012", new DateOnly(2026, 11, 5), -52),
        new("P-019", new DateOnly(2026, 11, 5), +150),
        new("P-099", new DateOnly(2026, 11, 5), +10)
    ];

    // Додаткове завдання 4 тижня 7: велика колекція для заміру часу звіту.
    // Фіксоване зерно Random — однакові дані на кожному запуску, тож заміри можна порівнювати.
    public static IReadOnlyList<Product> Generate(int count, int seed = 42)
    {
        string[] units = ["шт", "кг", "пак", "пач", "уп", "пляш"];
        var random = new Random(seed);
        var items = new List<Product>(count);
        for (int i = 1; i <= count; i++)
        {
            items.Add(Product.Create($"G-{i:D6}", $"SKU-{i:D6}", $"Товар {i}", units[random.Next(units.Length)], random.Next(0, 500)));
        }

        return items;
    }
}
