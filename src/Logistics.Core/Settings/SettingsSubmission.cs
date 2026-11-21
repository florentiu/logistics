using System.Text.RegularExpressions;
using Logistics.Transport;

namespace Logistics.Settings;

/// <summary>
/// Ce trimite pagina Setări, pregătit pentru verificare și salvare: textele fără spații la
/// capete, CUI-ul fără „RO”, logo-ul de acum (nu vine din formular) și cheile transportatorilor.
/// Un transportator își păstrează cheia (e în plan și în datele salvate); unul nou o primește
/// din nume („Curier Rapid” → „curier-rapid”), iar zonele care trimiteau la cheia lui de pagină
/// („nou:1”) trimit la cea nouă.
/// </summary>
public static partial class SettingsSubmission
{
    /// <summary>Documentul de verificat și cheile API trimise (câte una pentru fiecare transportator, în ordine; goală = neschimbată).</summary>
    public static (SettingsDocument Settings, IReadOnlyList<string> ApiKeys) Prepare(SettingsDocument sent, CompanySettings current)
    {
        List<CarrierDocument> carriers = [];
        List<string> ids = [];
        Dictionary<string, string> renamed = [];
        for (var i = 0; i < sent.Carriers.Count; i++)
        {
            var carrier = sent.Carriers[i];
            var name = carrier.Name.Trim();
            var id = Carrier.IsValidId(carrier.Id) && !ids.Contains(carrier.Id) ? carrier.Id : IdFrom(name, ids);
            ids.Add(id);
            if (carrier.Id != id)
            {
                renamed[carrier.Id] = id;
            }
            carriers.Add(carrier with
            {
                Id = id,
                Name = name,
                Color = carrier.Color is >= 1 and <= Carrier.Colors ? carrier.Color : (i % Carrier.Colors) + 1,
                Options = carrier.Integration == Carrier.InnoshipIntegration
                    ? new CarrierOptionsDocument
                    {
                        Location = carrier.Options?.Location.Trim() ?? "",
                        CourierId = carrier.Options?.CourierId,
                        ServiceId = carrier.Options?.ServiceId ?? 1,
                    }
                    : null,
                ApiKey = null,
            });
        }

        var cui = sent.Company.Cui.Trim();
        var settings = sent with
        {
            Cutoff = sent.Cutoff.Trim(),
            PlanningEnd = sent.PlanningEnd.Trim(),
            Depot = sent.Depot.Trim(),
            Carriers = carriers,
            Company = new Company(
                Name: sent.Company.Name.Trim(),
                Cui: cui.StartsWith("RO", StringComparison.OrdinalIgnoreCase) ? cui[2..].TrimStart() : cui,
                Street: sent.Company.Street.Trim(),
                Number: sent.Company.Number.Trim(),
                PostalCode: sent.Company.PostalCode.Trim(),
                LogoFile: current.Company.LogoFile,
                LogoVersion: current.Company.LogoVersion),
            SmallByZone = sent.SmallByZone.ToDictionary(z => z.Key, z => renamed.GetValueOrDefault(z.Value, z.Value)),
        };

        return (settings, [.. sent.Carriers.Select(c => c.ApiKey?.Trim() ?? "")]);
    }

    /// <summary>O cheie nouă din nume: fără diacritice, litere mici și liniuțe, unică.</summary>
    private static string IdFrom(string name, List<string> taken)
    {
        var ascii = name.ToLowerInvariant()
            .Replace('ă', 'a').Replace('â', 'a').Replace('î', 'i')
            .Replace('ș', 's').Replace('ş', 's').Replace('ț', 't').Replace('ţ', 't');
        var slug = NotLetterOrDigit().Replace(ascii, "-").Trim('-');
        slug = slug.Length > 26 ? slug[..26] : slug;
        slug = slug.Length == 0 ? "transportator" : slug;
        slug = Carrier.IsValidId(slug) ? slug : $"t-{slug}";
        var id = slug;
        for (var n = 2; taken.Contains(id); n++)
        {
            id = $"{slug}-{n}";
        }

        return id;
    }

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NotLetterOrDigit();
}
