using System.Reflection;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Tms.Shared;

namespace Tms.Tests.Unit;

/// <summary>
/// Regula proiectului: nucleul (Tms.Core) nu depinde de niciun framework. Tot ce ține de
/// aplicație (bază de date, HTTP, configurare, sesiune) stă în Tms.Web și ajunge în nucleu
/// prin interfețe. Așa nucleul se poate testa în memorie.
/// </summary>
/// <remarks>Se uită în codul compilat (cu Mono.Cecil), deci prinde și ce e în corpul metodelor.</remarks>
public sealed class ArchitectureTest
{
    private static readonly Assembly Core = typeof(Actor).Assembly;

    /// <summary>Biblioteci independente de framework pe care nucleul le poate folosi.</summary>
    private static readonly string[] IndependentLibraries =
    [
        "QRCoder", // codurile QR de pe foile coletelor (chillerlan/php-qrcode în PHP)
    ];

    /// <summary>Ce nu se citește direct în nucleu și de unde vine în schimb.</summary>
    private static readonly (string Type, string Member, string Instead)[] ForbiddenCalls =
    [
        ("System.DateTime", "get_Now", "ceasul primit (TimeProvider)"),
        ("System.DateTime", "get_UtcNow", "ceasul primit (TimeProvider)"),
        ("System.DateTime", "get_Today", "ceasul primit (TimeProvider)"),
        ("System.DateTimeOffset", "get_Now", "ceasul primit (TimeProvider)"),
        ("System.DateTimeOffset", "get_UtcNow", "ceasul primit (TimeProvider)"),
        ("System.TimeProvider", "get_System", "ceasul primit (TimeProvider)"),
        ("System.Environment", "GetEnvironmentVariable", "setările primite de la aplicație"),
        ("System.Environment", "GetEnvironmentVariables", "setările primite de la aplicație"),
    ];

    /// <summary>
    /// Straturile nucleului, de jos în sus. Un namespace folosește doar namespace-uri de pe
    /// straturile de sub el, deci nu pot apărea dependențe circulare.
    /// </summary>
    /// <remarks>
    /// Ca în PHP, cu o diferență: Shared stă singur dedesubt, pentru că aici are și citirea
    /// rândurilor (Row) și a JSON-ului (JsonFields), pe care le folosesc toate celelalte.
    /// </remarks>
    private static readonly Dictionary<string, int> Layers = new()
    {
        ["Shared"] = 0,     // ceasul, adresele, rândurile, câmpurile JSON
        ["Geo"] = 1,        // puncte, localități
        ["Transport"] = 1,  // metodele de transport
        ["Fleet"] = 1,      // mașinile
        ["Orders"] = 2,     // comenzile
        ["Routing"] = 2,    // distanțe și drumuri
        ["History"] = 2,    // cine a făcut ce și când
        ["Settings"] = 3,   // ce a ales firma: program, depozit, praguri, firma
        ["Inbound"] = 3,    // sosirile de marfă: avize, poartă, rampe, recepție
        ["Planning"] = 4,   // planul zilei
        ["Warehouse"] = 4,  // stocul: locații, depozitare, culegere, mișcări
        ["Loading"] = 5,    // încărcarea pe curse: planul confirmat + ce e cules în depozit
        ["ETransport"] = 5, // declarațiile pentru cursele din plan
        ["Shipping"] = 5,   // expedierile prin transportatori, din planul confirmat
        ["Labels"] = 6,     // foile pentru colete (folosesc și e-Transport)
    };

    [Fact]
    public void CoreDoesNotDependOnAnyFramework()
    {
        var violations = Core.GetReferencedAssemblies()
            .Select(assembly => assembly.Name ?? "")
            .Where(name => !IsStandardLibrary(name) && !IndependentLibraries.Contains(name))
            .Select(name => $"{name} (o bibliotecă din afara .NET; dacă e independentă de framework, adaug-o în IndependentLibraries)");

        AssertNone(violations, "Tms.Core trebuie să fie independent de framework:");
    }

    [Fact]
    public void CoreReadsTimeAndSettingsOnlyFromWhatItIsGiven()
    {
        using var module = ModuleDefinition.ReadModule(Core.Location);
        var violations =
            from type in AllTypes(module)
            from method in type.Methods.Where(m => m.HasBody)
            from instruction in method.Body.Instructions
            let called = instruction.Operand as MethodReference
            where called is not null
            from forbidden in ForbiddenCalls
            where called.DeclaringType.FullName == forbidden.Type && called.Name == forbidden.Member
            select $"{Outermost(type).FullName}.{method.Name} folosește {forbidden.Type}.{forbidden.Member}; în schimb: {forbidden.Instead}";

        AssertNone(violations.Distinct(), "Nucleul nu citește singur ora sau mediul:");
    }

