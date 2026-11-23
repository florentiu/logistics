using Logistics.Tests.Support;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace Logistics.Host.Tests.Unit;

/// <summary>
/// Cele trei părți ale unui modul (<c>src/Modules/Logistics.&lt;Nume&gt;</c>) și ce poate folosi
/// fiecare. ASP.NET și .NET ne ajută peste tot; granițele sunt doar între părți:
/// <list type="bullet">
/// <item><b>logica</b> (Kernel și <c>Domain/</c>): .NET și <c>Microsoft.Extensions.*</c> (DI, logging,
/// options, configurare), dar nu web-ul (ASP.NET MVC, HTTP) și nici baza (Npgsql, Dapper, EF Core);</item>
/// <item><b>infrastructura</b> (<c>Infrastructure/</c>): logica și baza, dar nu web-ul;</item>
/// <item><b>web-ul</b> (<c>Http/</c>, <c>Search/</c>, <c>Attention/</c>, view-urile): logica și tot
/// ASP.NET, dar nu infrastructura și nici baza; ce citește din bază îi vine printr-o interfață din
/// <c>Domain/</c>.</item>
/// </list>
/// Clasa modulului (<c>&lt;Nume&gt;Module</c>, legăturile din DI) le leagă pe toate. Platform e
/// cadrul: nu se verifică, dar <c>Platform.Data</c> (baza) e infrastructură, iar restul e web.
/// </summary>
/// <remarks>
/// Se uită în codul compilat (cu Mono.Cecil), deci prinde și ce e în corpul metodelor. Că un modul
/// folosește alt modul doar prin <c>Domain/</c> verifică <see cref="ModuleArchitectureTest"/>.
/// </remarks>
public sealed class ArchitectureTest
{
    private const string Kernel = "Logistics.Kernel";
    private const string Platform = "Logistics.Platform";

    /// <summary>Bibliotecile din afara .NET pe care le poate folosi logica.</summary>
    private static readonly string[] LogicLibraries =
    [
        "FluentValidation", // validarea formularelor
        "QRCoder", // codurile QR de pe foile coletelor
    ];

    /// <summary>Bibliotecile bazei de date: doar infrastructura le folosește.</summary>
    private static readonly string[] DatabaseLibraries = ["Npgsql", "Dapper", "Microsoft.EntityFrameworkCore", "dbup"];

    /// <summary>Ce nu se citește direct în logică și de unde vine în schimb.</summary>
    private static readonly (string Type, string Member, string Instead)[] ForbiddenCalls =
    [
        ("System.DateTime", "get_Now", "ceasul primit (TimeProvider)"),
        ("System.DateTime", "get_UtcNow", "ceasul primit (TimeProvider)"),
        ("System.DateTime", "get_Today", "ceasul primit (TimeProvider)"),
        ("System.DateTimeOffset", "get_Now", "ceasul primit (TimeProvider)"),
        ("System.DateTimeOffset", "get_UtcNow", "ceasul primit (TimeProvider)"),
        ("System.TimeProvider", "get_System", "ceasul primit (TimeProvider)"),
        ("System.Environment", "GetEnvironmentVariable", "configurarea primită (IOptions, IConfiguration)"),
        ("System.Environment", "GetEnvironmentVariables", "configurarea primită (IOptions, IConfiguration)"),
    ];

    /// <summary>Modulele: câte un proiect în <c>src/Modules</c>.</summary>
    private static readonly string[] Modules =
        [.. Directory.GetDirectories(Path.Combine(Repository.Root, "src", "Modules"), "Logistics.*").Select(Path.GetFileName).OfType<string>().Order(StringComparer.Ordinal)];

    private enum Part
    {
        Logic,
        Infrastructure,
        Web,
        Composition,
    }

    /// <summary>Ce poate folosi un tip, după ce e.</summary>
    private enum Used
    {
        Standard,          // biblioteca standard .NET
        Extensions,        // Microsoft.Extensions.*: DI, logging, options, configurare, hosting
        LogicLibrary,      // LogicLibraries
        OtherLibrary,      // alte biblioteci
        WebFramework,      // Microsoft.AspNetCore.*
        DatabaseLibrary,   // DatabaseLibraries
        Logic,
        Infrastructure,
        Web,
        Composition,
        EnabledModules,    // ce module are firma (Platform), de știut și în infrastructură
    }

