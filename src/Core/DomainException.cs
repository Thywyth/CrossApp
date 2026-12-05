namespace Core;

// Порушення бізнес-правила складу: видача понад залишок, недопустимий перехід стану, дубль запису,
// некоректний запис в імпортованих даних. Некоректні аргументи методів лишаються ArgumentException,
// а технічні збої (IOException, JsonException) — своїми типами.
public sealed class DomainException : Exception
{
    public DomainException(string message) : base(message) { }
    public DomainException(string message, Exception inner) : base(message, inner) { }
}
