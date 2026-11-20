using Tms.Shared;

namespace Tms.Inbound;

/// <summary>
/// Un produs de pe aviz: cât a anunțat furnizorul și, după recepție, cât a venit și cât din
/// ce a venit e deteriorat. Diferențele (lipsă, în plus, deteriorat) se calculează.
/// </summary>
public sealed record ArrivalLine(string Code, string Name, string Unit, double Expected, double? Received = null, double Damaged = 0.0)
{
    /// <summary>Recepția liniei: cât a venit și cât e deteriorat (din ce a venit).</summary>
    public ArrivalLine WithReceipt(double received, double damaged)
    {
        if (received < 0 || damaged < 0)
        {
            throw new InvalidArrivalStepException($"{Name}: cantitățile nu pot fi negative.");
        }
        if (damaged > received)
        {
            throw new InvalidArrivalStepException($"{Name}: deteriorate pot fi cel mult cele primite ({Texts.Number(received)}).");
        }

        return this with { Received = received, Damaged = damaged };
    }

    public double Missing => Received is { } received ? Math.Max(0.0, Expected - received) : 0.0;

    public double Extra => Received is { } received ? Math.Max(0.0, received - Expected) : 0.0;

    public bool HasIssue => Missing > 0 || Extra > 0 || Damaged > 0;

    /// <summary>Diferența, pentru oameni: „lipsă 4 BUC, deteriorat 1 BUC”.</summary>
    public string Issue()
    {
        (string Label, double Quantity)[] parts = [("lipsă", Missing), ("în plus", Extra), ("deteriorat", Damaged)];

        return string.Join(", ", parts.Where(p => p.Quantity > 0).Select(p => $"{p.Label} {Quantity.Format(p.Quantity)} {Unit}"));
    }
}
