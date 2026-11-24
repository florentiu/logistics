using Logistics.Domain.Shared;

namespace Logistics.Domain.Warehouse;

/// <summary>
/// Lista de culegere a unei comenzi: de pe ce rafturi se ia fiecare produs (și ce lipsește din
/// stoc), apoi cât s-a cules și cine, apoi încărcarea. Fiecare pas e permis doar din starea
/// dinainte; altfel <see cref="InvalidStockMoveException"/>.
/// </summary>
/// <remarks>
/// <c>Version</c> e a câta salvare e lista (0: încă nesalvată). Pașii o păstrează; salvarea
/// peste o versiune care nu mai e cea din bază (altcineva a schimbat lista între timp) e
/// refuzată (<see cref="ChangedMeanwhile"/>). <c>Routed</c>: rândurile sunt în ordinea unui
/// traseu ales (<see cref="Reorder"/>), nu în cea făcută din plan; o completare din stoc o uită.
/// </remarks>
public sealed record Pick(
    int? Id,
    string OrderNumber,
    string Client,
    PickStatus Status,
    IReadOnlyList<PickLine> Lines,
    DateTimeOffset CreatedAt,
    DateTimeOffset? PickedAt = null,
    DateTimeOffset? LoadedAt = null,
    string Picker = "",
    int Version = 0,
    bool Routed = false)
{
    public static Pick Prepare(string orderNumber, string client, IEnumerable<PickLine> lines, DateTimeOffset at)
    {
        IReadOnlyList<PickLine> list = [.. lines];
        if (list.Count == 0)
        {
            throw new InvalidStockMoveException($"Comanda {orderNumber} nu are produse de cules (niciun cod de produs).");
        }

        return new Pick(null, orderNumber, client, PickStatus.Open, list, at);
    }

    /// <summary>
    /// Culegerea: cât s-a luat din fiecare rând cu raft (după poziția lui în listă). Un rând
    /// fără cantitate se ia întreg.
    /// </summary>
    /// <param name="picked">Poziția rândului → cât s-a cules.</param>
    /// <param name="picker">Cine a cules.</param>
    /// <param name="at">Când.</param>
    public Pick Collect(IReadOnlyDictionary<int, decimal> picked, string picker, DateTimeOffset at)
    {
        if (Status != PickStatus.Open)
        {
            throw new InvalidStockMoveException($"Comanda {OrderNumber} e „{Status.Title}”: nu mai e de cules.");
        }
        var lines = new List<PickLine>();
        for (var i = 0; i < Lines.Count; i++)
        {
            var line = Lines[i];
            if (line.IsMissing)
            {
                lines.Add(line.WithPicked(0));
                continue;
            }
            var quantity = picked.TryGetValue(i, out var taken) ? taken : line.Quantity;
            if (!Quantities.IsExact(quantity))
            {
                throw new InvalidStockMoveException($"{line.Name}: cantitatea are cel mult {Quantities.Decimals} zecimale.");
            }
            if (quantity < 0 || quantity > line.Quantity)
            {
                throw new InvalidStockMoveException($"{line.Name} de pe {line.Location}: se culeg între 0 și {RomanianFormat.Quantity(line.Quantity)} {line.Unit}.");
            }
            lines.Add(line.WithPicked(quantity));
        }

        return this with { Status = PickStatus.Picked, Lines = [.. lines], PickedAt = at, LoadedAt = null, Picker = picker };
    }

    /// <summary>Lipsurile căutate din nou în stoc: aceeași listă, cu rândurile noi. Doar cât e de cules.</summary>
    public Pick Refilled(IEnumerable<PickLine> lines)
    {
        if (Status != PickStatus.Open)
        {
            throw new InvalidStockMoveException($"Comanda {OrderNumber} e „{Status.Title}”: nu se mai completează.");
        }

        return new Pick(Id, OrderNumber, Client, Status, [.. lines], CreatedAt, Version: Version);
    }

    /// <summary>
    /// Rândurile în ordinea unui traseu (simularea culegerii): pozițiile lor de acum, fiecare o dată.
    /// Lista o păstrează până la cules (sau până la o completare din stoc, care aduce rânduri noi).
    /// </summary>
    public Pick Reorder(IReadOnlyList<int> order)
    {
        if (Status != PickStatus.Open)
        {
            throw new InvalidStockMoveException($"Comanda {OrderNumber} e „{Status.Title}”: ordinea culegerii nu se mai schimbă.");
        }
        if (order.Count != Lines.Count || order.Any(position => position < 0 || position >= Lines.Count) || order.Distinct().Count() != order.Count)
        {
            throw new InvalidStockMoveException($"Ordinea trebuie să cuprindă fiecare rând al listei o singură dată ({Lines.Count} rânduri).");
        }

        return this with { Lines = [.. order.Select(position => Lines[position])], Routed = true };
    }

    /// <summary>Marfa culeasă a plecat cu transportul.</summary>
    public Pick Load(DateTimeOffset at)
    {
        if (Status != PickStatus.Picked)
        {
            throw new InvalidStockMoveException($"Comanda {OrderNumber} e „{Status.Title}”: se încarcă doar după culegere.");
        }

        return this with { Status = PickStatus.Loaded, LoadedAt = at };
    }

    /// <summary>Lipsește ceva: fie n-a avut stoc, fie s-a cules mai puțin.</summary>
    public bool IsShort => Lines.Any(l => l.IsMissing || (l.Picked is { } picked && picked < l.Quantity));

    /// <summary>Refuzul unui pas pe lista asta, schimbată între timp de altcineva.</summary>
    public ConcurrentChangeException ChangedMeanwhile() =>
        new($"Lista de culegere a comenzii {OrderNumber} s-a schimbat între timp: altcineva a lucrat pe ea. Uită-te din nou pe listă și reia pasul.");
}
