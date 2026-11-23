using System.Collections.Frozen;
using System.Globalization;
using Logistics.Domain.Shared;

namespace Logistics.Domain.Labels;

/// <summary>Câmpurile unei foi care se pot corecta de mână. Cheia (<c>Value</c>) e calea în foaie („recipient.name”).</summary>
public enum LabelField
{
    RecipientName,
    RecipientStreet,
    RecipientCity,
    RecipientCounty,
    RecipientPostal,
    RecipientCui,
    Date,
    TransportLabel,
    TransportPlate,
    TransportDestination,
    TransportStop,
    TransportUit,
    TransportAwb,
    ContentName,
    ContentQty,
    ContentUnit,
    ContentDims,
    ContentKg,
    Notes,
}

/// <summary>Unde se aplică o corectură: pe toată comanda sau doar pe un colet.</summary>
public enum LabelLevel
{
    Comanda,
    Colet,
}

public static class LabelFieldExtensions
{
    /// <summary>Cheia (calea în foaie) și numele, pentru fiecare câmp.</summary>
    private static readonly FrozenDictionary<LabelField, (string Value, string Label)> Table = new Dictionary<LabelField, (string, string)>
    {
        [LabelField.RecipientName] = ("recipient.name", "Destinatar"),
        [LabelField.RecipientStreet] = ("recipient.street", "Stradă și număr"),
        [LabelField.RecipientCity] = ("recipient.city", "Localitate"),
        [LabelField.RecipientCounty] = ("recipient.county", "Județ"),
        [LabelField.RecipientPostal] = ("recipient.postal", "Cod poștal"),
        [LabelField.RecipientCui] = ("recipient.cui", "CUI"),
        [LabelField.Date] = ("date", "Data livrării"),
        [LabelField.TransportLabel] = ("transport.label", "Transport"),
        [LabelField.TransportPlate] = ("transport.plate", "Număr mașină"),
        [LabelField.TransportDestination] = ("transport.destination", "Cursa spre"),
        [LabelField.TransportStop] = ("transport.stop", "Oprirea"),
        [LabelField.TransportUit] = ("transport.uit", "Cod UIT e-Transport"),
        [LabelField.TransportAwb] = ("transport.awb", "AWB"),
        [LabelField.ContentName] = ("content.name", "Conținut"),
        [LabelField.ContentQty] = ("content.qty", "Cantitate"),
        [LabelField.ContentUnit] = ("content.unit", "Unitate"),
        [LabelField.ContentDims] = ("content.dims", "Dimensiuni"),
        [LabelField.ContentKg] = ("content.kg", "Greutate (kg)"),
        [LabelField.Notes] = ("notes", "Observații"),
    }.ToFrozenDictionary();

    private static readonly FrozenDictionary<string, LabelField> ByValue = Table.ToFrozenDictionary(f => f.Value.Value, f => f.Key);

    extension(LabelField labelField)
    {
        /// <summary>Calea în foaie („recipient.name”).</summary>
        public string Value => Table[labelField].Value;

        public string Label => Table[labelField].Label;

        /// <summary>Conținutul și observațiile țin de colet; restul, de toată comanda.</summary>
        public LabelLevel Level => labelField is LabelField.ContentName or LabelField.ContentQty or LabelField.ContentUnit
            or LabelField.ContentDims or LabelField.ContentKg or LabelField.Notes
            ? LabelLevel.Colet
            : LabelLevel.Comanda;

        /// <summary>Ce nu e în regulă cu valoarea (null = e bună). Câmpurile goale sunt voie, în afară de dată.</summary>
        public string? Error(string value) => true switch
        {
            _ when labelField == LabelField.Date && !DateOnly.TryParseExact(value, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out _) => "Alege o dată.",
            _ when labelField is LabelField.ContentQty or LabelField.ContentKg && value != "" && !TryNumber(value, out _) => "Trebuie să fie un număr.",
            _ when labelField == LabelField.TransportStop && value != "" && !int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out _) => "Trebuie să fie un număr întreg.",
            _ => null,
        };

        /// <summary>Valoarea bună scrisă mereu la fel: numerele cu virgulă și fără zerouri în plus („9.50” → „9,5”), oprirea fără zerouri în față.</summary>
        public string Normalized(string value) => labelField switch
        {
            LabelField.ContentQty or LabelField.ContentKg => NumberText(ParseNumber(value)),
            LabelField.TransportStop when value != "" => int.Parse(value, NumberStyles.None, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture),
            _ => value,
        };
    }

    extension(LabelField)
    {
        public static LabelField? TryFrom(string value) => ByValue.TryGetValue(value, out var field) ? field : null;
    }

    /// <summary>Data de pe foaie, în formular și în corecturile salvate.</summary>
    public const string DateFormat = "yyyy-MM-dd";

    /// <summary>Un număr din formular (cantitatea, greutatea): gol = fără.</summary>
    public static decimal? ParseNumber(string value) =>
        value == "" ? null : TryNumber(value, out var number) ? number : throw new FormatException($"„{value}” nu e un număr.");

    /// <summary>Un număr cum apare în formular: virgulă la zecimale, fără separator de mii („9,5”); gol = fără.</summary>
    public static string NumberText(decimal? value) => value?.ToString("0.###", RomanianFormat.Culture) ?? "";

    /// <summary>Număr pozitiv, cu virgulă sau punct la zecimale („9,5”, „9.5”), fără separator de mii.</summary>
    private static bool TryNumber(string value, out decimal number) =>
        decimal.TryParse(value.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out number);
}

public static class LabelLevelExtensions
{
    extension(LabelLevel level)
    {
        /// <summary>Cheia salvată („comanda”, „colet”).</summary>
        public string Value => level == LabelLevel.Comanda ? "comanda" : "colet";

        /// <summary>Cheia sub care se păstrează corectura: „CMD-30337” sau „CMD-30337-03”.</summary>
        public string KeyFor(ParcelLabel label) => level == LabelLevel.Comanda ? label.Order : label.Code;
    }
}
