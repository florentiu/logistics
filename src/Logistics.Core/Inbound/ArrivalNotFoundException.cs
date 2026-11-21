using Logistics.Shared;

namespace Logistics.Inbound;

/// <summary>Nu există sosirea cerută.</summary>
public sealed class ArrivalNotFoundException : DomainException
{
    public ArrivalNotFoundException()
    {
    }

    public ArrivalNotFoundException(string message)
        : base(message)
    {
    }

    public ArrivalNotFoundException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
