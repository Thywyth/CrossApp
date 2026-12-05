namespace Core.Reports;

// Додаткове завдання 2: власний метод-розширення. Слово this перед першим параметром дозволяє
// викликати його як метод самої послідовності: products.TopBy(p => p.Quantity, 5, p => p.Sku).
// Використовується у двох звітах: TopByQuantity і TopMovers.
public static class EnumerableExtensions
{
    // Перші n елементів за спаданням числового ключа. tieBreaker — другий (унікальний) ключ,
    // щоб елементи з однаковим основним ключем завжди стояли в однаковому порядку.
    public static IEnumerable<T> TopBy<T>(
        this IEnumerable<T> source, Func<T, int> key, int n, Func<T, string> tieBreaker)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(tieBreaker);
        ArgumentOutOfRangeException.ThrowIfNegative(n);

        return source.OrderByDescending(key)
                     .ThenBy(tieBreaker, StringComparer.Ordinal)
                     .Take(n);
    }
}
