using System.Text.RegularExpressions;

namespace Logistics.Domain.Inbound;

/// <summary>
/// O sosire de marfă: avizul furnizorului (ce vine, când, pe ce rampă e programată) și ce
/// s-a întâmplat cu el: camionul la poartă, la rampă, recepția pe linii, plecarea. Fiecare
/// pas e permis doar din starea dinainte; altfel <see cref="InvalidArrivalStepException"/>.
/// </summary>
public sealed partial record Arrival(
    int? Id,
    string Number,
    string Supplier,
    string? SupplierCui,
    DateTimeOffset ExpectedAt,
    int SlotMinutes,
    int? Dock,
    string? Plate,
    IReadOnlyList<ArrivalLine> Lines,
    ArrivalStatus Status,
    DateTimeOffset AnnouncedAt,
    DateTimeOffset? ArrivedAt = null,
    DateTimeOffset? DockedAt = null,
    DateTimeOffset? ReceivedAt = null,
    DateTimeOffset? DepartedAt = null,
    DateTimeOffset? ResolvedAt = null,
    string Resolution = "")
{
    /// <summary>Câte caractere are cel mult rezolvarea diferențelor (cât coloana arrivals.resolution).</summary>
    public const int ResolutionMaxLength = 200;

    /// <summary>Un aviz nou, primit acum, pentru un camion așteptat la <paramref name="expectedAt"/> pe rampa <paramref name="dock"/>.</summary>
    public static Arrival Announce(
        string number,
        string supplier,
        string? supplierCui,
        DateTimeOffset expectedAt,
        int slotMinutes,
        int? dock,
        string? plate,
        IEnumerable<ArrivalLine> lines,
        DateTimeOffset at)
    {
        IReadOnlyList<ArrivalLine> list = [.. lines];
        if (list.Count == 0)
        {
            throw new InvalidArrivalStepException($"Avizul {number} nu are niciun produs.");
        }

        return new Arrival(null, number, supplier, supplierCui, expectedAt, slotMinutes, dock, plate is null ? null : NormalizePlate(plate), list, ArrivalStatus.Scheduled, at);
    }

    /// <summary>Camionul a ajuns la poartă (cu numărul lui de înmatriculare).</summary>
    public Arrival CheckIn(string plate, DateTimeOffset at)
    {
        Expect(ArrivalStatus.Scheduled, "să intre pe poartă");
        var normalized = NormalizePlate(plate);
        if (normalized == "")
        {
            throw new InvalidArrivalStepException("Scrie numărul de înmatriculare al camionului.");
        }

        return this with { Status = ArrivalStatus.AtGate, Plate = normalized, ArrivedAt = at };
    }

    /// <summary>Camionul trage la rampa dată și începe descărcarea.</summary>
    public Arrival DockAt(int dock, DateTimeOffset at)
    {
        Expect(ArrivalStatus.AtGate, "să tragă la rampă");

        return this with { Status = ArrivalStatus.Unloading, Dock = dock, DockedAt = at };
    }

    /// <summary>Recepția: pentru fiecare produs (după cod), cât a venit și cât e deteriorat.</summary>
    public Arrival Receive(IReadOnlyDictionary<string, LineCount> counts, DateTimeOffset at)
    {
        Expect(ArrivalStatus.Unloading, "să fie recepționată");
        IReadOnlyList<ArrivalLine> lines =
        [
            .. Lines.Select(line => counts.TryGetValue(line.Code, out var count)
                ? line.WithReceipt(count.Received, count.Damaged, count.Batches)
                : throw new InvalidArrivalStepException($"Lipsește cantitatea primită pentru {line.Name}.")),
        ];

        return this with { Status = ArrivalStatus.Received, Lines = lines, ReceivedAt = at };
    }

    /// <summary>Camionul a plecat (după recepție).</summary>
    public Arrival Depart(DateTimeOffset at)
    {
        Expect(ArrivalStatus.Received, "să plece");

        return this with { Status = ArrivalStatus.Departed, DepartedAt = at };
    }

    /// <summary>Avizul nu mai vine (doar cât camionul n-a ajuns).</summary>
    public Arrival Cancel()
    {
        Expect(ArrivalStatus.Scheduled, "să fie anulată");

        return this with { Status = ArrivalStatus.Cancelled };
    }

    /// <summary>Diferențele de la recepție sunt lămurite (cu furnizorul, în ERP): cum.</summary>
    public Arrival Resolve(string note, DateTimeOffset at)
    {
        if (!HasOpenIssues)
        {
            throw new InvalidArrivalStepException($"Avizul {Number} nu are diferențe de rezolvat.");
        }
        var text = note.Trim();
        if (text.Length < 3)
        {
            throw new InvalidArrivalStepException("Scrie pe scurt cum s-a rezolvat (de exemplu: furnizorul trimite diferența).");
        }
        if (text.Length > ResolutionMaxLength)
        {
            throw new InvalidArrivalStepException($"Rezolvarea are cel mult {ResolutionMaxLength} de caractere.");
        }

        return this with { ResolvedAt = at, Resolution = text };
    }

    /// <summary>Ora până la care e programată rampa.</summary>
    public DateTimeOffset SlotEnd => ExpectedAt.AddMinutes(SlotMinutes);

    /// <summary>Cu câte minute întârzie camionul (0 dacă nu întârzie sau a sosit).</summary>
    public int MinutesLate(DateTimeOffset now) =>
        Status != ArrivalStatus.Scheduled || now <= ExpectedAt ? 0 : WholeMinutes(now, ExpectedAt);

    /// <summary>De câte minute așteaptă camionul la poartă (0 dacă nu e la poartă).</summary>
    public int MinutesAtGate(DateTimeOffset now) =>
        Status == ArrivalStatus.AtGate && ArrivedAt is { } arrived ? Math.Max(0, WholeMinutes(now, arrived)) : 0;

    /// <summary>Liniile cu diferențe la recepție.</summary>
    public IReadOnlyList<ArrivalLine> Issues => [.. Lines.Where(l => l.HasIssue)];

    /// <summary>Are diferențe de la recepție nelămurite încă?</summary>
    public bool HasOpenIssues => Issues.Count > 0 && ResolvedAt is null;

    public decimal TotalExpected => Lines.Sum(l => l.Expected);

    /// <summary>Numărul de înmatriculare scris la fel: litere mari, spații simple („B 214 MKD”).</summary>
    public static string NormalizePlate(string plate) => Spaces().Replace(plate.Trim(), " ").ToUpperInvariant();

    private void Expect(ArrivalStatus status, string what)
    {
        if (Status != status)
        {
            throw new InvalidArrivalStepException($"Avizul {Number} e „{Status.Title}”: nu poate {what}.");
        }
    }

    /// <summary>Minutele întregi dintre două momente, din secunde întregi.</summary>
    private static int WholeMinutes(DateTimeOffset later, DateTimeOffset earlier) =>
        (int)((later.ToUnixTimeSeconds() - earlier.ToUnixTimeSeconds()) / 60);

    [GeneratedRegex(@"[ \t\n\v\f\r]+")]
    private static partial Regex Spaces();
}
