using Core.Domain;

namespace Core.Reports;

// Усі звіти тижня 7. Методи — чисті функції: приймають IEnumerable<Product> (а не сховище),
// нічого не виводять і повертають DTO у вигляді IReadOnlyList — результат уже обчислено (ToList),
// тому повторний Count чи foreach у Cli не виконує запит заново.
//
// Коли виконується запит: Where, OrderBy, GroupBy і Select лише описують запит (відкладене виконання).
// Реальне перебирання джерела починається на завершальному операторі — у звітах це ToList наприкінці ланцюжка.
// LowStockQuery навмисно повертає невиконаний запит: у демо report-lazy перший Count() дав 3 дефіцитні позиції,
// а після додавання в джерело товару із залишком 3 другий Count() того самого запиту дав 4 — бо запит
// виконувався заново на зміненому списку. Знімок, зроблений ToList, після source.Clear() так і лишився з 4 рядками.
public static class ReportService
{
    // 1) Яких товарів не вистачає? Фільтр + сортування + проєкція в DTO
    public static IReadOnlyList<StockLine> LowStock(IEnumerable<Product> source, int threshold) =>
        source.Where(p => p.Quantity < threshold)
              .OrderBy(p => p.Quantity).ThenBy(p => p.Sku, StringComparer.Ordinal)
              .Select(ToLine)
              .ToList();

    // 2) Яких товарів найбільше? Топ-N зі стабільним порядком (другий ключ — SKU) через власне розширення TopBy
    public static IReadOnlyList<StockLine> TopByQuantity(IEnumerable<Product> source, int n) =>
        source.TopBy(p => p.Quantity, n, p => p.Sku)
              .Select(ToLine)
              .ToList();

    // 3) Як залишки розподіляються за одиницями виміру? Групування з підрахунком і сумою
    public static IReadOnlyList<GroupSummary> ByUnit(IEnumerable<Product> source) =>
        source.GroupBy(p => p.Unit, StringComparer.OrdinalIgnoreCase)
              .Select(g => new GroupSummary(g.Key, g.Count(), g.Sum(p => p.Quantity)))
              .OrderByDescending(s => s.TotalQuantity)
              .ToList();

    // Додаткове завдання 3: той самий звіт у синтаксисі запитів (компілятор перекладає його на ті самі методи).
    // Синтаксис group … by не приймає StringComparer, тому тут ключі порівнюються з урахуванням регістру.
    public static IReadOnlyList<GroupSummary> ByUnitQuery(IEnumerable<Product> source) =>
        (from product in source
         group product by product.Unit into g
         let total = g.Sum(p => p.Quantity)
         orderby total descending
         select new GroupSummary(g.Key, g.Count(), total))
        .ToList();

    // 4) Скільки всього? Агрегати з обробкою порожньої послідовності (Average і Max на порожній кидають виняток)
    public static (int Items, int Total, double Average, int Max) Totals(IEnumerable<Product> source)
    {
        var list = source.ToList();   // один прохід по джерелу, далі агрегати рахуються по готовому списку
        return list.Count == 0
            ? (0, 0, 0d, 0)
            : (list.Count, list.Sum(p => p.Quantity),
               list.Average(p => p.Quantity), list.Max(p => p.Quantity));
    }

    // Для демо відкладеного виконання: НЕ викликає ToList, тому повертає опис запиту, а не результат
    public static IEnumerable<StockLine> LowStockQuery(IEnumerable<Product> source, int threshold) =>
        source.Where(p => p.Quantity < threshold).Select(ToLine);

    // Додаткове завдання 1 (Join): кожне переміщення разом із назвою товару. Переміщення без товару відкидаються
    public static IReadOnlyList<MovementLine> MovementLines(
        IEnumerable<Product> products, IEnumerable<StockMovement> movements) =>
        products.Join(movements,
                      product => product.Id,
                      movement => movement.ProductId,
                      (product, movement) => new MovementLine(movement.Date, product.Sku, product.Name, movement.Delta))
                .OrderBy(l => l.Date).ThenBy(l => l.Sku, StringComparer.Ordinal)
                .ToList();

    // Додаткове завдання 1 (GroupJoin) + 2 (TopBy): топ-N товарів за кількістю переміщень.
    // GroupJoin лишає товар навіть без переміщень — тоді група порожня (0 переміщень, сума 0)
    public static IReadOnlyList<MovementSummary> TopMovers(
        IEnumerable<Product> products, IEnumerable<StockMovement> movements, int n) =>
        products.GroupJoin(movements,
                           product => product.Id,
                           movement => movement.ProductId,
                           (product, group) => new MovementSummary(
                               product.Sku, product.Name, group.Count(), group.Sum(m => m.Delta)))
                .TopBy(s => s.Movements, n, s => s.Sku)
                .ToList();

    private static StockLine ToLine(Product p) => new(p.Sku, p.Name, p.Quantity, p.Unit);
}
