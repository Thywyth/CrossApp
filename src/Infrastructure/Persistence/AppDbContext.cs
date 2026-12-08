using Core;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence;

// Одиниця роботи EF Core: відстежує зміни і перетворює їх на SQL під час SaveChanges.
// Не потокобезпечний — в Api реєструється як Scoped (свій екземпляр на кожен HTTP-запит).
public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<ProductRow> Products => Set<ProductRow>();
    public DbSet<BatchRow> Batches => Set<BatchRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var product = modelBuilder.Entity<ProductRow>();
        product.ToTable("Products");
        product.HasKey(p => p.Id);                                   // string-ключ
        product.Property(p => p.Id).HasMaxLength(32);
        product.Property(p => p.Sku).IsRequired().HasMaxLength(32);
        product.Property(p => p.Name).IsRequired().HasMaxLength(200);
        product.Property(p => p.Unit).IsRequired().HasMaxLength(20);
        product.Property(p => p.Quantity).IsRequired();
        product.HasIndex(p => p.Sku).IsUnique();                     // артикул унікальний

        // 1:N: один товар — багато партій; видалення товару видаляє і його партії
        product.HasMany(p => p.Batches)
               .WithOne(b => b.Product)
               .HasForeignKey(b => b.ProductId)
               .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<BatchRow>(b =>
        {
            b.ToTable("Batches");
            b.HasKey(x => x.Id);
            b.Property(x => x.ProductId).HasMaxLength(32);
            b.Property(x => x.Amount).IsRequired();
            b.Property(x => x.ReceivedAt).IsRequired();
        });

        // Початкові дані (20 товарів тижня 7) потрапляють у міграцію: database update на чистій БД
        // відтворює і схему, і стартовий каталог
        product.HasData(SampleData.Products().Select(p => new ProductRow
        {
            Id = p.Id, Sku = p.Sku, Name = p.Name, Unit = p.Unit, Quantity = p.Quantity
        }));
    }
}
