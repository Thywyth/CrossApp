namespace CrossApp.Contracts;

// Тиждень 11: партія надходження (рядок дочірньої таблиці Batches) у HTTP-контракті
public sealed record BatchDto(int Id, int Amount, DateTimeOffset ReceivedAt);
