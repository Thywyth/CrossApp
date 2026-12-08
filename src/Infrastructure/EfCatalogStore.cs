using Core;
using Core.Abstractions;
using Core.Domain;
using Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure;

// Сховище на EF Core + SQLite за НЕЗМІНЕНИМ інтерфейсом ICatalogStore тижня 5.
// Синхронні виклики БД — свідоме навчальне спрощення для сумісності з контрактом тижня 5.
public sealed class EfCatalogStore(AppDbContext db) : ICatalogStore
{
    // Row → Product лише через фабрику: доменні інваріанти перевіряються і для даних з БД
    private static Product ToDomain(ProductRow row) =>
        Product.Create(row.Id, row.Sku, row.Name, row.Unit, row.Quantity);

    private static ProductRow ToRow(Product p) => new()
    {
        Id = p.Id, Sku = p.Sku, Name = p.Name, Unit = p.Unit, Quantity = p.Quantity
    };

    // Читання — AsNoTracking: EF не відстежує рядки, яких ми не змінюватимемо (швидше, менше пам'яті).
    // OrderBy виконується в SQL; після AsEnumerable мапінг у Product іде вже в пам'яті (LINQ to Objects)
    public IReadOnlyList<Product> List() =>
        db.Products.AsNoTracking()
          .OrderBy(x => x.Sku)
          .AsEnumerable()
          .Select(ToDomain)
          .ToList();

    public Product? GetById(string id) =>
        db.Products.AsNoTracking().SingleOrDefault(x => x.Id == id) is { } row
            ? ToDomain(row)
            : null;

    public void Add(Product item)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (db.Products.Any(x => x.Id == item.Id))
            throw new DomainException($"Запис з id={item.Id} уже існує.");
        EnsureSkuIsFree(item.Sku, item.Id);

        db.Products.Add(ToRow(item));
        Save();
    }

    public void Update(Product item)
    {
        ArgumentNullException.ThrowIfNull(item);
        EnsureSkuIsFree(item.Sku, item.Id);

        var row = db.Products.Single(x => x.Id == item.Id);   // відстежуваний рядок: зміниться лише те, що змінили
        row.Sku = item.Sku;
        row.Name = item.Name;
        row.Unit = item.Unit;
        row.Quantity = item.Quantity;
        Save();
    }

    public bool Remove(string id)
    {
        var row = db.Products.SingleOrDefault(x => x.Id == id);
        if (row is null) return false;

        db.Products.Remove(row);   // партії видаляє каскад (DeleteBehavior.Cascade)
        Save();
        return true;
    }

    // Унікальний Sku: перевіряємо заздалегідь, щоб повернути зрозумілу DomainException (→ 409), а не 500
    private void EnsureSkuIsFree(string sku, string ownId)
    {
        if (db.Products.Any(x => x.Sku == sku && x.Id != ownId))
            throw new DomainException($"Товар з артикулом {sku} уже існує.");
    }

    // Запасний захист від гонки двох запитів: порушення UNIQUE у БД теж стає DomainException
    private void Save()
    {
        try
        {
            db.SaveChanges();
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqliteException { SqliteErrorCode: 19 })
        {
            db.ChangeTracker.Clear();
            throw new DomainException("Запис порушує унікальність (id або артикул уже існує).", ex);
        }
    }
}
