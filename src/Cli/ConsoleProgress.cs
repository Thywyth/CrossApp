// Додаткове завдання 3 (тиждень 8): IProgress<int> малює відсотки імпорту в одному рядку консолі.
// Власна синхронна реалізація замість Progress<T>: у консолі немає SynchronizationContext, тому Progress<T>
// викликав би обробник у пулі потоків, і рядки прогресу могли б друкуватися не по черзі.
public sealed class ConsoleProgress : IProgress<int>
{
    private bool _started;

    public void Report(int value)
    {
        _started = true;
        Console.Write($"\r  Прогрес: {value,3}% [{new string('#', value / 5),-20}]");
    }

    // Перевести рядок після останнього відсотка (і після скасування посеред імпорту)
    public void Finish()
    {
        if (_started)
        {
            Console.WriteLine();
            _started = false;
        }
    }
}