    [Fact]
    public void CoreLayersOnlyLookDown()
    {
        using var module = ModuleDefinition.ReadModule(Core.Location);
        var violations = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var type in AllTypes(module))
        {
            var from = LayerName(type);
            if (from is null)
            {
                continue; // tipurile generate de compilator, în afara Tms.*
            }
            if (!Layers.TryGetValue(from, out var fromLayer))
            {
                violations.Add($"Tms.{from} nu are strat (adaugă-l în Layers)");
                continue;
            }
            foreach (var used in References(type).Select(LayerName).OfType<string>().Where(to => to != from).Distinct())
            {
                if (!Layers.TryGetValue(used, out var toLayer) || toLayer >= fromLayer)
                {
                    violations.Add($"{Outermost(type).FullName}: Tms.{from} folosește Tms.{used}, dar {used} nu e sub {from}");
                }
            }
        }

        AssertNone(violations, "Straturile din Tms.Core (vezi Layers):");
    }

    private static bool IsStandardLibrary(string name) =>
        name is "System" or "netstandard" or "mscorlib" || name.StartsWith("System.", StringComparison.Ordinal);

    private static void AssertNone(IEnumerable<string> violations, string message)
    {
        var list = violations.ToList();
        if (list.Count > 0)
        {
            Assert.Fail(message + "\n" + string.Join("\n", list));
        }
    }

    private static IEnumerable<TypeDefinition> AllTypes(ModuleDefinition module) => module.Types.SelectMany(WithNested);

    private static IEnumerable<TypeDefinition> WithNested(TypeDefinition type) => [type, .. type.NestedTypes.SelectMany(WithNested)];

    private static TypeReference Outermost(TypeReference type)
    {
        while (type.DeclaringType is not null)
        {
            type = type.DeclaringType;
        }

        return type;
    }

    /// <summary>„Transport” pentru Tms.Transport.Carrier (și pentru tipurile din el); null în afara Tms.*.</summary>
    private static string? LayerName(TypeReference type) =>
        Outermost(type).Namespace.Split('.') is ["Tms", var name, ..] ? name : null;

    /// <summary>Toate tipurile pe care le folosește un tip: semnături, câmpuri și corpul metodelor.</summary>
    private static IEnumerable<TypeReference> References(TypeDefinition type)
    {
        IEnumerable<TypeReference?> direct =
        [
            type.BaseType,
            .. type.Interfaces.Select(i => i.InterfaceType),
            .. type.CustomAttributes.Select(a => a.AttributeType),
            .. type.Fields.Select(f => f.FieldType),
            .. type.Properties.Select(p => p.PropertyType),
            .. type.Methods.SelectMany(Signature),
            .. type.Methods.Where(m => m.HasBody).SelectMany(Body),
        ];

        return direct.SelectMany(Expand);
    }

    private static IEnumerable<TypeReference?> Signature(MethodReference method) =>
        [method.DeclaringType, method.ReturnType, .. method.Parameters.Select(p => p.ParameterType)];

    private static IEnumerable<TypeReference?> Body(MethodDefinition method) =>
    [
        .. method.Body.Variables.Select(v => v.VariableType),
        .. method.Body.Instructions.SelectMany(Operand),
    ];

    private static IEnumerable<TypeReference?> Operand(Instruction instruction) => instruction.Operand switch
    {
        TypeReference type => [type],
        GenericInstanceMethod method => [.. Signature(method), .. method.GenericArguments],
        MethodReference method => Signature(method),
        FieldReference field => [field.DeclaringType, field.FieldType],
        _ => [],
    };

    /// <summary>Tipurile din spatele unui tip compus: List&lt;Carrier&gt;, Carrier[], ref Carrier.</summary>
    private static IEnumerable<TypeReference> Expand(TypeReference? type) => type switch
    {
        null or GenericParameter => [],
        GenericInstanceType generic => [.. Expand(generic.ElementType), .. generic.GenericArguments.SelectMany(Expand)],
        TypeSpecification specification => Expand(specification.ElementType),
        _ => [type],
    };
}
