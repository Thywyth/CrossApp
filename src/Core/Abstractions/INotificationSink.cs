using Core.Events;

namespace Core.Abstractions;

// Додаткове завдання 1: альтернатива події — «приймач сповіщень», який сервіс отримує
// через конструктор (ручний DI тижня 5). Core знає лише цей контракт, а реалізації живуть у Cli.
public interface INotificationSink
{
    void Notify(CatalogChangedEventArgs change);
}
