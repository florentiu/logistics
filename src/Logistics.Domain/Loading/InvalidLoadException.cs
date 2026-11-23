using Logistics.Domain.Shared;

namespace Logistics.Domain.Loading;

/// <summary>O încărcare care nu se poate face (nu există, e făcută deja, sunt comenzi neculese). Mesajul e pentru oameni.</summary>
public sealed class InvalidLoadException : DomainException
{
    public InvalidLoadException()
    {
    }

    public InvalidLoadException(string message)
        : base(message)
    {
    }

    public InvalidLoadException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
