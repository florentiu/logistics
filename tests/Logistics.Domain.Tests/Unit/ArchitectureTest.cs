using Logistics.Domain.Shared;
using Mono.Cecil;

namespace Logistics.Tests.Unit;

/// <summary>
/// Regulile logicii (<c>Logistics.Domain</c>) pe care nu le verifică singur compilatorul. Că logica
/// nu vede web-ul sau baza o spun referințele proiectelor (Web → Infrastructure → Domain); aici se
/// verifică doar că nu le primește pe ascuns, prin pachete, și că ia ora și setările doar din ce
/// primește, ca planul unei zile să se poată calcula și testa la orice oră.
/// </summary>
/// <remarks>Se uită în codul compilat (cu Mono.Cecil), deci prinde și ce e în corpul metodelor.</remarks>
public sealed class ArchitectureTest
{
    /// <summary>Ce nu are voie logica să folosească: web-ul și baza de date.</summary>
    private static readonly string[] WebAndDatabase = ["Microsoft.AspNetCore.", "Npgsql", "Dapper", "Microsoft.EntityFrameworkCore", "dbup"];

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

    [Fact]
    public void LogicHasNoWebAndNoDatabase()
    {
        var referenced = typeof(Actor).Assembly.GetReferencedAssemblies().Select(a => a.Name ?? "");

        Assert.DoesNotContain(referenced, name => WebAndDatabase.Any(prefix => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public void LogicReadsTimeAndSettingsOnlyFromWhatItIsGiven()
    {
        using var module = ModuleDefinition.ReadModule(typeof(Actor).Assembly.Location);
        var violations = (
            from type in module.Types.SelectMany(WithNested)
            from method in type.Methods.Where(m => m.HasBody)
            from instruction in method.Body.Instructions
            let called = instruction.Operand as MethodReference
            where called is not null
            from forbidden in ForbiddenCalls
            where called.DeclaringType.FullName == forbidden.Type && called.Name == forbidden.Member
            select $"{Outermost(type).FullName}.{method.Name} folosește {forbidden.Type}.{forbidden.Member}; în schimb: {forbidden.Instead}").Distinct().ToList();

        Assert.True(violations.Count == 0, "Logica nu citește singură ora sau mediul:\n" + string.Join("\n", violations));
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
}
