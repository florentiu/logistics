using Tms.Orders;
using Tms.Shared;

namespace Tms.Shipping.Gateway;

/// <summary>O adresă pentru transportator: cine, unde și cum îl găsește curierul.</summary>
public sealed record Address(
    string Name,
    string Contact,
    string Street,
    string City,
    string County,
    string PostalCode = "",
    string Phone = "",
    string Email = "",
    string Country = "RO");

/// <summary>Ce întoarce transportatorul la generarea AWB-ului.</summary>
/// <param name="Awb">AWB-ul.</param>
/// <param name="TrackingUrl">Pagina de urmărire pentru client.</param>
/// <param name="ExternalRef">Ce îi trebuie transportatorului mai târziu (la Innoship: curierul ales).</param>
public sealed record Booking(string Awb, string? TrackingUrl = null, string? ExternalRef = null);

/// <summary>Eticheta (AWB-ul de lipit pe colet), cum o dă transportatorul: de obicei PDF A6.</summary>
public sealed record LabelFile(ReadOnlyMemory<byte> Content, string ContentType = "application/pdf", string FileName = "awb.pdf");

/// <summary>Ce primește un transportator ca să genereze AWB-ul: expedierea, adresele și coletele.</summary>
/// <param name="Shipment">Expedierea.</param>
/// <param name="From">Expeditorul (firma, din depozit).</param>
/// <param name="To">Destinatarul.</param>
/// <param name="Parcels">Coletele, în cm și kg, câte unul pe colet.</param>
/// <param name="Contents">Ce e în colete, pe scurt.</param>
public sealed record ShipmentRequest(Shipment Shipment, Address From, Address To, IReadOnlyList<Package> Parcels, string Contents)
{
    public double TotalKg
    {
        get
        {
            var sum = 0.0;
            foreach (var parcel in Parcels)
            {
                sum += parcel.Kg;
            }

            return sum;
        }
    }
}

/// <summary>
/// O stare nouă de la transportator, deja tradusă în stările noastre (cu textul lui, ca notă).
/// Fără dată (null), contează ora la care am aflat-o.
/// </summary>
public sealed record TrackingUpdate(string Awb, ShipmentStatus Status, DateTimeOffset? At = null, string Note = "");

/// <summary>Transportatorul a refuzat cererea sau nu răspunde; mesajul e pentru oameni (cu motivul lui, dacă l-a dat).</summary>
public sealed class GatewayException : DomainException
{
    public GatewayException()
    {
    }

    public GatewayException(string message)
        : base(message)
    {
    }

    public GatewayException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
