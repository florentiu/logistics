namespace Tms.Inbound;

/// <summary>
/// Cine vrea să afle când s-a recepționat o sosire (Observer). Sosirile nu știu cine
/// ascultă: modulele se înscriu singure (de exemplu Depozitul, care pune marfa bună în zona
/// de recepție, de unde se depozitează pe rafturi).
/// </summary>
public interface IReceiptObserver
{
    /// <summary>Sosirea tocmai a fost recepționată (cu cantitățile primite și deteriorate pe produs).</summary>
    Task ReceivedAsync(Arrival arrival, CancellationToken cancellationToken = default);
}
