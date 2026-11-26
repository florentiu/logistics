using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse.Rotation;

namespace Logistics.Domain.Warehouse.Products;

/// <summary>
/// Fișa unui produs: paletul plin cu el (lungime, lățime, înălțime, în mm, și greutate, în kg, cu tot
/// cu paletul), câte bucăți sunt pe el și dacă un palet se poate pune peste altul. Din ea ies
/// capacitatea locațiilor (o bucată ocupă paletul împărțit la bucățile de pe el) și marfa din
/// simulările de încărcare (un palet din container e un palet din fișă). Fiecare e opțională: ce
/// lipsește nu se socotește (un produs fără fișă încape oriunde). O completează omul sau importul din
/// ERP (<see cref="ProductCsv"/>). Tot pe fișă stă regula de rotație a stocului produsului (FEFO,
/// FIFO …, <see cref="StockRotation"/>); fără ea, cea implicită din Setări.
/// </summary>
/// <param name="Code">Codul produsului (ca în stoc și pe avize).</param>
/// <param name="Name">Denumirea.</param>
/// <param name="Unit">Unitatea de măsură (BUC, KG …): o „bucată” e o unitate din asta.</param>
/// <param name="PalletLength">Lungimea paletului plin (mm).</param>
/// <param name="PalletWidth">Lățimea paletului plin (mm).</param>
/// <param name="PalletHeight">Înălțimea paletului plin, cu paletul (mm).</param>
/// <param name="PalletWeight">Greutatea paletului plin, cu paletul (kg).</param>
/// <param name="PerPallet">Câte bucăți sunt pe un palet.</param>
/// <param name="UpdatedAt">Când s-a schimbat fișa ultima oară.</param>
/// <param name="UpdatedBy">Cine a schimbat-o.</param>
/// <param name="Rotation">Cheia regulii de rotație (<see cref="StockRotation"/>); null: cea implicită.</param>
/// <param name="Stackable">Un palet se poate pune peste altul (și altul peste el); null: nu se știe.</param>
public sealed record ProductSheet(
    string Code,
    string Name,
    string Unit,
    int? PalletLength = null,
    int? PalletWidth = null,
    int? PalletHeight = null,
    decimal? PalletWeight = null,
    int? PerPallet = null,
    DateTimeOffset? UpdatedAt = null,
    string? UpdatedBy = null,
    string? Rotation = null,
    bool? Stackable = null)
{
    public const int CodeMaxLength = 40;

    public const int NameMaxLength = 120;

    public const int UnitMaxLength = 10;

    /// <summary>Cea mai mare latură a paletului (mm).</summary>
    public const int MaxSide = 20_000;

    /// <summary>Cea mai mare greutate a paletului plin (kg).</summary>
    public const decimal MaxWeight = 50_000;

    /// <summary>Cele mai multe bucăți pe un palet.</summary>
    public const int MaxPerPallet = 1_000_000;

    /// <summary>Volumul paletului plin (m³), dacă se știu toate trei laturile.</summary>
    public double? PalletVolume => PalletLength is { } l && PalletWidth is { } w && PalletHeight is { } h ? l / 1000d * (w / 1000d) * (h / 1000d) : null;

    /// <summary>Cât ocupă o bucată (m³): paletul împărțit la bucățile de pe el.</summary>
    public double? UnitVolume => PalletVolume is { } volume && PerPallet is { } per ? volume / per : null;

    /// <summary>Cât cântărește o bucată (kg): paletul împărțit la bucățile de pe el.</summary>
    public decimal? UnitWeight => PalletWeight is { } weight && PerPallet is { } per ? weight / per : null;

    /// <summary>Are ceva din care se socotește capacitatea (paleții, volumul sau greutatea)?</summary>
    public bool IsUseful => PerPallet is not null;

    /// <summary>Are tot paletul: laturile, greutatea și bucățile de pe el (de pus într-o simulare de încărcare).</summary>
    public bool IsComplete => PalletVolume is not null && PalletWeight is not null && PerPallet is not null;

    /// <summary>„1.200 × 800 × 1.400 mm”, paletul plin, sau null dacă lipsește o latură.</summary>
    public string? SizeText => PalletLength is { } l && PalletWidth is { } w && PalletHeight is { } h
        ? $"{RomanianFormat.Count(l)} × {RomanianFormat.Count(w)} × {RomanianFormat.Count(h)} mm"
        : null;

    /// <summary>Regula de rotație a fișei; null: cea implicită (sau o cheie pe care n-o știe nimeni, vezi <see cref="Problems"/>).</summary>
    public RotationRule? RotationRule => StockRotation.Find(Rotation);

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
        if (new[] { PalletLength, PalletWidth, PalletHeight }.Any(side => side is < 1 or > MaxSide))
        {
            problems.Add($"Laturile paletului sunt între 1 și {RomanianFormat.Count(MaxSide)} mm.");
        }
        if (PalletWeight is { } weight && (weight <= 0 || weight > MaxWeight || !Quantities.IsExact(weight)))
        {
            problems.Add($"Paletul plin cântărește între 0,001 și {RomanianFormat.Count((long)MaxWeight)} kg, cu cel mult {Quantities.Decimals} zecimale.");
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
