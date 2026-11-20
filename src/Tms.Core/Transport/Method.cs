namespace Tms.Transport;

/// <summary>
/// Cum pleacă o comandă: cu flota proprie, prin curierat (un transportator din Setări, vezi
/// <see cref="Carrier"/>) sau încă nu știm.
/// </summary>
public enum Method
{
    Neplanificat,
    Flota,
    Curierat,
}

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Naming",
    "CA1708",
    Justification = "Alarmă falsă: cele două blocuri extension(Method) generează tipuri cu nume care diferă doar prin literă mare.")]
public static class MethodExtensions
{
    extension(Method method)
    {
        /// <summary>Cheia salvată și din API („flota”).</summary>
        public string Value => method switch
        {
            Method.Neplanificat => "neplanificat",
            Method.Flota => "flota",
            Method.Curierat => "curierat",
            _ => throw new ArgumentOutOfRangeException(nameof(method)),
        };

        /// <summary>Titlul unei coloane sau al unui grup de comenzi („Flota proprie”).</summary>
        public string Title => method switch
        {
            Method.Neplanificat => "Neplanificate",
            Method.Flota => "Flota proprie",
            Method.Curierat => "Curierat",
            _ => throw new ArgumentOutOfRangeException(nameof(method)),
        };

        /// <summary>Pentru o singură comandă („Mașina proprie”).</summary>
        public string Label => method switch
        {
            Method.Neplanificat => "Neplanificat",
            Method.Flota => "Mașina proprie",
            Method.Curierat => "Curierat",
            _ => throw new ArgumentOutOfRangeException(nameof(method)),
        };
    }

    extension(Method)
    {
        /// <summary>Metoda cu cheia dată („flota”), sau null dacă nu e a unei metode.</summary>
        public static Method? TryFrom(string value) => value switch
        {
            "neplanificat" => Method.Neplanificat,
            "flota" => Method.Flota,
            "curierat" => Method.Curierat,
            _ => null,
        };
    }
}
