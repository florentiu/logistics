using System.Collections.Frozen;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using System.Xml.Schema;
using Tms.Fleet;
using Tms.Orders;
using Tms.Settings;
using Tms.Shared;

namespace Tms.ETransport;

/// <summary>
/// Declarațiile RO e-Transport (ANAF) pentru cursele flotei proprii.
/// </summary>
/// <remarks>
/// O declarație = o partidă = livrarea la un client, deci o cursă cu N opriri are N declarații
/// (N coduri UIT). Format: schema oficială v2 (Schema/schema_ETR_v2_20230126.xsd), operațiunea
/// 30 — transport pe teritoriul național, scop 101 — comercializare.
/// <para>
/// Obligatoriu (OUG 41/2022, Ordinul ANAF/AVR 1337/1268/2024): bunuri cu risc fiscal ridicat
/// (îmbrăcămintea și încălțămintea sunt pe listă), vehicul de cel puțin 2,5 t, partida peste
/// 500 kg brut sau peste 10.000 lei fără TVA. UIT-ul se cere cu cel mult 3 zile înainte de
/// plecare și e valabil 5 zile.
/// </para>
/// În PHP se numea ETransport, ca namespace-ul.
/// </remarks>
/// <param name="company">Firma care declară.</param>
/// <param name="depot">Locul de plecare (strada și numărul sunt ale firmei).</param>
public sealed partial class Declarations(Company company, Depot depot)
{
    public const string Namespace = "mfp:anaf:dgti:eTransport:declaratie:v2";
    public const double LimitKg = 500;
    public const double LimitLei = 10000;
    private const string Operation = "30";  // TTN — transport pe teritoriul național
    private const string Purpose = "101";   // comercializare
    private const string DocAviz = "30";    // aviz de însoțire a mărfii

    /// <summary>Codurile de județ din schema ANAF (după indicativul auto).</summary>
    public static FrozenDictionary<string, int> Counties { get; } = new Dictionary<string, int>
    {
        ["AB"] = 1, ["AR"] = 2, ["AG"] = 3, ["BC"] = 4, ["BH"] = 5, ["BN"] = 6, ["BT"] = 7, ["BV"] = 8, ["BR"] = 9,
        ["BZ"] = 10, ["CS"] = 11, ["CL"] = 51, ["CJ"] = 12, ["CT"] = 13, ["CV"] = 14, ["DB"] = 15, ["DJ"] = 16,
        ["GL"] = 17, ["GR"] = 52, ["GJ"] = 18, ["HR"] = 19, ["HD"] = 20, ["IL"] = 21, ["IS"] = 22, ["IF"] = 23,
        ["MM"] = 24, ["MH"] = 25, ["B"] = 40, ["MS"] = 26, ["NT"] = 27, ["OT"] = 28, ["PH"] = 29, ["SM"] = 30,
        ["SJ"] = 31, ["SB"] = 32, ["SV"] = 33, ["TR"] = 34, ["TM"] = 35, ["TL"] = 36, ["VS"] = 37, ["VL"] = 38,
        ["VN"] = 39,
    }.ToFrozenDictionary();

    private static readonly XNamespace Ns = Namespace;

    /// <summary>Schema ANAF, citită o dată (după compilare se poate folosi din mai multe fire).</summary>
    private static readonly Lazy<XmlSchemaSet> Schema = new(LoadSchema);

    /// <summary>Ce lipsește din datele firmei ca să putem declara.</summary>
    public IReadOnlyList<string> MissingCompanyData()
    {
        var missing = new List<string>();
        if (Texts.Trim(company.Name) == "")
        {
            missing.Add("denumirea firmei");
        }
        if (!Company.IsValidCui(company.Cui))
        {
            missing.Add("CUI-ul firmei");
        }
        if (Texts.Trim(company.Street) == "")
        {
            missing.Add("strada depozitului");
        }

        return missing;
    }

