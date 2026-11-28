using Core.Events;

// Спільний формат рядка журналу для обробника події та приймачів сповіщень
public static class ChangeLog
{
    public static string Format(CatalogChangedEventArgs e) =>
        $"{e.At:HH:mm:ss} {e.Kind,-8} {e.Id} {e.Delta,4:+0;-0} → залишок {e.QuantityAfter}";
}
