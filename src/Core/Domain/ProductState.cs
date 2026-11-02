namespace Core.Domain;

// Явний стан життєвого циклу товару (та сама ідея, що й OrderStatus у додатковому завданні 3).
// Допустимі переходи перевіряє Product.ChangeState через switch expression:
//   Active    -> Suspended, Discontinued
//   Suspended -> Active, Discontinued
//   Discontinued — кінцевий стан, з нього переходів немає
public enum ProductState
{
    Active,
    Suspended,
    Discontinued
}
