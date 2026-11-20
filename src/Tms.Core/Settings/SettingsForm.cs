using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Tms.Geo;
using Tms.Shared;
using Tms.Transport;

namespace Tms.Settings;

/// <summary>
/// Setările trimise din pagina Setări, verificate câmp cu câmp. Un câmp greșit primește un
/// mesaj și rămâne la valoarea implicită.
/// </summary>
public sealed partial class SettingsForm
{
    private const string Positive = "Trebuie să fie un număr pozitiv.";
    private static readonly string[] Numbers = ["bigParcels", "bigM3", "maxRouteKm", "maxDetourKm", "maxDetourBigKm", "costPerKm"];

    private readonly JsonObject input;

    /// <summary>Setările curate, în forma din API.</summary>
    private readonly JsonObject output = CompanySettings.DefaultValues();

    /// <summary>Câmp → ce nu e în regulă, în ordinea verificării.</summary>
    private readonly OrderedDictionary<string, string> errors = [];

    /// <summary>Cheia trimisă de pagină pentru un transportator nou („nou:1”) → cheia lui.</summary>
    private readonly Dictionary<string, string> aliases = [];

    private SettingsForm(JsonObject input) => this.input = input;

    public bool IsValid => errors.Count == 0;

    public IReadOnlyDictionary<string, string> Errors => new ReadOnlyDictionary<string, string>(errors);

    /// <param name="input">Câmp → valoare, cum vin din pagina Setări.</param>
    /// <param name="current">Setările de acum (logo-ul nu vine din formular, se păstrează).</param>
    public static SettingsForm Submit(JsonObject input, CompanySettings current)
    {
        var form = new SettingsForm(input);
        form.CheckSchedule();
        form.CheckDepot();
        form.CheckNumbers();
        form.CheckCompany(current.Company);
        form.CheckCarriers();
        form.CheckZones();

        return form;
    }

    public CompanySettings Settings() => CompanySettings.FromArray(output);

    /// <summary>Ora limită și ora de confirmare: HH:MM, iar confirmarea după ora limită.</summary>
    private void CheckSchedule()
    {
        foreach (var key in (string[])["cutoff", "planningEnd"])
        {
            if (Text(input[key]) is { } time && TimePattern().IsMatch(time))
            {
                output[key] = time;
            }
            else
            {
                errors[key] = "Ora nu e validă.";
            }
        }
        if (!errors.ContainsKey("cutoff") && !errors.ContainsKey("planningEnd")
            && string.CompareOrdinal(output["planningEnd"].ReadString(), output["cutoff"].ReadString()) <= 0)
        {
            errors["planningEnd"] = "Trebuie să fie după ora limită pentru comenzi.";
        }
    }

    private void CheckDepot()
    {
        if (Text(input["depot"]) is { } depot && Locations.City(depot) is not null)
        {
            output["depot"] = depot;
        }
        else
        {
            errors["depot"] = "Alege o localitate din listă.";
        }
    }

    /// <summary>Pragurile și costul pe km: numere pozitive.</summary>
    private void CheckNumbers()
    {
        foreach (var key in Numbers)
        {
            if (PositiveNumber(input[key]) is { } value)
            {
                output[key] = value;
            }
            else
            {
                errors[key] = Positive;
            }
        }
    }

    /// <summary>Datele firmei (expeditorul de pe foi); câmpurile goale se pot completa mai târziu.</summary>
    private void CheckCompany(Company current)
    {
        var sent = input["company"] as JsonObject ?? [];
        var cui = Field(sent["cui"], 15);
        var company = new Company(
            Name: Field(sent["name"], 200),
            Cui: cui.StartsWith("RO", StringComparison.OrdinalIgnoreCase) ? cui[2..] : cui,
            Street: Field(sent["street"], 100),
            Number: Field(sent["number"], 20),
            PostalCode: Field(sent["postalCode"], 20),
            LogoFile: current.LogoFile,
            LogoVersion: current.LogoVersion);
        output["company"] = company.ToJson();

        if (company.Name == "")
        {
            errors["company.name"] = "Completează denumirea firmei.";
        }
        if (company.Cui != "" && !Company.IsValidCui(company.Cui))
        {
            errors["company.cui"] = "CUI-ul are doar cifre (fără RO).";
        }
    }

