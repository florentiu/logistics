using System.Collections.Frozen;
using System.Collections.ObjectModel;

namespace Logistics.Domain.Geo;

/// <summary>
/// Datele de referință: zonele de livrare, localitățile (cu coordonate) și județele.
/// Le folosesc planificarea, setările și foile pentru colete.
/// </summary>
public static class Locations
{
    /// <summary>Zonele de livrare, cheie → nume, în ordinea în care se arată.</summary>
    public static IReadOnlyDictionary<string, string> Zones { get; } = new ReadOnlyDictionary<string, string>(
        new OrderedDictionary<string, string>
        {
            ["bucuresti-ilfov"] = "București-Ilfov",
            ["muntenia"] = "Muntenia",
            ["oltenia"] = "Oltenia",
            ["dobrogea"] = "Dobrogea",
            ["moldova"] = "Moldova",
            ["transilvania"] = "Transilvania",
            ["banat"] = "Banat",
            ["crisana-maramures"] = "Crișana-Maramureș",
        });

    public static IReadOnlyList<City> Cities { get; } =
    [
        new("București", "B", "bucuresti-ilfov", 44.4268, 26.1025),
        new("Voluntari", "IF", "bucuresti-ilfov", 44.4925, 26.1914),
        new("Otopeni", "IF", "bucuresti-ilfov", 44.55, 26.07),
        new("Ploiești", "PH", "muntenia", 44.9419, 26.0225),
        new("Pitești", "AG", "muntenia", 44.8565, 24.8692),
        new("Târgoviște", "DB", "muntenia", 44.9254, 25.4567),
        new("Buzău", "BZ", "muntenia", 45.15, 26.8333),
        new("Giurgiu", "GR", "muntenia", 43.9037, 25.9699),
        new("Slobozia", "IL", "muntenia", 44.5639, 27.3661),
        new("Craiova", "DJ", "oltenia", 44.3302, 23.7949),
        new("Râmnicu Vâlcea", "VL", "oltenia", 45.0997, 24.3693),
        new("Târgu Jiu", "GJ", "oltenia", 45.035, 23.2747),
        new("Slatina", "OT", "oltenia", 44.4297, 24.3644),
        new("Constanța", "CT", "dobrogea", 44.1598, 28.6348),
        new("Tulcea", "TL", "dobrogea", 45.1716, 28.7914),
        new("Mangalia", "CT", "dobrogea", 43.8167, 28.5833),
        new("Iași", "IS", "moldova", 47.1585, 27.6014),
        new("Bacău", "BC", "moldova", 46.567, 26.9146),
        new("Suceava", "SV", "moldova", 47.6514, 26.2556),
        new("Galați", "GL", "moldova", 45.4353, 28.008),
        new("Focșani", "VN", "moldova", 45.6967, 27.1844),
        new("Târgu Mureș", "MS", "transilvania", 46.5425, 24.5575),
        new("Reghin", "MS", "transilvania", 46.7756, 24.7083),
        new("Sighișoara", "MS", "transilvania", 46.2197, 24.7964),
        new("Luduș", "MS", "transilvania", 46.4778, 24.0961),
        new("Târnăveni", "MS", "transilvania", 46.3306, 24.27),
        new("Cluj-Napoca", "CJ", "transilvania", 46.7712, 23.6236),
        new("Bistrița", "BN", "transilvania", 47.1333, 24.4833),
        new("Brașov", "BV", "transilvania", 45.6427, 25.5887),
        new("Sibiu", "SB", "transilvania", 45.7983, 24.1256),
        new("Alba Iulia", "AB", "transilvania", 46.0733, 23.5805),
        new("Miercurea Ciuc", "HR", "transilvania", 46.3594, 25.8017),
        new("Odorheiu Secuiesc", "HR", "transilvania", 46.305, 25.2967),
        new("Sfântu Gheorghe", "CV", "transilvania", 45.8636, 25.7875),
        new("Timișoara", "TM", "banat", 45.7489, 21.2087),
        new("Arad", "AR", "banat", 46.1866, 21.3123),
        new("Reșița", "CS", "banat", 45.3008, 21.8892),
        new("Oradea", "BH", "crisana-maramures", 47.0465, 21.9189),
        new("Baia Mare", "MM", "crisana-maramures", 47.6567, 23.585),
        new("Satu Mare", "SM", "crisana-maramures", 47.79, 22.89),
    ];

    /// <summary>Denumirile județelor, după indicativ.</summary>
    public static FrozenDictionary<string, string> CountyNames { get; } = new Dictionary<string, string>
    {
        ["AB"] = "Alba", ["AR"] = "Arad", ["AG"] = "Argeș", ["BC"] = "Bacău", ["BH"] = "Bihor", ["BN"] = "Bistrița-Năsăud",
        ["BT"] = "Botoșani", ["BV"] = "Brașov", ["BR"] = "Brăila", ["BZ"] = "Buzău", ["CS"] = "Caraș-Severin", ["CL"] = "Călărași",
        ["CJ"] = "Cluj", ["CT"] = "Constanța", ["CV"] = "Covasna", ["DB"] = "Dâmbovița", ["DJ"] = "Dolj", ["GL"] = "Galați",
        ["GR"] = "Giurgiu", ["GJ"] = "Gorj", ["HR"] = "Harghita", ["HD"] = "Hunedoara", ["IL"] = "Ialomița", ["IS"] = "Iași",
        ["IF"] = "Ilfov", ["MM"] = "Maramureș", ["MH"] = "Mehedinți", ["B"] = "București", ["MS"] = "Mureș", ["NT"] = "Neamț",
        ["OT"] = "Olt", ["PH"] = "Prahova", ["SM"] = "Satu Mare", ["SJ"] = "Sălaj", ["SB"] = "Sibiu", ["SV"] = "Suceava",
        ["TR"] = "Teleorman", ["TM"] = "Timiș", ["TL"] = "Tulcea", ["VS"] = "Vaslui", ["VL"] = "Vâlcea", ["VN"] = "Vrancea",
    }.ToFrozenDictionary();

    private static readonly FrozenDictionary<string, City> ByName = Cities.ToFrozenDictionary(c => c.Name);

    public static City? City(string name) => ByName.GetValueOrDefault(name);

    public static IReadOnlyList<string> CityNames() => [.. Cities.Select(c => c.Name)];
}
