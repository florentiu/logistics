using Logistics.Domain.Shared;

namespace Logistics.Domain.Inbound;

/// <summary>
/// Un produs de pe aviz: cât a anunțat furnizorul și, după recepție, cât a venit și cât din
/// ce a venit e deteriorat. Diferențele (lipsă, în plus, deteriorat) se calculează.
/// </summary>
public sealed record ArrivalLine(string Code, string Name, string Unit, decimal Expected, decimal? Received = null, decimal Damaged = 0)
{
    /// <summary>Recepția liniei: cât a venit și cât e deteriorat (din ce a venit).</summary>
    public ArrivalLine WithReceipt(decimal received, decimal damaged)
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

        return this with { Received = received, Damaged = damaged };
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
