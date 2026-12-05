using Core.Reports;

namespace Core.Tests;

// Звіти тижня 7 — чисті функції: на однакових даних однаковий результат, без сховища і без диска
public class ReportServiceTests
{
    [Theory]   // 3) звіт на кількох наборах вхідних даних
    [InlineData(10, 2)]
    [InlineData(1, 0)]
    [InlineData(51, 4)]
    public void LowStock_CountsOnlyBelowThreshold(int threshold, int expected) =>
        Assert.Equal(expected, ReportService.LowStock(TestData.Items(), threshold).Count);

    [Fact]   // 4) детермінований топ-N: SKU-MID і SKU-MIX мають однаковий залишок 50, другий ключ — SKU
    public void TopByQuantity_IsDeterministic() =>
        Assert.Equal(new[] { "SKU-BIG", "SKU-MID" },
                     ReportService.TopByQuantity(TestData.Items(), 2).Select(l => l.Sku));

    [Fact]   // порожнє джерело не кидає виняток (Average і Max не викликаються)
    public void Totals_OnEmptySource_ReturnsZeros()
    {
        var t = ReportService.Totals([]);

        Assert.Equal((0, 0, 0d, 0), t);
    }

    [Fact]
    public void ByUnit_GroupsAndSums()
    {
        var groups = ReportService.ByUnit(TestData.Items());

        Assert.Equal(new[] { new GroupSummary("шт", 3, 153), new GroupSummary("кг", 2, 55) }, groups);
    }
}
