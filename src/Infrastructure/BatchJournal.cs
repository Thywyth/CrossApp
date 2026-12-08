using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure;

public sealed record BatchInfo(int Id, int Amount, DateTimeOffset ReceivedAt);

// Журнал надходжень (BatchRow). Пишеться окремою операцією — при події Received від CatalogService,
// а не звичайним Update. Читання партій одного товару — запит до дочірньої таблиці за зовнішнім ключем.
public sealed class BatchJournal(AppDbContext db)
{
    public void Record(string productId, int amount, DateTimeOffset receivedAt)
    {
        db.Batches.Add(new BatchRow { ProductId = productId, Amount = amount, ReceivedAt = receivedAt });
        db.SaveChanges();
    }

    // Проєкція в DTO виконується в SQL (LINQ to Entities); сортування за датою — на клієнті,
    // бо SQLite не вміє впорядковувати DateTimeOffset
    public IReadOnlyList<BatchInfo> ForProduct(string productId) =>
        db.Batches.AsNoTracking()
          .Where(b => b.ProductId == productId)
          .Select(b => new BatchInfo(b.Id, b.Amount, b.ReceivedAt))
          .AsEnumerable()
          .OrderBy(b => b.ReceivedAt)
          .ThenBy(b => b.Id)
          .ToList();
}
