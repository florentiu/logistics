namespace Logistics.Domain.Inbound;

/// <summary>
/// Cine vrea să afle când s-a recepționat o sosire (Observer). Sosirile nu știu cine
/// ascultă: observatorii se înscriu singuri, în DI (de exemplu Depozitul, care pune marfa bună în zona
/// de recepție, de unde se depozitează pe rafturi).
/// </summary>
/// <remarks>
/// Observatorul rulează în unitatea de lucru a recepției (<see cref="Shared.IUnitOfWork"/>): ce
/// scrie se salvează odată cu recepția, iar dacă eșuează, recepția nu se salvează.
/// </remarks>
public interface IReceiptObserver
{
    /// <summary>Sosirea tocmai a fost recepționată (cu cantitățile primite și deteriorate pe produs).</summary>
    Task ReceivedAsync(Arrival arrival, CancellationToken cancellationToken = default);
}
