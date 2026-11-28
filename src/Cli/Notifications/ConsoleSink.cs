using Core.Abstractions;
using Core.Events;

// Додаткове завдання 1: приймач, що виводить сповіщення в консоль
public sealed class ConsoleSink : INotificationSink
{
    public void Notify(CatalogChangedEventArgs change) =>
        Console.WriteLine($"[ConsoleSink] {ChangeLog.Format(change)}");
}
