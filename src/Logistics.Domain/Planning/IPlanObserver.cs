namespace Logistics.Domain.Planning;

/// <summary>
/// Cine vrea să afle când se confirmă planul zilei (Observer). Planificarea nu știe cine
/// ascultă: observatorii se înscriu singuri, în DI (de exemplu Expedieri, care face câte o expediere
/// pentru fiecare comandă trimisă printr-un transportator).
/// </summary>
public interface IPlanObserver
{
    /// <summary>Planul zilei tocmai a fost confirmat (planul confirmat, cu ora confirmării).</summary>
    Task ConfirmedAsync(DayPlan day, CancellationToken cancellationToken = default);
}
