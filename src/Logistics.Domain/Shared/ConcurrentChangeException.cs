namespace Logistics.Domain.Shared;

/// <summary>
/// Altcineva a schimbat între timp același lucru (o listă de culegere deschisă pe două
/// tablete, un dublu clic, o pagină veche): pasul nu se face, ca să nu treacă peste schimbarea
/// lui. Se reia pe ce e acum. Aplicația răspunde cu 409.
/// </summary>
/// <remarks>
/// Nu e o <see cref="DomainException"/>: pasul cerut e corect, doar că pe date vechi.
/// </remarks>
public sealed class ConcurrentChangeException : Exception
{
    public ConcurrentChangeException()
    {
    }

    public ConcurrentChangeException(string message)
        : base(message)
    {
    }

    public ConcurrentChangeException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
