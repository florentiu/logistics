namespace Logistics.Domain.Shared;

/// <summary>
/// O regulă a domeniului care nu permite pasul cerut (planul nu se poate confirma, o sosire
/// nu poate pleca încă, o expediere nu poate trece în starea cerută). Mesajul e pentru
/// oameni; aplicația îl arată și răspunde cu 422.
/// </summary>
public class DomainException : Exception
{
    public DomainException()
    {
    }

    public DomainException(string message)
        : base(message)
    {
    }

    public DomainException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