    private static readonly Dictionary<Part, Used[]> Allowed = new()
    {
        [Part.Logic] = [Used.Standard, Used.Extensions, Used.LogicLibrary, Used.Logic],
        [Part.Infrastructure] = [Used.Standard, Used.Extensions, Used.LogicLibrary, Used.OtherLibrary, Used.DatabaseLibrary, Used.Logic, Used.Infrastructure, Used.EnabledModules],
        [Part.Web] = [Used.Standard, Used.Extensions, Used.LogicLibrary, Used.OtherLibrary, Used.WebFramework, Used.Logic, Used.Web, Used.EnabledModules],
    };

    [Fact]
    public void TheChecksSeeEveryPartOfEveryModule()
    {
        using var kernel = Read(Kernel);
        Assert.True(Checked(kernel).Any(), "Kernel: nimic de verificat.");
        foreach (var name in Modules)
        {
            using var assembly = Read(name);
            var parts = Checked(assembly).Select(t => t.Part).ToHashSet();
            Assert.True(parts.Contains(Part.Logic), $"{name}: nicio clasă în Domain/, deci nimic de verificat.");
        }

        // view-urile (compilate în AspNetCoreGeneratedDocument) sunt web
        using var orders = Read("Logistics.Orders");
        Assert.Contains(Checked(orders), t => t.Part == Part.Web && t.Type.Namespace == "AspNetCoreGeneratedDocument");
    }

    [Fact]
    public void EveryFolderOfAModuleIsAPart()
    {
        var unknown = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var name in Modules)
        {
            using var assembly = Read(name);
            foreach (var type in assembly.MainModule.Types.Where(t => t.Namespace.StartsWith("Logistics.", StringComparison.Ordinal)))
            {
                if (PartOf(type, name) is null)
                {
                    unknown.Add($"{type.Namespace} (de exemplu {type.Name}): adaug-o în PartOf ca logică, infrastructură sau web");
                }
            }
        }

