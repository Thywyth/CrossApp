namespace CrossApp.Contracts;

// Додаткове завдання 1: сторінка результатів — елементи поточної сторінки і загальна кількість за фільтром
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);
