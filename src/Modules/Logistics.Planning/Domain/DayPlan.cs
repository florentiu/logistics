using Logistics.Fleet.Domain;
using Logistics.Orders.Domain;
using Logistics.Settings.Domain;

namespace Logistics.Planning.Domain;

/// <summary>
/// Planul unei zile, cum îl vede dispecerul: comenzile primite până la ora limită, ce a
/// hotărât planificarea (<see cref="Plan"/>), dacă s-a confirmat și ce trece pe mâine.
/// </summary>
/// <param name="Date">Ziua.</param>
/// <param name="From">Începutul ferestrei, inclusiv.</param>
/// <param name="To">Sfârșitul ferestrei, exclusiv.</param>
/// <param name="Settings">Setările cu care s-a calculat.</param>
/// <param name="Fleet">Flota.</param>
/// <param name="Plan">Ce a hotărât planificarea.</param>
/// <param name="Tomorrow">Comenzile intrate după ora limită.</param>
/// <param name="ConfirmedAt">Când s-a confirmat, sau null.</param>
/// <param name="MovesCount">Câte comenzi din plan a mutat dispecerul.</param>
/// <param name="Now">Ora calculului.</param>
public sealed record DayPlan(
    DateOnly Date,
    DateTime From,
    DateTime To,
    CompanySettings Settings,
    IReadOnlyList<Vehicle> Fleet,
    Plan Plan,
    IReadOnlyList<Order> Tomorrow,
    DateTimeOffset? ConfirmedAt,
    int MovesCount,
    DateTimeOffset Now)
{
    public bool IsConfirmed => ConfirmedAt is not null;
}
