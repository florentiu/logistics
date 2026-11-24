using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse.Rotation;

namespace Logistics.Domain.Warehouse.Products;

/// <summary>
/// Fișa unui produs, pentru capacitatea locațiilor: cât ocupă o bucată (lungime, lățime, înălțime,
/// în mm), cât cântărește (kg) și câte bucăți intră pe un palet. Fiecare e opțională: ce lipsește
/// nu se socotește (un produs fără fișă încape oriunde, ca înainte). O completează omul sau
/// importul din ERP (<see cref="ProductCsv"/>). Tot pe fișă stă regula de rotație a stocului
/// produsului (FEFO, FIFO …, <see cref="StockRotation"/>); fără ea, cea implicită din Setări.
/// </summary>
/// <param name="Code">Codul produsului (ca în stoc și pe avize).</param>
/// <param name="Name">Denumirea.</param>
/// <param name="Unit">Unitatea de măsură (BUC, KG …): o „bucată” e o unitate din asta.</param>
/// <param name="Length">Lungimea unei bucăți (mm).</param>
/// <param name="Width">Lățimea unei bucăți (mm).</param>
/// <param name="Height">Înălțimea unei bucăți (mm).</param>
/// <param name="Weight">Greutatea unei bucăți (kg).</param>
/// <param name="PerPallet">Câte bucăți intră pe un palet.</param>
/// <param name="UpdatedAt">Când s-a schimbat fișa ultima oară.</param>
/// <param name="UpdatedBy">Cine a schimbat-o.</param>
/// <param name="Rotation">Cheia regulii de rotație (<see cref="StockRotation"/>); null: cea implicită.</param>
public sealed record ProductSheet(
    string Code,
    string Name,
    string Unit,
    int? Length = null,
    int? Width = null,
    int? Height = null,
    decimal? Weight = null,
    int? PerPallet = null,
    DateTimeOffset? UpdatedAt = null,
    string? UpdatedBy = null,
    string? Rotation = null)
{
    public const int CodeMaxLength = 40;

    public const int NameMaxLength = 120;

    public const int UnitMaxLength = 10;

    /// <summary>Cea mai mare latură a unei bucăți (mm).</summary>
    public const int MaxSide = 20_000;

    /// <summary>Cea mai mare greutate a unei bucăți (kg).</summary>
    public const decimal MaxWeight = 50_000;

    /// <summary>Cele mai multe bucăți pe un palet.</summary>
    public const int MaxPerPallet = 1_000_000;

    /// <summary>Volumul unei bucăți (m³), dacă se știu toate trei laturile.</summary>
    public double? Volume => Length is { } l && Width is { } w && Height is { } h ? l / 1000d * (w / 1000d) * (h / 1000d) : null;

    /// <summary>Are ceva din care se socotește capacitatea (volumul, paletul sau greutatea)?</summary>
    public bool IsUseful => Volume is not null || PerPallet is not null || Weight is not null;

    /// <summary>Are tot: laturile, greutatea și bucățile pe palet.</summary>
    public bool IsComplete => Volume is not null && PerPallet is not null && Weight is not null;

    /// <summary>Regula de rotație a fișei; null: cea implicită (sau o cheie pe care n-o știe nimeni, vezi <see cref="Problems"/>).</summary>
    public RotationRule? RotationRule => StockRotation.Find(Rotation);

    /// <summary>„1.200 × 800 × 600 mm”, sau null dacă lipsește o latură.</summary>
    public string? SizeText => Length is { } l && Width is { } w && Height is { } h
        ? $"{RomanianFormat.Count(l)} × {RomanianFormat.Count(w)} × {RomanianFormat.Count(h)} mm"
        : null;

    /// <summary>
    /// Ce nu e bun în fișă (mesajele, pentru om); gol dacă e bună. Codul, denumirea și unitatea
    /// trebuie să existe; măsurile, dacă sunt, în limite.
    /// </summary>
    public IReadOnlyList<string> Problems()
    {
        List<string> problems = [];
        if (string.IsNullOrWhiteSpace(Code))
        {
            problems.Add("Scrie codul produsului.");
        }
        else if (Code.Length > CodeMaxLength)
        {
            problems.Add($"Codul are cel mult {CodeMaxLength} de caractere.");
        }
        if (string.IsNullOrWhiteSpace(Name))
        {
            problems.Add("Scrie denumirea produsului.");
        }
        else if (Name.Length > NameMaxLength)
        {
            problems.Add($"Denumirea are cel mult {NameMaxLength} de caractere.");
        }
        if (string.IsNullOrWhiteSpace(Unit) || Unit.Length > UnitMaxLength)
        {
            problems.Add($"Unitatea de măsură are 1–{UnitMaxLength} caractere (BUC, KG).");
        }
        if (new[] { Length, Width, Height }.Any(side => side is < 1 or > MaxSide))
        {
            problems.Add($"Laturile unei bucăți sunt între 1 și {RomanianFormat.Count(MaxSide)} mm.");
        }
        if (Weight is { } weight && (weight <= 0 || weight > MaxWeight || !Quantities.IsExact(weight)))
        {
            problems.Add($"Greutatea unei bucăți e între 0,001 și {RomanianFormat.Count((long)MaxWeight)} kg, cu cel mult {Quantities.Decimals} zecimale.");
        }
        if (PerPallet is < 1 or > MaxPerPallet)
        {
            problems.Add($"Pe un palet intră între 1 și {RomanianFormat.Count(MaxPerPallet)} de bucăți.");
        }
        if (Rotation is not null && RotationRule is null)
        {
            problems.Add($"Regula de rotație „{Rotation}” nu există (una dintre: {StockRotation.Keys}).");
        }

        return problems;
    }
}
