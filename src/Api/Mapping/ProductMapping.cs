using Core.Domain;
using CrossApp.Contracts;

namespace Api.Mapping;

// Мапінг домен → контракт лишається в Api: проєкт Contracts не знає про Core
public static class ProductMapping
{
    public static ProductDto ToContract(this Product product) =>
        new(product.Id, product.Sku, product.Name, product.Unit, product.Quantity);
}
