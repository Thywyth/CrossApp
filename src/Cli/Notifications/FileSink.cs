using Core.Abstractions;
using Core.Events;

// Додаткове завдання 1: приймач, що дописує сповіщення у файл
public sealed class FileSink : INotificationSink
{
    private readonly string _path;

    public FileSink(string path)
    {
        _path = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
    }

    public void Notify(CatalogChangedEventArgs change)
    {
        try
        {
            File.AppendAllText(_path, ChangeLog.Format(change) + Environment.NewLine);
        }
        catch (IOException ex)
        {
            // Помилка запису журналу не повинна ламати вже виконану бізнес-операцію
            Console.WriteLine($"[FileSink] не вдалося записати у файл: {ex.Message}");
        }
    }
}
