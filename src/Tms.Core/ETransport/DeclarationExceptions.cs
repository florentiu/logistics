using Tms.Shared;

namespace Tms.ETransport;

/// <summary>De ce nu se pot da declarațiile cerute (mesajul e pentru utilizator).</summary>
public abstract class DeclarationException : DomainException
{
    protected DeclarationException()
    {
    }

    protected DeclarationException(string message)
        : base(message)
    {
    }

    protected DeclarationException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>Declarația nu trece de schema ANAF (de obicei: lipsesc datele firmei).</summary>
public sealed class InvalidDeclarationException : DeclarationException
{
    public InvalidDeclarationException()
    {
    }

    public InvalidDeclarationException(string message)
        : base(message)
    {
    }

    public InvalidDeclarationException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <param name="declarations">Generatorul (știe ce lipsește din datele firmei).</param>
    /// <param name="errors">Erorile de schemă.</param>
    public static InvalidDeclarationException For(Declarations declarations, IReadOnlyList<string> errors)
    {
        var missing = declarations.MissingCompanyData();

        return new InvalidDeclarationException(missing.Count > 0
            ? $"Completează în Setări: {string.Join(", ", missing)}."
            : "Declarația nu respectă schema ANAF:\n- " + string.Join("\n- ", errors));
    }
}

/// <summary>Cursa nu are nicio declarație de generat (sau niciuna obligatorie, dacă s-au cerut doar acelea).</summary>
public sealed class NothingToDeclareException : DeclarationException
{
    public NothingToDeclareException()
        : base("Nicio declarație de generat pentru cursa asta.")
    {
    }

    public NothingToDeclareException(string message)
        : base(message)
    {
    }

    public NothingToDeclareException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>Comanda cerută nu e pe cursa dubei.</summary>
public sealed class OrderNotOnTripException : DeclarationException
{
    public OrderNotOnTripException()
    {
    }

    public OrderNotOnTripException(string message)
        : base(message)
    {
    }

    public OrderNotOnTripException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public static OrderNotOnTripException For(string orderNumber, string plate) =>
        new($"Comanda {orderNumber} nu e pe cursa {plate}.");
}

/// <summary>Duba cerută nu are cursă în planul de azi.</summary>
public sealed class TripNotFoundException : DeclarationException
{
    public TripNotFoundException()
        : base("Duba nu are cursă în planul de azi.")
    {
    }

    public TripNotFoundException(string message)
        : base(message)
    {
    }

    public TripNotFoundException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