    /// <summary>
    /// Transportatorii: cel puțin unul, fiecare cu nume, tarif pe colet, integrare și culoare.
    /// Cheia se păstrează (e în plan și în datele salvate); unul nou o primește din nume
    /// („Curier Rapid” → „curier-rapid”).
    /// </summary>
    private void CheckCarriers()
    {
        var rows = input["carriers"] switch
        {
            JsonArray list => list.ToList(),
            JsonObject map => map.Select(row => row.Value).ToList(),
            _ => [],
        };
        var carriers = new JsonArray();
        var ids = new List<string>();
        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i] as JsonObject ?? [];
            var name = Field(row["name"], 60);
            if (name == "")
            {
                errors[$"carriers.{i}.name"] = "Completează numele transportatorului.";
            }
            var rate = PositiveNumber(row["perParcel"]);
            if (rate is null)
            {
                errors[$"carriers.{i}.perParcel"] = Positive;
            }
            var integration = row["integration"] is null ? "manual" : row["integration"].ReadString();
            if (!Carrier.Integrations.ContainsKey(integration))
            {
                errors[$"carriers.{i}.integration"] = "Alege una dintre integrări.";
            }
            var sentId = Text(row["id"]) ?? "";
            var id = Carrier.IsValidId(sentId) && !ids.Contains(sentId) ? sentId : IdFrom(name, ids);
            ids.Add(id);
            if (sentId != "" && sentId != id)
            {
                aliases[sentId] = id; // zonele pot trimite deja la el, după cheia din pagină
            }
            var color = row["color"].ReadInt32(fallback: 0);

            var carrier = new JsonObject
            {
                ["id"] = id,
                ["name"] = name,
                ["perParcel"] = rate ?? 0,
                ["integration"] = integration,
                ["color"] = color is >= 1 and <= Carrier.Colors ? color : (i % Carrier.Colors) + 1,
            };
            if (integration == "innoship")
            {
                carrier["options"] = InnoshipOptions(i, row["options"] as JsonObject ?? []);
            }
            carriers.Add(carrier);
        }
        if (carriers.Count == 0)
        {
            errors["carriers"] = "Adaugă cel puțin un transportator.";
            return;
        }
        output["carriers"] = carriers;
    }

    /// <summary>
    /// Ce cere Innoship în afară de cheia API (care e secretă și se salvează separat): locația
    /// (depozitul înregistrat în contul Innoship), opțional curierul și serviciul.
    /// </summary>
    private JsonObject InnoshipOptions(int i, JsonObject sent)
    {
        var location = Field(sent["location"], 50);
        if (location == "")
        {
            errors[$"carriers.{i}.options.location"] = "Completează locația din contul Innoship.";
        }
        var options = new JsonObject { ["location"] = location, ["serviceId"] = 1 };
        foreach (var key in (string[])["courierId", "serviceId"])
        {
            var value = Texts.Trim(sent[key].ReadString());
            if (value == "")
            {
                continue;
            }
            if (value.All(char.IsAsciiDigit) && int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
            {
                options[key] = number;
            }
            else
            {
                errors[$"carriers.{i}.options.{key}"] = "Trebuie să fie un număr întreg.";
            }
        }

        return options;
    }

    /// <summary>O cheie nouă din nume: fără diacritice, litere mici și liniuțe, unică.</summary>
    private static string IdFrom(string name, List<string> taken)
    {
        var ascii = name.ToLowerInvariant()
            .Replace('ă', 'a').Replace('â', 'a').Replace('î', 'i')
            .Replace('ș', 's').Replace('ş', 's').Replace('ț', 't').Replace('ţ', 't');
        var slug = NotLetterOrDigit().Replace(ascii, "-").Trim('-');
        slug = slug.Length > 26 ? slug[..26] : slug;
        slug = slug is "" or "0" ? "transportator" : slug;
        slug = Carrier.IsValidId(slug) ? slug : $"t-{slug}";

        var id = slug;
        for (var n = 2; taken.Contains(id); n++)
        {
            id = $"{slug}-{n}";
        }

        return id;
    }

    /// <summary>Pentru fiecare zonă, prin ce transportator pleacă comenzile mici.</summary>
    private void CheckZones()
    {
        var ids = (output["carriers"] as JsonArray ?? []).Select(c => c?["id"].ReadString()).ToList();
        var chosen = output["smallByZone"]!.AsObject();
        var sent = input["smallByZone"] as JsonObject;
        foreach (var zone in Locations.Zones.Keys)
        {
            var value = Text(sent?[zone]) is { } key ? aliases.GetValueOrDefault(key, key) : null;
            if (value is not null && ids.Contains(value))
            {
                chosen[zone] = value;
            }
            else
            {
                errors[$"small:{zone}"] = "Alege un transportator.";
            }
        }
    }

    /// <summary>Textul unui câmp, dacă e text (nu număr sau listă).</summary>
    private static string? Text(JsonNode? node) =>
        node is JsonValue value && value.GetValueKind() == JsonValueKind.String ? value.GetValue<string>() : null;

    /// <summary>Un câmp de text din formular: fără spații la capete, tăiat la lungimea maximă.</summary>
    private static string Field(JsonNode? node, int max) => Texts.Left(Texts.Trim(node.ReadString()), max);

    private static double? PositiveNumber(JsonNode? node) =>
        node.IsNumeric && node.ReadDouble() is var value && value >= 0 ? value : null;

    [GeneratedRegex("^([01][0-9]|2[0-3]):[0-5][0-9]$")]
    private static partial Regex TimePattern();

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NotLetterOrDigit();
}
