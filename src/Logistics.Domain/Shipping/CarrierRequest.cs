using System.Globalization;

namespace Logistics.Domain.Shipping;

/// <summary>Ce i s-a cerut transportatorului pentru o expediere.</summary>
public enum CarrierRequestKind
{
    /// <summary>Să genereze AWB-ul.</summary>
    Book,

    /// <summary>Să anuleze AWB-ul.</summary>
    Cancel,
}

/// <summary>
/// O cerere către transportator pornită și încă fără rezultat salvat: generarea AWB-ului sau
/// anularea lui. Cât există, expedierea nu primește altă cerere (un dublu clic nu face două
/// AWB-uri) și nu-și schimbă starea.
/// </summary>
/// <remarks>
/// De obicei trăiește cât durează apelul. Rămâne doar dacă transportatorul n-a dat un răspuns
/// clar (<see cref="Unknown"/>) sau dacă aplicația a căzut între apel și salvare; atunci, după
/// <see cref="AnswerTime"/>, o lămurește omul, care verifică la transportator.
/// </remarks>
/// <param name="Kind">Ce s-a cerut.</param>
/// <param name="At">Când.</param>
/// <param name="By">Cine.</param>
/// <param name="Unknown">Apelul s-a terminat fără un răspuns clar: nu se știe dacă s-a făcut.</param>
public sealed record CarrierRequest(CarrierRequestKind Kind, DateTimeOffset At, string By, bool Unknown = false)
{
    /// <summary>Cât poate dura cel mult un răspuns: integrările așteaptă cel mult 30 de secunde.</summary>
    public static readonly TimeSpan AnswerTime = TimeSpan.FromMinutes(2);

    /// <summary>„Generarea AWB-ului” sau „Anularea AWB-ului”.</summary>
    public string Title => Kind.Title;

    /// <summary>
    /// Rezultatul nu mai poate veni de la sine: apelul s-a terminat fără răspuns clar sau a trecut
    /// timpul de răspuns. Atunci îl lămurește omul.
    /// </summary>
    public bool IsUnanswered(DateTimeOffset now) => Unknown || now - At > AnswerTime;

    /// <summary>„generarea AWB-ului, cerută de Ana Test la 14:05”, de pus într-o propoziție.</summary>
    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"{char.ToLowerInvariant(Title[0])}{Title[1..]}, cerută de {By} la {At:HH:mm}");
}

public static class CarrierRequestKindExtensions
{
    extension(CarrierRequestKind kind)
    {
        /// <summary>Cheia salvată în bază.</summary>
        public string Value => kind switch
        {
            CarrierRequestKind.Book => "book",
            CarrierRequestKind.Cancel => "cancel",
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };

        public string Title => kind switch
        {
            CarrierRequestKind.Book => "Generarea AWB-ului",
            CarrierRequestKind.Cancel => "Anularea AWB-ului",
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
    }

    extension(CarrierRequestKind)
    {
        /// <summary>Din cheia salvată; null dacă nu e una cunoscută.</summary>
        public static CarrierRequestKind? TryFrom(string value) => value switch
        {
            "book" => CarrierRequestKind.Book,
            "cancel" => CarrierRequestKind.Cancel,
            _ => null,
        };
    }
}
