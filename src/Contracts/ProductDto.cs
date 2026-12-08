namespace CrossApp.Contracts;

// Вихідний DTO — HTTP-контракт товару. Поля і їхні назви в JSON (id, sku, name, unit, quantity)
// фіксуються тут і не залежать від внутрішньої будови Product: приватних полів, станів, обчислюваних властивостей.
// Тиждень 12 (додаткове завдання 3): контракти винесено в окремий проєкт src/Contracts без залежностей,
// його використовують і Api (сервер), і Web (клієнт) — один опис JSON для обох сторін.
public sealed record ProductDto(string Id, string Sku, string Name, string Unit, int Quantity);
