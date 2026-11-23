using System.Globalization;
using System.Text.Json.Nodes;
using Logistics.Domain.Orders;
using Logistics.Domain.Shared;

namespace Logistics.Domain.Labels;

/// <summary>
/// Foaia din tiplă a unui colet: destinatarul, expeditorul, transportul și conținutul, fiecare
/// bloc cu tipurile lui. Câmpurile din <see cref="LabelField"/> se pot corecta; foaia ține minte
/// ce s-a corectat (<see cref="Edited"/>). Nu se schimbă: <see cref="With"/> dă o foaie nouă.
/// </summary>
/// <param name="Code">Codul coletului („CMD-30337-03”).</param>
/// <param name="N">Al câtelea colet e.</param>
/// <param name="Total">Câte colete are comanda.</param>
/// <param name="Link">Adresa coletului (din codul QR).</param>
/// <param name="Qr">Codul QR, SVG.</param>
/// <param name="Order">Numărul comenzii.</param>
/// <param name="Received">Când a intrat comanda (ora României).</param>
/// <param name="Date">Data livrării.</param>
/// <param name="Recipient">Destinatarul.</param>
/// <param name="Sender">Expeditorul.</param>
/// <param name="Transport">Transportul.</param>
/// <param name="Notes">Observațiile.</param>
/// <param name="Edited">Câmpurile corectate de mână (cheile din <see cref="LabelField"/>).</param>
/// <param name="Content">Conținutul.</param>
public sealed record ParcelLabel(
    string Code,
    int N,
    int Total,
    string Link,
    string Qr,
    string Order,
    DateTimeOffset Received,
    DateOnly Date,
    Recipient Recipient,
    Sender Sender,
    TransportBlock Transport,
    string Notes,
    IReadOnlyList<string> Edited,
    Content Content)
{
    /// <summary>Foaia completată automat pentru coletul <paramref name="n"/> din comandă.</summary>
    public static ParcelLabel Sheet(
        Order order,
        Package package,
        int n,
        string link,
        string qr,
        LabelTransport transport,
        Sender sender,
        DateOnly date) => new(
        Code: new ParcelCode(order.Number, n).ToString(),
        N: n,
        Total: order.Packages.Count,
        Link: link,
        Qr: qr,
        Order: order.Number,
        Received: RomanianClock.At(order.ReceivedAt),
        Date: date,
        Recipient: Recipient.Of(order),
        Sender: sender,
        Transport: transport.Block(order),
        Notes: "",
        Edited: [],
        Content: Content.Of(package));

    /// <summary>Valoarea câmpului, ca text: cum apare în formularul de corecturi și în istoric.</summary>
    public string Get(LabelField field) => field switch
    {
        LabelField.RecipientName => Recipient.Name,
        LabelField.RecipientStreet => Recipient.Street,
        LabelField.RecipientCity => Recipient.City,
        LabelField.RecipientCounty => Recipient.County,
        LabelField.RecipientPostal => Recipient.Postal ?? "",
        LabelField.RecipientCui => Recipient.Cui ?? "",
        LabelField.Date => Date.ToString(LabelFieldExtensions.DateFormat, CultureInfo.InvariantCulture),
        LabelField.TransportLabel => Transport.Label,
        LabelField.TransportPlate => Transport.Plate ?? "",
        LabelField.TransportDestination => Transport.Destination ?? "",
        LabelField.TransportStop => Transport.Stop?.ToString(CultureInfo.InvariantCulture) ?? "",
        LabelField.TransportUit => Transport.Uit,
        LabelField.TransportAwb => Transport.Awb,
        LabelField.ContentName => Content.Name,
        LabelField.ContentQty => LabelFieldExtensions.NumberText(Content.Qty),
        LabelField.ContentUnit => Content.Unit,
        LabelField.ContentDims => Content.Dims,
        LabelField.ContentKg => LabelFieldExtensions.NumberText(Content.Kg),
        LabelField.Notes => Notes,
        _ => throw new ArgumentOutOfRangeException(nameof(field)),
    };

    /// <summary>
    /// Foaia cu câmpurile date (cheie → valoare verificată, vezi <see cref="CorrectionForm"/>);
    /// câmpurile necunoscute se sar. Ce diferă de valoarea de acum se marchează ca modificat.
    /// </summary>
    public ParcelLabel With(IEnumerable<KeyValuePair<string, string>> values)
    {
        var label = this;
        var edited = Edited.ToList();
        foreach (var (key, value) in values)
        {
            if (LabelField.TryFrom(key) is not { } field)
            {
                continue;
            }
            // după text, cum îl arată foaia: un câmp gol rămâne gol, „9,50” e tot „9,5”
            var changed = label.Set(field, value);
            if (changed.Get(field) != label.Get(field))
            {
                edited.Add(field.Value);
            }
            label = changed;
        }

        return label with { Edited = [.. edited.Distinct()] };
    }

    /// <summary>Forma de date a foii (pentru pagini și pentru referințele din teste).</summary>
    public JsonObject ToJson() => new()
    {
        ["code"] = Code,
        ["n"] = N,
        ["total"] = Total,
        ["link"] = Link,
        ["qr"] = Qr,
        ["order"] = Order,
        ["received"] = Received,
        ["date"] = Date.ToString(LabelFieldExtensions.DateFormat, CultureInfo.InvariantCulture),
        ["recipient"] = Recipient.ToJson(),
        ["sender"] = Sender.ToJson(),
        ["transport"] = Transport.ToJson(),
        ["notes"] = Notes,
        ["edited"] = new JsonArray([.. Edited.Select(e => (JsonNode?)e)]),
        ["content"] = Content.ToJson(),
    };

    /// <summary>Câmpul dat cu altă valoare (text verificat, citit în tipul câmpului): pe foaie (dată, observații) sau în blocul lui.</summary>
    private ParcelLabel Set(LabelField field, string value) => field switch
    {
        LabelField.RecipientName => this with { Recipient = Recipient with { Name = value } },
        LabelField.RecipientStreet => this with { Recipient = Recipient with { Street = value } },
        LabelField.RecipientCity => this with { Recipient = Recipient with { City = value } },
        LabelField.RecipientCounty => this with { Recipient = Recipient with { County = value } },
        LabelField.RecipientPostal => this with { Recipient = Recipient with { Postal = value } },
        LabelField.RecipientCui => this with { Recipient = Recipient with { Cui = value } },
        LabelField.Date => this with { Date = DateOnly.ParseExact(value, LabelFieldExtensions.DateFormat, CultureInfo.InvariantCulture) },
        LabelField.TransportLabel => this with { Transport = Transport with { Label = value } },
        LabelField.TransportPlate => this with { Transport = Transport with { Plate = value } },
        LabelField.TransportDestination => this with { Transport = Transport with { Destination = value } },
        LabelField.TransportStop => this with { Transport = Transport with { Stop = value == "" ? null : int.Parse(value, NumberStyles.None, CultureInfo.InvariantCulture) } },
        LabelField.TransportUit => this with { Transport = Transport with { Uit = value } },
        LabelField.TransportAwb => this with { Transport = Transport with { Awb = value } },
        LabelField.ContentName => this with { Content = Content with { Name = value } },
        LabelField.ContentQty => this with { Content = Content with { Qty = LabelFieldExtensions.ParseNumber(value) } },
        LabelField.ContentUnit => this with { Content = Content with { Unit = value } },
        LabelField.ContentDims => this with { Content = Content with { Dims = value } },
        LabelField.ContentKg => this with { Content = Content with { Kg = LabelFieldExtensions.ParseNumber(value) } },
        LabelField.Notes => this with { Notes = value },
        _ => throw new ArgumentOutOfRangeException(nameof(field)),
    };
}
