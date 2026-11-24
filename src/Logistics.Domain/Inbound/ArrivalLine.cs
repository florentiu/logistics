using Logistics.Domain.Shared;

namespace Logistics.Domain.Inbound;

/// <summary>
/// Un produs de pe aviz: cât a anunțat furnizorul și, după recepție, cât a venit, cât din
/// ce a venit e deteriorat și loturile marfii bune (<see cref="Lots"/>; fără: marfa n-are lot).
/// Diferențele (lipsă, în plus, deteriorat) se calculează.
/// </summary>
public sealed record ArrivalLine(string Code, string Name, string Unit, decimal Expected, decimal? Received = null, decimal Damaged = 0, IReadOnlyList<LineBatch>? Batches = null)
{
    /// <summary>Loturile marfii bune, cum s-au scris la recepție (gol: fără lot).</summary>
    public IReadOnlyList<LineBatch> Lots => Batches ?? [];

    /// <summary>Marfa bună: primită, fără cea deteriorată.</summary>
    public decimal Good => (Received ?? 0) - Damaged;

    /// <summary>
    /// Recepția liniei: cât a venit, cât e deteriorat (din ce a venit) și loturile marfii bune.
    /// Un singur lot fără cantitate e toată marfa bună; mai multe trebuie să o adune exact.
    /// </summary>
    public ArrivalLine WithReceipt(decimal received, decimal damaged, IReadOnlyList<LineBatch>? batches = null)
    {
        if (received < 0 || damaged < 0)
        {
            throw new InvalidArrivalStepException($"{Name}: cantitățile nu pot fi negative.");
        }
        if (!Quantities.IsExact(received) || !Quantities.IsExact(damaged))
        {
            throw new InvalidArrivalStepException($"{Name}: cantitățile au cel mult {Quantities.Decimals} zecimale.");
        }
        if (damaged > received)
        {
            throw new InvalidArrivalStepException($"{Name}: deteriorate pot fi cel mult cele primite ({RomanianFormat.Quantity(received)}).");
        }

        return this with { Received = received, Damaged = damaged, Batches = Checked(batches ?? [], received - damaged) };
    }

    private static readonly DateOnly FirstExpiry = new(2000, 1, 1);
    private static readonly DateOnly LastExpiry = new(2100, 12, 31);

    /// <summary>Loturile, verificate: număr scurt sau dată, cantități pozitive, fiecare o dată, adunate cât marfa bună.</summary>
    private List<LineBatch>? Checked(IReadOnlyList<LineBatch> batches, decimal good)
    {
        if (batches.Count == 0)
        {
            return null;
        }
        List<LineBatch> lots = [.. batches.Select(batch => batch with { Number = (batch.Number ?? "").Trim() })];
        if (lots is [{ Quantity: <= 0 } single])
        {
            lots = [single with { Quantity = good }]; // un singur lot: toată marfa bună
        }
        foreach (var lot in lots)
        {
            if (lot.Number.Length == 0 && lot.Expires is null)
            {
                throw new InvalidArrivalStepException($"{Name}: un lot n-are nici număr, nici dată de expirare.");
            }
            if (lot.Number.Length > LineBatch.NumberMaxLength)
            {
                throw new InvalidArrivalStepException($"{Name}: numărul lotului are cel mult {LineBatch.NumberMaxLength} de caractere.");
            }
            if (lot.Expires is { } expires && (expires < FirstExpiry || expires > LastExpiry))
            {
                throw new InvalidArrivalStepException($"{Name}: data expirării lotului {lot.Number} nu e bună.");
            }
            if (lot.Quantity <= 0 || !Quantities.IsExact(lot.Quantity))
            {
                throw new InvalidArrivalStepException($"{Name}: cantitatea unui lot e un număr pozitiv, cu cel mult {Quantities.Decimals} zecimale.");
            }
        }
        if (lots.GroupBy(lot => (lot.Number, lot.Expires)).Any(group => group.Count() > 1))
        {
            throw new InvalidArrivalStepException($"{Name}: un lot apare de două ori.");
        }
        var sum = lots.Sum(lot => lot.Quantity);
        if (sum != good)
        {
            throw new InvalidArrivalStepException($"{Name}: loturile au {RomanianFormat.Quantity(sum)} {Unit}, iar marfa bună e {RomanianFormat.Quantity(good)} {Unit}.");
        }

        return lots;
    }

    public decimal Missing => Received is { } received ? Math.Max(0, Expected - received) : 0;

    public decimal Extra => Received is { } received ? Math.Max(0, received - Expected) : 0;

    public bool HasIssue => Missing > 0 || Extra > 0 || Damaged > 0;

    /// <summary>Diferența, pentru oameni: „lipsă 4 BUC, deteriorat 1 BUC”.</summary>
    public string Issue()
    {
        (string Label, decimal Quantity)[] parts = [("lipsă", Missing), ("în plus", Extra), ("deteriorat", Damaged)];

        return string.Join(", ", parts.Where(p => p.Quantity > 0).Select(p => $"{p.Label} {RomanianFormat.Quantity(p.Quantity)} {Unit}"));
    }
}
