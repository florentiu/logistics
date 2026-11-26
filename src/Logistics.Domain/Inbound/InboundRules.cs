namespace Logistics.Domain.Inbound;

/// <summary>
/// Cum se primesc camioanele: cât durează o programare, după cât timp un camion programat e
/// întârziat și după cât timp așteptarea la poartă e prea lungă. Rampele sunt ale configurației
/// depozitului (<see cref="IDocks"/>).
/// (Deocamdată valorile implicite; urmează să se aleagă în Setări.)
/// </summary>
public sealed record InboundRules(int SlotMinutes, int GraceMinutes, int GateWaitMinutes)
{
    public static InboundRules Defaults { get; } = new(SlotMinutes: 60, GraceMinutes: 15, GateWaitMinutes: 30);
}
