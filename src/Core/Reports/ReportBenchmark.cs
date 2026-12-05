using System.Diagnostics;
using Core.Domain;

namespace Core.Reports;

public sealed record BenchmarkResult(string Variant, int Rows, double Milliseconds);

// Додаткове завдання 4: час звіту «дефіцит» на великій згенерованій колекції у трьох варіантах ланцюжка.
// Нічого не виводить — повертає результати, а таблицю друкує Cli.
public static class ReportBenchmark
{
    public static IReadOnlyList<BenchmarkResult> Run(IReadOnlyList<Product> source, int threshold, int repeats = 5)
    {
        (string Name, Func<IReadOnlyList<StockLine>> Query)[] variants =
        [
            ("Без ToList у середині ланцюжка", () =>
                source.Where(p => p.Quantity < threshold)
                      .OrderBy(p => p.Quantity).ThenBy(p => p.Sku, StringComparer.Ordinal)
                      .Select(ToLine).ToList()),

            ("ToList після кожного кроку", () =>
                source.Where(p => p.Quantity < threshold).ToList()
                      .OrderBy(p => p.Quantity).ThenBy(p => p.Sku, StringComparer.Ordinal).ToList()
                      .Select(ToLine).ToList()),

            ("Сортування ДО фільтра (типова помилка)", () =>
                source.OrderBy(p => p.Quantity).ThenBy(p => p.Sku, StringComparer.Ordinal)
                      .Where(p => p.Quantity < threshold)
                      .Select(ToLine).ToList()),
        ];

        var results = new List<BenchmarkResult>();
        foreach (var (name, query) in variants)
        {
            query();   // прогрів: перший запуск включає JIT-компіляцію, його не міряємо

            int rows = 0;
            var watch = Stopwatch.StartNew();
            for (int i = 0; i < repeats; i++)
            {
                rows = query().Count;
            }
            watch.Stop();

            results.Add(new BenchmarkResult(name, rows, watch.Elapsed.TotalMilliseconds / repeats));
        }

        return results;
    }

    private static StockLine ToLine(Product p) => new(p.Sku, p.Name, p.Quantity, p.Unit);
}
