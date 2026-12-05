using Core.Domain;

namespace Api.Contracts;

// Вихідний DTO — HTTP-контракт товару. Поля і їхні назви в JSON (id, sku, name, unit, quantity)
// фіксуються тут і не залежать від внутрішньої будови Product: приватних полів, станів, обчислюваних властивостей.
public sealed record ProductDto(string Id, string Sku, string Name, string Unit, int Quantity);

public static class ProductMapping
{
    public static ProductDto ToContract(this Product product) =>
        new(product.Id, product.Sku, product.Name, product.Unit, product.Quantity);
}
