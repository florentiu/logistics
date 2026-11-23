using Logistics.Domain.Orders;
using Logistics.Domain.Shared;

namespace Logistics.Domain.Labels;

/// <summary>Foile unei comenzi, câte una pe colet, completate automat (cu adresa și codul QR al coletului).</summary>
public sealed class LabelFactory(IUrlGenerator urls)
{
    public IReadOnlyList<ParcelLabel> ForOrder(Order order, LabelTransport transport, Sender sender, DateOnly date) =>
    [
        .. order.Packages.Select((package, i) =>
        {
            var n = i + 1;
            var link = urls.To($"labels/parcel/{order.Number}/{n}").AbsoluteUri;

            return ParcelLabel.Sheet(order, package, n, link, QrSvg.Render(link), transport, sender, date);
        }),
    ];
}
