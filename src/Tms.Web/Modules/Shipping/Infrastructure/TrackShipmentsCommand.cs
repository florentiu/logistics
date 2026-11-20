using Tms.Shipping;
using Tms.Shipping.Gateway;
using Tms.Web.Accounts;

namespace Tms.Web.Modules.Shipping.Infrastructure;

/// <summary>
/// Întreabă transportatorii unde au ajuns coletele cu AWB (<c>dotnet Tms.Web.dll tms:urmarire</c>),
/// dacă modulul Expedieri e pornit. Rulează și singur, periodic (<see cref="ShipmentTracking"/>).
/// </summary>
/// <remarks>Ca <c>tms:urmarire</c> din Laravel, fără firmă: o instalare e a unei singure firme.</remarks>
public sealed class TrackShipmentsCommand(EnabledModules modules, ShippingService shipping)
{
    public const string Name = "tms:urmarire";

    public async Task<int> RunAsync(ITerminal terminal, CancellationToken cancellationToken = default)
    {
        if (!await modules.IsEnabledAsync("shipping", cancellationToken).ConfigureAwait(false))
        {
            return 0;
        }
        try
        {
            terminal.Info($"{await shipping.TrackAsync(cancellationToken).ConfigureAwait(false)} expedieri cu stare nouă");
        }
        catch (GatewayException exception)
        {
            terminal.Error(exception.Message); // un transportator nu răspunde: data viitoare
        }

        return 0;
    }
}