    /// <summary>Numărul mașinii cum îl cere ANAF: doar litere mari și cifre („B01TMS”).</summary>
    public static string Plate(string plate) => NotPlateCharacter().Replace(Texts.UpperAscii(plate), "");

    /// <summary>Rezumatul unei partide: totaluri, dacă e obligatorie, ce lipsește.</summary>
    /// <param name="order">Comanda.</param>
    /// <param name="stop">Oprirea pe cursă.</param>
    public static Consignment Summary(Order order, int? stop = null)
    {
        var missing = new List<string>();
        var lines = order.Lines.GetArrayLength();
        if (lines == 0)
        {
            missing.Add("liniile de marfă");
        }
        if (IsEmpty(order.ClientCui))
        {
            missing.Add("CUI-ul clientului");
        }
        if (IsEmpty(order.Street))
        {
            missing.Add("strada de livrare");
        }

        return new Consignment(
            Id: order.Number,
            Stop: stop,
            Client: order.Client,
            ClientCui: order.ClientCui,
            Address: $"{Texts.Trim($"{order.Street} {order.StreetNo}")}, {order.City}, {order.County}",
            Lines: lines,
            GrossKg: GrossKg(order),
            ValueLei: ValueLei(order),
            Required: IsRequired(order),
            Missing: missing);
    }

    /// <summary>Partida trece de prag (500 kg brut sau 10.000 lei fără TVA), deci se declară.</summary>
    public static bool IsRequired(Order order) => GrossKg(order) > LimitKg || ValueLei(order) > LimitLei;

    /// <summary>Declarația (XML) pentru livrarea unei comenzi cu mașina dată.</summary>
    public string Xml(Order order, Vehicle vehicle, DateOnly date)
    {
        var day = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var notification = Element("notificare", ("codTipOperatiune", Operation));

        foreach (var line in order.Lines.Items())
        {
            notification.Add(Element("bunuriTransportate",
                ("codScopOperatiune", Purpose),
                ("codTarifar", line.Field("cn").ReadString()),
                ("denumireMarfa", line.Field("name").ReadString()),
                ("cantitate", Decimals(line.Field("qty"))),
                ("codUnitateMasura", line.Field("unit").ReadString()),
                ("greutateNeta", Decimals(line.Field("netKg"))),
                ("greutateBruta", Decimals(line.Field("grossKg"))),
                ("valoareLeiFaraTva", Decimals(line.Field("valueLei")))));
        }
        notification.Add(Element("partenerComercial", ("codTara", "RO"), ("cod", order.ClientCui), ("denumire", order.Client)));
        notification.Add(Element("dateTransport",
            ("nrVehicul", Plate(vehicle.Plate)),
            ("codTaraOrgTransport", "RO"),
            ("codOrgTransport", company.Cui),
            ("denumireOrgTransport", company.Name),
            ("dataTransport", day)));
        notification.Add(new XElement(Ns + "locStartTraseuRutier", Location(depot.County, depot.Name, company.Street, company.Number, company.PostalCode)));
        notification.Add(new XElement(Ns + "locFinalTraseuRutier", Location(order.County, order.City, order.Street, order.StreetNo, order.PostalCode)));
        notification.Add(Element("documenteTransport", ("tipDocument", DocAviz), ("numarDocument", order.Number), ("dataDocument", day)));

        var root = Element("eTransport", ("codDeclarant", company.Cui), ("refDeclarant", order.Number));
        root.Add(notification);

        return LibxmlText.Write(root);
    }

    /// <summary>
    /// Verifică XML-ul pe schema oficială ANAF. Erorile sunt scrise ca de libxml („Element
    /// '{ns}x': The attribute 'y' is required but missing.”), cum le vedea utilizatorul și înainte.
    /// </summary>
    /// <returns>Erorile, fiecare o dată (goală = valid).</returns>
    public static IReadOnlyList<string> Validate(string xml)
    {
        XDocument document;
        try
        {
            document = XDocument.Parse(xml);
        }
        catch (XmlException e)
        {
            return [e.Message];
        }
        var errors = new List<string>();
        document.Validate(Schema.Value, (source, e) => errors.Add(Message(source, e)));

        return [.. errors.Distinct()];
    }

