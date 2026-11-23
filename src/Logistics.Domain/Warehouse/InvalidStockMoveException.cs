using Logistics.Domain.Shared;

namespace Logistics.Domain.Warehouse;

/// <summary>O mișcare de stoc care nu se poate face (locație blocată sau necunoscută, cantitate prea mare).</summary>
public sealed class InvalidStockMoveException : DomainException
{
    public InvalidStockMoveException()
    {
    }

    public InvalidStockMoveException(string message)
        : base(message)
    {
    }

    public InvalidStockMoveException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
