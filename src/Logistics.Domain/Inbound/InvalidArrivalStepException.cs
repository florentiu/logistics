using Logistics.Domain.Shared;

namespace Logistics.Domain.Inbound;

/// <summary>Un pas care nu se poate face acum (sosirea e în altă stare, rampa e ocupată, lipsesc cantități).</summary>
public sealed class InvalidArrivalStepException : DomainException
{
    public InvalidArrivalStepException()
    {
    }

    public InvalidArrivalStepException(string message)
        : base(message)
    {
    }

    public InvalidArrivalStepException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
