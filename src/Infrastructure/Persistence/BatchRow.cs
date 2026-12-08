namespace Infrastructure.Persistence;

// Партія надходження (варіант «Склад»): незмінний аудит приходів.
// Пишеться лише операцією приходу (подія Received), звичайний Update партію не створює.
// Видача зменшує Quantity у ProductRow, не стираючи журнал.
public sealed class BatchRow
{
    public int Id { get; set; }                        // автоінкремент
    public string ProductId { get; set; } = "";        // зовнішній ключ на ProductRow.Id
    public int Amount { get; set; }
    public DateTimeOffset ReceivedAt { get; set; }

    public ProductRow Product { get; set; } = null!;   // навігація N:1
}
