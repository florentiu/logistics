namespace Logistics.Domain.Inbound;

/// <summary>
/// Cum se primesc camioanele: câte rampe are depozitul, cât durează o programare, după cât
/// timp un camion programat e întârziat și după cât timp așteptarea la poartă e prea lungă.
/// (Deocamdată valorile implicite; urmează să se aleagă în Setări.)
/// </summary>
public sealed record InboundRules(int Docks, int SlotMinutes, int GraceMinutes, int GateWaitMinutes)
{
    public static InboundRules Defaults { get; } = new(Docks: 4, SlotMinutes: 60, GraceMinutes: 15, GateWaitMinutes: 30);

    /// <summary>Rampele, de la 1.</summary>
    public IReadOnlyList<int> DockNumbers => [.. Enumerable.Range(1, Docks)];
}
