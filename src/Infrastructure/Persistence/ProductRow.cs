namespace Infrastructure.Persistence;

// Модель зберігання (не доменна сутність): публічні сетери і навігація потрібні EF Core.
// У домен перетворюється лише через Product.Create — інваріанти перевіряються при кожному читанні з БД.
public sealed class ProductRow
{
    public string Id { get; set; } = "";
    public string Sku { get; set; } = "";
    public string Name { get; set; } = "";
    public string Unit { get; set; } = "";
    public int Quantity { get; set; }                  // поточний залишок

    public List<BatchRow> Batches { get; set; } = [];  // 1:N — журнал надходжень цього товару
}
