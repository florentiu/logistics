using System.Text.Json.Serialization;

namespace Logistics.Domain.LoadPlans;

/// <summary>
/// Cum se judecă echilibrul mărfii: containerul se ridică cu macaraua, iar Codul CTU îi dă o limită
/// pentru centrul de greutate; camionul are limitele în diagrama lui de încărcare.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<CargoSpaceKind>))]
public enum CargoSpaceKind
{
    [JsonStringEnumMemberName("container")]
    Container,

    [JsonStringEnumMemberName("truck")]
    Truck,
}

/// <summary>
/// Caroseria spațiului, după care se desenează: containerul uscat (tablă ondulată), reefer-ul (izolat,
/// cu agregatul de frig), prelata (stâlpi și prelată pe laterale) și duba izotermă a semiremorcii.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<CargoBody>))]
public enum CargoBody
{
    [JsonStringEnumMemberName("dry")]
    Dry,

    [JsonStringEnumMemberName("reefer")]
    Reefer,

    [JsonStringEnumMemberName("curtain")]
    Curtain,

    [JsonStringEnumMemberName("insulated")]
    Insulated,
}

/// <summary>Ușa prin care intră marfa (mm).</summary>
public sealed record Door(int Width, int Height);

/// <summary>
/// Un spațiu de încărcare: felul și caroseria lui, interiorul (mm), ușa prin care intră marfa dacă e
/// mai mică decât interiorul (null: e cât interiorul, sau marfa intră și pe lateral, ca la prelată) și
/// sarcina utilă (kg; null: nu se știe, se scrie din plăcuța containerului).
/// </summary>
public sealed record CargoSpace(string Key, string Name, CargoSpaceKind Kind, CargoBody Body, int Length, int Width, int Height, Door? Door, int? Payload);

/// <summary>
/// Spațiile standard din care se alege la o simulare. Valorile sunt un punct de plecare: în simulare
/// se scriu cele ale containerului sau ale remorcii primite, dacă sunt altele (Codul CTU trimite la
/// operator pentru dimensiunile exacte).
/// </summary>
public static class CargoSpaces
{
    // Containerele, din IMO MSC.1/Circ.1498 (materialul informativ al Codului CTU, 2014):
    // - interiorul: cel minim din standardul ISO (fig. 3.5); la reefer, cel tipic (fig. 3.35);
    // - ușa: cea minimă (1.2.1.4.5); la reefer e cât interiorul (1.3.13);
    // - sarcina utilă: ratingul ISO (1.1.7.2; unele containere au 32.500 sau 34.000 kg) minus tara de
    //   planificare (fig. 3.6). Tara reefer-ului nu e în circulară, deci nici sarcina lui utilă.
    private const int IsoRating = 30_480;

    // Camioanele: masa totală a unui articulat cu 2 + 3 axe (Directiva 96/53/CE, anexa I, 2.2.2 a),
    // minus tractorul (cât presupune MSC.1/Circ.1498, 2.4) și remorca (tara din fișa producătorului).
    private const int RoadLimit = 40_000;
    private const int TractorTare = 8_200;

    public static IReadOnlyList<CargoSpace> All { get; } =
    [
        new("20dv", "20' DV", CargoSpaceKind.Container, CargoBody.Dry, 5_867, 2_330, 2_350, new Door(2_286, 2_261), IsoRating - 2_300),
        new("40dv", "40' DV", CargoSpaceKind.Container, CargoBody.Dry, 11_998, 2_330, 2_350, new Door(2_286, 2_261), IsoRating - 4_000),
        new("40hc", "40' HC", CargoSpaceKind.Container, CargoBody.Dry, 11_998, 2_330, 2_655, new Door(2_286, 2_566), IsoRating - 4_000),
        new("45hc", "45' HC", CargoSpaceKind.Container, CargoBody.Dry, 13_522, 2_330, 2_655, new Door(2_286, 2_566), IsoRating - 4_400),
        new("20rf", "20' reefer", CargoSpaceKind.Container, CargoBody.Reefer, 5_468, 2_294, 2_350, null, null),
        new("40rh", "40' reefer HC", CargoSpaceKind.Container, CargoBody.Reefer, 11_590, 2_294, 2_554, null, null),

        // DP World, Euroliner: 13,62 × 2,48 m, înalt de 2,65 m în față și 2,75 m la ușile din spate
        // (se ia cea mai mică); tara 6.880–7.100 kg (se ia cea mai mare)
        new("curtainsider", "Prelată 13,6 m", CargoSpaceKind.Truck, CargoBody.Curtain, 13_620, 2_480, 2_650, null, RoadLimit - TractorTare - 7_100),

        // Kögel MEGA P90: 13.620 mm, „clear interior height three meters throughout”, tara 6.130 kg;
        // lățimea de la Schmitz Cargobull S.CS MEGA (Kögel nu o dă)
        new("mega", "Mega 13,6 m", CargoSpaceKind.Truck, CargoBody.Curtain, 13_620, 2_480, 3_000, null, RoadLimit - TractorTare - 6_130),

        // Krone Cool Liner SDR 27 eL4-S: 13.310 × 2.460 × 2.630 mm; tara din fișă e fără agregatul de
        // frig, deci sarcina utilă nu se poate socoti din ea
        new("reefer-trailer", "Frigorifică 13,3 m", CargoSpaceKind.Truck, CargoBody.Insulated, 13_310, 2_460, 2_630, null, null),
    ];

    /// <summary>Spațiul cu cheia dată, sau null.</summary>
    public static CargoSpace? Find(string? key) => All.FirstOrDefault(space => space.Key == key);
}
