namespace Core.Domain;

// Додаткове завдання 3: явний стан замовлення.
// Допустимі переходи перевіряє Order.EnsureTransition через switch expression:
//   Draft     -> Confirmed, Cancelled
//   Confirmed -> Cancelled
//   Cancelled — кінцевий стан, з нього переходів немає
public enum OrderStatus
{
    Draft,
    Confirmed,
    Cancelled
}
