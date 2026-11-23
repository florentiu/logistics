using Logistics.Tests.Support;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace Logistics.Tests.Unit;

/// <summary>
/// Regula proiectului: logica nu depinde de niciun framework. Logica e Kernel și folderul
/// <c>Domain/</c> din fiecare modul (<c>src/Modules/Logistics.&lt;Nume&gt;</c>). Tot ce ține de
/// aplicație (bază de date, HTTP, configurare, sesiune) stă alături, în același modul
/// (<c>Http/</c>, <c>Infrastructure/</c> ...), în Platform sau în gazdă, și ajunge în logică prin
/// interfețe. Așa logica se poate testa în memorie.
/// </summary>
/// <remarks>
/// Se uită în codul compilat (cu Mono.Cecil), deci prinde și ce e în corpul metodelor. Că modulele
/// nu depind unul de altul în cerc o spune compilatorul: un proiect nu poate avea referințe în cerc.
/// </remarks>
public sealed class ArchitectureTest
{
    private const string Kernel = "Logistics.Kernel";

    /// <summary>Biblioteci independente de framework pe care logica le poate folosi.</summary>
    private static readonly string[] IndependentLibraries =
    [
        "FluentValidation", // validarea formularelor
        "QRCoder", // codurile QR de pe foile coletelor
    ];

    /// <summary>Ce nu se citește direct în logică și de unde vine în schimb.</summary>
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

    /// <summary>Modulele: câte un proiect în <c>src/Modules</c>.</summary>
    private static readonly string[] Modules =
        [.. Directory.GetDirectories(Path.Combine(Repository.Root, "src", "Modules"), "Logistics.*").Select(Path.GetFileName).OfType<string>().Order()];

    [Fact]
    public void TheChecksSeeKernelAndEveryModule()
    {
        Assert.NotEmpty(Modules);
        foreach (var name in Modules.Prepend(Kernel))
        {
            using var assembly = Read(name);
            Assert.True(LogicTypes(assembly).Any(), $"{name}: nicio clasă în logică (Domain/), deci nimic de verificat.");
        }
    }

    [Fact]
    public void LogicDoesNotDependOnAnyFramework()
    {
        var violations = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var name in Modules.Prepend(Kernel))
        {
            using var assembly = Read(name);
            foreach (var type in LogicTypes(assembly))
            {
                foreach (var used in References(type).Where(used => !IsAllowed(used, assembly)))
                {
                    violations.Add($"{Outermost(type).FullName} folosește {Outermost(used).FullName} ({AssemblyOf(used)}): {Instead(used)}");
                }
            }
        }

        AssertNone(violations, "Logica (Kernel și Domain/ din module) trebuie să fie independentă de framework:");
    }

    [Fact]
    public void LogicReadsTimeAndSettingsOnlyFromWhatItIsGiven()
    {
        var violations = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var name in Modules.Prepend(Kernel))
        {
            using var assembly = Read(name);
            var found =
                from type in LogicTypes(assembly)
                from method in type.Methods.Where(m => m.HasBody)
                from instruction in method.Body.Instructions
                let called = instruction.Operand as MethodReference
                where called is not null
                from forbidden in ForbiddenCalls
                where called.DeclaringType.FullName == forbidden.Type && called.Name == forbidden.Member
                select $"{Outermost(type).FullName}.{method.Name} folosește {forbidden.Type}.{forbidden.Member}; în schimb: {forbidden.Instead}";
            violations.UnionWith(found);
        }

        AssertNone(violations, "Logica nu citește singură ora sau mediul:");
    }

    private static AssemblyDefinition Read(string name)
    {
        var path = Path.Combine(AppContext.BaseDirectory, name + ".dll");
        Assert.True(File.Exists(path), $"{name}.dll lipsește din testele logicii: adaugă proiectul în tests/Logistics.Testing/Logistics.Testing.csproj.");

        return AssemblyDefinition.ReadAssembly(path);
    }

    /// <summary>Kernel întreg; dintr-un modul, ce e în <c>Logistics.&lt;Nume&gt;.Domain</c>.</summary>
    private static IEnumerable<TypeDefinition> LogicTypes(AssemblyDefinition assembly) =>
        assembly.MainModule.Types.SelectMany(WithNested).Where(type => IsLogic(Outermost(type), assembly.Name.Name));

    private static bool IsLogic(TypeReference type, string assembly) =>
        assembly == Kernel
            ? type.Namespace == Kernel || type.Namespace.StartsWith(Kernel + ".", StringComparison.Ordinal)
            : type.Namespace == assembly + ".Domain" || type.Namespace.StartsWith(assembly + ".Domain.", StringComparison.Ordinal);

    // biblioteca standard, cele independente, Kernel și logica oricărui modul (a lui sau a celor de care depinde)
    private static bool IsAllowed(TypeReference used, AssemblyDefinition from)
    {
        var assembly = AssemblyOf(used);
        if (IsStandardLibrary(assembly) || IndependentLibraries.Contains(assembly))
        {
            return true;
        }
        var outermost = Outermost(used);
        if (assembly == from.Name.Name && !outermost.Namespace.StartsWith("Logistics", StringComparison.Ordinal))
        {
            return true; // ce pune compilatorul în assembly (<PrivateImplementationDetails>, atributele lui)
        }

        return (assembly == Kernel || Modules.Contains(assembly)) && IsLogic(outermost, assembly);
    }

    private static string Instead(TypeReference used)
    {
        var assembly = AssemblyOf(used);

        return assembly.StartsWith("Logistics.", StringComparison.Ordinal)
            ? "din logică se folosește doar Kernel și Domain/ al modulelor; restul ajunge printr-o interfață din Domain/"
            : "o bibliotecă din afara .NET; dacă e independentă de framework, adaug-o în IndependentLibraries";
    }

    private static string AssemblyOf(TypeReference type) => type.Scope switch
    {
        AssemblyNameReference reference => reference.Name,
        ModuleDefinition module => module.Assembly.Name.Name,
        var scope => scope.Name,
    };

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

    private static IEnumerable<TypeDefinition> WithNested(TypeDefinition type) => [type, .. type.NestedTypes.SelectMany(WithNested)];

    private static TypeReference Outermost(TypeReference type)
    {
        while (type.DeclaringType is not null)
        {
            type = type.DeclaringType;
        }

        return type;
    }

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
