using Logistics.Domain.Shared;

namespace Logistics.Domain.Shipping;

/// <summary>O schimbare pe care starea expedierii nu o permite (sau un AWB care nu e bun); mesajul e pentru oameni.</summary>
public sealed class InvalidTransitionException : DomainException
{
    public InvalidTransitionException()
    {
    }

    public InvalidTransitionException(string message)
        : base(message)
    {
    }

    public InvalidTransitionException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
