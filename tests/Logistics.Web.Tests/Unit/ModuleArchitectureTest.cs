using Logistics.Web.Modules;
using Mono.Cecil;

namespace Logistics.Web.Tests.Unit;

/// <summary>
/// Modulele (<c>Logistics.Web.Modules.&lt;Nume&gt;</c>) nu se folosesc între ele direct: fiecare
/// vorbește cu celelalte doar prin nucleu (Logistics.Core) și prin cadrul de module
/// (<c>Logistics.Web.Modules</c>: Module, MenuItem, Area ...). Așa un modul se poate opri fără să
/// strice altul. Se verifică pe codul compilat, cu tot ce folosește fiecare clasă (și metodele lor).
/// </summary>
public sealed class ModuleArchitectureTest
{
    private const string Root = "Logistics.Web.Modules.";

    [Fact]
    public void ModulesDoNotUseEachOther()
    {
        using var assembly = AssemblyDefinition.ReadAssembly(typeof(Module).Assembly.Location);
        List<string> violations = [];

        foreach (var type in assembly.MainModule.Types.SelectMany(All))
        {
            if (ModuleOf(type) is not { } own)
            {
                continue;
            }
            foreach (var used in Used(type).Select(ModuleOf).OfType<string>().Where(m => m != own).Distinct())
            {
                violations.Add($"{type.FullName} (modulul {own}) folosește modulul {used}");
            }
        }

        Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations.Distinct()));
    }

    [Fact]
    public void TheCheckSeesWhatAClassUses()
    {
        // lista modulelor (cadrul) le creează pe toate: referințele din corpul metodelor se văd
        using var assembly = AssemblyDefinition.ReadAssembly(typeof(Module).Assembly.Location);
        var installed = assembly.MainModule.Types.Single(t => t.Name == nameof(InstalledModules));

        Assert.Equal(["Fleet", "History", "Inbound", "Labels", "Loading", "Orders", "Planning", "Platform", "Shipping", "Warehouse"], Used(installed).Select(ModuleOf).OfType<string>().Distinct().Order());
    }

    // modulul unui tip: Logistics.Web.Modules.Orders.Http.X → Orders; cadrul (Logistics.Web.Modules.X) și restul → null
    private static string? ModuleOf(TypeReference type)
    {
        while (type.DeclaringType is not null)
        {
            type = type.DeclaringType;
        }
        if (!type.Namespace.StartsWith(Root, StringComparison.Ordinal))
        {
            return null;
        }

        return type.Namespace[Root.Length..].Split('.')[0];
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