    /// <summary>Numele fișierului: ziua, mașina, oprirea și comanda.</summary>
    public static string FileName(Order order, int? stop, Vehicle vehicle, DateOnly date) =>
        string.Create(CultureInfo.InvariantCulture, $"eTransport_{date:yyyy-MM-dd}_{Plate(vehicle.Plate)}_{stop}_{order.Number}.xml");

    private static XElement Location(string county, string city, string? street, string? number, string? postalCode) =>
        Element("locatie",
            ("codJudet", Counties.TryGetValue(county, out var code) ? code.ToString(CultureInfo.InvariantCulture) : null),
            ("denumireLocalitate", city),
            ("denumireStrada", street),
            ("numar", number),
            ("codPostal", postalCode));

    /// <summary>Un element cu atributele date, în ordine; cele goale sau lipsă nu se scriu.</summary>
    private static XElement Element(string name, params (string Name, string? Value)[] attributes) =>
        new(Ns + name, attributes.Where(a => !string.IsNullOrEmpty(a.Value)).Select(a => new XAttribute(a.Name, a.Value!)));

    /// <summary>Un număr cu două zecimale și punct („80.00”); ce nu e număr e 0.</summary>
    private static string Decimals(JsonElement value) =>
        ((decimal)Rounding.Round(value.ReadDouble(), 2)).ToString("0.00", CultureInfo.InvariantCulture);

    private static double GrossKg(Order order) => Total(order, "grossKg");

    private static double ValueLei(Order order) => Total(order, "valueLei");

    /// <summary>Suma unui câmp pe linii (doar liniile care îl au), rotunjită la două zecimale.</summary>
    private static double Total(Order order, string field)
    {
        var sum = 0.0;
        foreach (var line in order.Lines.Items())
        {
            if (line.Field(field) is { ValueKind: not JsonValueKind.Undefined } value)
            {
                sum += value.ReadDouble();
            }
        }

        return Rounding.Round(sum, 2);
    }

    /// <summary>Gol ca în PHP (empty): lipsă, text gol sau „0”.</summary>
    private static bool IsEmpty(string? value) => string.IsNullOrEmpty(value) || value == "0";

    /// <param name="source">Elementul sau atributul cu problema (la XDocument.Validate vine aici).</param>
    /// <param name="e">Eroarea.</param>
    private static string Message(object? source, ValidationEventArgs e)
    {
        var element = source as XElement ?? (source as XAttribute)?.Parent;
        var where = element is null ? "" : $"Element '{{{element.Name.NamespaceName}}}{element.Name.LocalName}'";
        if (source is XAttribute attribute)
        {
            where += $", attribute '{attribute.Name.LocalName}'";
        }
        var missing = MissingAttribute().Match(e.Message);

        return missing.Success
            ? $"{where}: The attribute '{missing.Groups[1].Value}' is required but missing."
            : where == "" ? e.Message : $"{where}: {e.Message}";
    }

    private static XmlSchemaSet LoadSchema()
    {
        using var stream = typeof(Declarations).Assembly.GetManifestResourceStream("Tms.ETransport.schema_ETR_v2.xsd")
            ?? throw new InvalidOperationException("Lipsește schema ANAF din Tms.Core.");
        using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit });
        var schemas = new XmlSchemaSet();
        schemas.Add(Namespace, reader);
        schemas.Compile();

        return schemas;
    }

    [GeneratedRegex("[^0-9A-Z]")]
    private static partial Regex NotPlateCharacter();

    [GeneratedRegex("^The required attribute '([^']+)' is missing\\.$")]
    private static partial Regex MissingAttribute();
}
