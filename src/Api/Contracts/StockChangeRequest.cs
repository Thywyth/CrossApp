namespace Api.Contracts;

// Тіло запиту для приходу і видачі: POST /api/products/{id}/receive | /issue
public sealed record StockChangeRequest(int Quantity);
