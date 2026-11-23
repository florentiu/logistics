using Logistics.Domain.Settings.Transport;

namespace Logistics.Domain.Shipping.Gateway;

/// <summary>
/// Integrările știute (registru): cheia integrării unui transportator („innoship”) → cum se
/// construiește adaptorul pentru el. „manual” nu are adaptor: AWB-ul se scrie de mână. O
/// integrare nouă = încă o intrare, în AddInfrastructure.
/// </summary>
/// <param name="factories">
/// Cheia integrării → adaptorul pentru un transportator. Asincron, pentru că adaptorul își
/// citește cheia API (secretă) din baza de date.
/// </param>
public sealed class Gateways(IReadOnlyDictionary<string, Func<Carrier, CancellationToken, ValueTask<ICarrierGateway>>>? factories = null)
{
    private readonly IReadOnlyDictionary<string, Func<Carrier, CancellationToken, ValueTask<ICarrierGateway>>> factories =
        factories ?? new Dictionary<string, Func<Carrier, CancellationToken, ValueTask<ICarrierGateway>>>();

    /// <summary>Adaptorul transportatorului, sau null dacă AWB-ul se scrie de mână.</summary>
    public async ValueTask<ICarrierGateway?> ForAsync(Carrier carrier, CancellationToken cancellationToken = default) =>
        factories.TryGetValue(carrier.Integration, out var factory) ? await factory(carrier, cancellationToken).ConfigureAwait(false) : null;

    public bool IsAutomatic(Carrier carrier) => factories.ContainsKey(carrier.Integration);
}
