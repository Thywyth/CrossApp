using Core.Events;
using Core.Services;
using Core.Storage;

namespace Core.Tests;

// Сервіс тестується зі сховищем у пам'яті (тиждень 5): без диска, без консолі, нове сховище в кожному тесті
public class CatalogServiceTests
{
    [Fact]   // 1) інваріант: відмова і незмінний стан
    public void Receive_WithNegativeQuantity_Throws_AndKeepsState()
    {
        // Arrange
        var store = new InMemoryCatalogStore();
        var service = new CatalogService(store);
        var p = service.Add("SKU-1", "Кефір", "пак", 10);

        // Act + Assert: некоректний аргумент — ArgumentOutOfRangeException (різновид ArgumentException)
        Assert.Throws<ArgumentOutOfRangeException>(() => service.Receive(p.Id, -5));
        Assert.Equal(10, store.GetById(p.Id)!.Quantity);
    }

    [Fact]   // 2) подія з тижня 6 як спосіб перевірки: рівно одна подія Added
    public void Add_RaisesChangedExactlyOnce()
    {
        var service = new CatalogService(new InMemoryCatalogStore());
        var events = new List<CatalogChangedEventArgs>();
        service.Changed += (_, e) => events.Add(e);

        var p = service.Add("SKU-2", "Хліб", "шт", 7);

        var single = Assert.Single(events);
        Assert.Equal(CatalogChangeKind.Added, single.Kind);
        Assert.Equal(p.Id, single.Id);
        Assert.Equal(7, single.QuantityAfter);
    }

    [Fact]   // бізнес-правило: видача понад залишок — DomainException, події немає, залишок не змінився
    public void Issue_MoreThanStock_ThrowsDomainException_AndRaisesNoEvent()
    {
        var store = new InMemoryCatalogStore();
        var service = new CatalogService(store);
        var p = service.Add("SKU-3", "Масло", "пач", 4);
        var events = 0;
        service.Changed += (_, _) => events++;

        Assert.Throws<DomainException>(() => service.Issue(p.Id, 5));
        Assert.Equal(0, events);
        Assert.Equal(4, store.GetById(p.Id)!.Quantity);
    }

    [Fact]   // бізнес-помилка: прихід для неіснуючого запису
    public void Receive_UnknownId_ThrowsDomainException()
    {
        var service = new CatalogService(new InMemoryCatalogStore());

        var ex = Assert.Throws<DomainException>(() => service.Receive("NONE", 1));
        Assert.Contains("NONE", ex.Message);
    }

    [Fact]   // подія піднімається з правильною дельтою після успішної зміни
    public void Issue_RaisesIssuedWithNegativeDelta()
    {
        var service = new CatalogService(new InMemoryCatalogStore());
        var p = service.Add("SKU-4", "Цукор", "пак", 20);
        CatalogChangedEventArgs? last = null;
        service.Changed += (_, e) => last = e;

        service.Issue(p.Id, 8);

        Assert.NotNull(last);
        Assert.Equal(CatalogChangeKind.Issued, last.Kind);
        Assert.Equal(-8, last.Delta);
        Assert.Equal(12, last.QuantityAfter);
    }
}
