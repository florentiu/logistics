using Logistics.Domain.Shared;

namespace Logistics.Domain.Warehouse.Products;

/// <summary>O fișă de produs (sau un import de fișe) care nu se poate salva; <see cref="Errors"/>: ce nu e bun, rând cu rând.</summary>
public sealed class InvalidProductException : DomainException
{
    public InvalidProductException()
    {
    }

    public InvalidProductException(string message)
        : base(message)
    {
    }

    public InvalidProductException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public InvalidProductException(string message, IReadOnlyList<string> errors)
        : base(message)
    {
        Errors = errors;
    }

    public IReadOnlyList<string> Errors { get; } = [];
}
