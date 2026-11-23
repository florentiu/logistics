namespace Logistics.Kernel;

/// <summary>
/// Unitatea de lucru: un caz de utilizare care scrie (o culegere, o recepție, o depozitare) se
/// salvează tot sau deloc. Ce scriu repository-urile cât rulează <see cref="RunAsync{T}"/> se
/// salvează împreună, la sfârșit; o excepție (o regulă încălcată, o eroare a bazei, o cerere
/// oprită) anulează tot.
/// </summary>
/// <remarks>
/// <para>
/// Granița o pune serviciul din Domain/ al modulului, pentru că el știe ce înseamnă cazul de utilizare.
/// Repository-urile nu știu că sunt într-o unitate. Implementarea e în aplicație (tranzacția
/// bazei de date); în testele logicii, pașii rulează pe loc.
/// </para>
/// <para>
/// O unitate pornită în alta face parte din ea și se salvează odată cu cea mare (marfa intrată
/// în stoc la recepția unei sosiri). Dacă cea mică eșuează, se anulează doar ce a scris ea,
/// chiar dacă cine a pornit-o prinde excepția și merge mai departe.
/// </para>
/// <para>Pașii unei unități merg unul după altul, nu în paralel.</para>
/// </remarks>
public interface IUnitOfWork
{
    /// <summary>Rulează pașii ca o singură unitate; dă rezultatul lor după ce s-a salvat tot.</summary>
    Task<T> RunAsync<T>(Func<Task<T>> work, CancellationToken cancellationToken = default);
}
