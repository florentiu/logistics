using Logistics.Host.Modules;
using Mono.Cecil;

namespace Logistics.Host.Tests.Unit;

/// <summary>
/// Un modul (proiectul <c>src/Modules/Logistics.&lt;Nume&gt;</c>) folosește alt modul doar prin
/// <c>Domain/</c>-ul lui, nu prin paginile, controllerele sau repository-urile lui (<c>Http/</c>,
/// <c>Infrastructure/</c> ...). Așa un modul se poate opri fără să strice altul, iar ce oferă un
/// modul celorlalte e într-un singur loc. Ce module poate folosi un modul spune .csproj-ul lui
/// (compilatorul nu lasă cercuri); aici se verifică prin ce. Pe codul compilat, cu tot ce
/// folosește fiecare clasă (și metodele lor).
/// </summary>
public sealed class ModuleArchitectureTest
{
    /// <summary>Assembly-urile modulelor instalate, fără gazdă (unde e modulul platform).</summary>
    private static readonly string[] Modules =
    [
        .. InstalledModules.All()
            .Select(module => module.GetType().Assembly)
            .Where(assembly => assembly != typeof(InstalledModules).Assembly)
            .Select(assembly => assembly.GetName().Name!)
            .Distinct()
            .Order(StringComparer.Ordinal),
    ];

    [Fact]
    public void ModulesUseEachOtherOnlyThroughTheirDomain()
    {
        List<string> violations = [];
        foreach (var own in Modules)
        {
            using var assembly = Read(own);
            foreach (var type in assembly.MainModule.Types.SelectMany(All))
            {
                var outside = Used(type)
                    .Where(used => ModuleOf(used) is { } other && other != own && !Outermost(used).Namespace.StartsWith(other + ".Domain", StringComparison.Ordinal))
                    .Select(used => Outermost(used).FullName)
                    .Distinct();
                foreach (var used in outside)
                {
                    violations.Add($"{type.FullName} (modulul {own}) folosește {used}, care nu e în Domain/");
                }
            }
        }

        Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations.Distinct()));
    }

    [Fact]
    public void TheCheckSeesWhatAClassUses()
    {
        // lista modulelor (în gazdă) le creează pe toate: referințele din corpul metodelor se văd
        using var host = AssemblyDefinition.ReadAssembly(typeof(InstalledModules).Assembly.Location);
        var installed = host.MainModule.Types.Single(t => t.Name == nameof(InstalledModules));

        Assert.Equal(
            ["Logistics.Fleet", "Logistics.History", "Logistics.Inbound", "Logistics.Labels", "Logistics.Loading", "Logistics.Orders", "Logistics.Planning", "Logistics.Shipping", "Logistics.Warehouse"],
            Used(installed).Select(ModuleOf).OfType<string>().Distinct().Order(StringComparer.Ordinal));
        Assert.Equal(Modules, Used(installed).Select(ModuleOf).OfType<string>().Distinct().Order(StringComparer.Ordinal));
    }

    private static AssemblyDefinition Read(string name) => AssemblyDefinition.ReadAssembly(Path.Combine(AppContext.BaseDirectory, name + ".dll"));

    // modulul unui tip (numele assembly-ului lui): Logistics.Orders.Http.X → Logistics.Orders; în afara modulelor → null
    private static string? ModuleOf(TypeReference type)
    {
        var assembly = type.Scope switch
        {
            AssemblyNameReference reference => reference.Name,
            ModuleDefinition module => module.Assembly.Name.Name,
            _ => null,
        };

        return assembly is not null && Modules.Contains(assembly) ? assembly : null;
    }

    private static TypeReference Outermost(TypeReference type)
    {
        while (type.DeclaringType is not null)
        {
            type = type.DeclaringType;
        }

        return type;
    }

    private static IEnumerable<TypeDefinition> All(TypeDefinition type) => type.NestedTypes.SelectMany(All).Prepend(type);

    // tot ce numește un tip, și din tipurile generice (List<X> → List, X) și tablouri (X[] → X)
    private static IEnumerable<TypeReference> Used(TypeDefinition type) => Named(type).SelectMany(Expand);

    private static IEnumerable<TypeReference> Expand(TypeReference type) => type switch
    {
        GenericInstanceType generic => generic.GenericArguments.SelectMany(Expand).Concat(Expand(generic.ElementType)),
        TypeSpecification specification => Expand(specification.ElementType),
        _ => [type],
    };

    // moștenirea, câmpurile, metodele (semnătura și corpul), atributele
    private static IEnumerable<TypeReference> Named(TypeDefinition type)
    {
        if (type.BaseType is not null)
        {
            yield return type.BaseType;
        }
        foreach (var contract in type.Interfaces)
        {
            yield return contract.InterfaceType;
        }
        foreach (var attribute in type.CustomAttributes)
        {
            yield return attribute.AttributeType;
        }
        foreach (var field in type.Fields)
        {
            yield return field.FieldType;
        }
        foreach (var method in type.Methods)
        {
            yield return method.ReturnType;
            foreach (var parameter in method.Parameters)
            {
                yield return parameter.ParameterType;
            }
            foreach (var attribute in method.CustomAttributes)
            {
                yield return attribute.AttributeType;
            }
            if (!method.HasBody)
            {
                continue;
            }
            foreach (var variable in method.Body.Variables)
            {
                yield return variable.VariableType;
            }
            foreach (var instruction in method.Body.Instructions)
            {
                switch (instruction.Operand)
                {
                    case TypeReference used:
                        yield return used;
                        break;
                    case MemberReference member when member.DeclaringType is not null:
                        yield return member.DeclaringType;
                        break;
                }
            }
        }
    }
}