        AssertNone(unknown, "Foldere de modul care nu sunt nicio parte:");
    }

    [Fact]
    public void EachPartUsesOnlyWhatItMay()
    {
        var violations = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var name in Modules.Prepend(Kernel))
        {
            using var assembly = Read(name);
            foreach (var (type, part) in Checked(assembly).Where(t => t.Part != Part.Composition))
            {
                foreach (var used in References(type))
                {
                    var kind = Classify(used);
                    if (!Allowed[part].Contains(kind))
                    {
                        violations.Add($"{Outermost(type).FullName} ({Name(part)}) folosește {Outermost(used).FullName} ({Describe(kind, used)})");
                    }
                }
            }
        }

        AssertNone(violations, "Părțile modulelor (vezi ArchitectureTest): logica fără web și fără bază, infrastructura fără web, web-ul fără infrastructură și fără bază.");
    }

    [Fact]
    public void LogicReadsTimeAndSettingsOnlyFromWhatItIsGiven()
    {
        var violations = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var name in Modules.Prepend(Kernel))
        {
            using var assembly = Read(name);
            var found =
                from t in Checked(assembly).Where(t => t.Part == Part.Logic)
                from method in t.Type.Methods.Where(m => m.HasBody)
                from instruction in method.Body.Instructions
                let called = instruction.Operand as MethodReference
                where called is not null
                from forbidden in ForbiddenCalls
                where called.DeclaringType.FullName == forbidden.Type && called.Name == forbidden.Member
                select $"{Outermost(t.Type).FullName}.{method.Name} folosește {forbidden.Type}.{forbidden.Member}; în schimb: {forbidden.Instead}";
            violations.UnionWith(found);
        }

        AssertNone(violations, "Logica nu citește singură ora sau mediul:");
    }

    private static AssemblyDefinition Read(string name)
    {
        var path = Path.Combine(AppContext.BaseDirectory, name + ".dll");
        Assert.True(File.Exists(path), $"{name}.dll lipsește din testele aplicației: adaugă proiectul în src/Logistics.Host/Logistics.Host.csproj.");

        return AssemblyDefinition.ReadAssembly(path);
    }

    /// <summary>Tipurile verificate dintr-un assembly (cu cele din ele), cu partea lor.</summary>
    private static IEnumerable<(TypeDefinition Type, Part Part)> Checked(AssemblyDefinition assembly) =>
        from type in assembly.MainModule.Types.SelectMany(WithNested)
        let part = PartOf(Outermost(type), assembly.Name.Name)
        where part is not null
        select (type, part.Value);

    /// <summary>
    /// Partea unui tip după assembly și namespace; null pentru ce pune compilatorul (fără
    /// namespace <c>Logistics.</c>) și pentru un folder necunoscut (<see cref="EveryFolderOfAModuleIsAPart"/>).
    /// </summary>
    private static Part? PartOf(TypeReference type, string assembly)
    {
        var ns = type.Namespace;
        if (assembly == Kernel)
        {
            return Within(ns, Kernel) ? Part.Logic : null;
        }
        if (!Modules.Contains(assembly))
        {
            return null;
        }
        if (ns == "AspNetCoreGeneratedDocument")
        {
            return Part.Web; // view-urile
        }
        if (ns == assembly)
        {
            return Part.Composition; // <Nume>Module
        }

        return ns.StartsWith(assembly + ".", StringComparison.Ordinal) ? ns[(assembly.Length + 1)..].Split('.')[0] switch
        {
            "Domain" => Part.Logic,
            "Infrastructure" => Part.Infrastructure,
            "Http" or "Search" or "Attention" => Part.Web,
            _ => null,
        } : null;
    }

    private static Used Classify(TypeReference used)
    {
        var assembly = AssemblyOf(used);
        var outermost = Outermost(used);
        if (IsStandardLibrary(assembly))
        {
            return Used.Standard;
        }
        if (assembly.StartsWith("Microsoft.Extensions.", StringComparison.Ordinal))
        {
            return Used.Extensions;
        }
        if (assembly.StartsWith("Microsoft.AspNetCore.", StringComparison.Ordinal))
        {
            return Used.WebFramework;
        }
        if (LogicLibraries.Contains(assembly))
        {
            return Used.LogicLibrary;
        }
        if (DatabaseLibraries.Any(library => assembly.StartsWith(library, StringComparison.OrdinalIgnoreCase)))
        {
            return Used.DatabaseLibrary;
        }
        if (assembly == Platform)
        {
            return outermost.FullName == "Logistics.Platform.Modules.EnabledModules" ? Used.EnabledModules
                : Within(outermost.Namespace, Platform + ".Data") ? Used.Infrastructure
                : Used.Web;
        }
        if (assembly == Kernel || Modules.Contains(assembly))
        {
            return PartOf(outermost, assembly) switch
            {
                Part.Logic => Used.Logic,
                Part.Infrastructure => Used.Infrastructure,
                Part.Web => Used.Web,
                Part.Composition => Used.Composition,
                _ => Used.Standard, // ce pune compilatorul în assembly (un folder necunoscut îl prinde EveryFolderOfAModuleIsAPart)
            };
        }

        return Used.OtherLibrary;
    }

    private static string Name(Part part) => part switch
    {
        Part.Logic => "logica",
        Part.Infrastructure => "infrastructura",
        Part.Web => "web",
        _ => "legăturile modulului",
    };

    private static string Describe(Used kind, TypeReference used) => kind switch
    {
        Used.WebFramework => "ASP.NET web",
        Used.DatabaseLibrary => "biblioteca bazei de date",
        Used.Infrastructure => "infrastructură",
        Used.Web => "web",
        Used.Composition => "clasa modulului",
        Used.EnabledModules => "modulele firmei",
        Used.OtherLibrary => $"{AssemblyOf(used)}: dacă e potrivită pentru logică, adaug-o în LogicLibraries",
        _ => kind.ToString(),
    };

    private static bool Within(string ns, string root) => ns == root || ns.StartsWith(root + ".", StringComparison.Ordinal);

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
