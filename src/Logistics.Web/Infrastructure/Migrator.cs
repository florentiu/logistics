using System.Runtime.ExceptionServices;
using System.Text;
using Dapper;
using DbUp;
using DbUp.Engine;
using Npgsql;

namespace Logistics.Web.Infrastructure;

/// <summary>
/// Schema bazei: rulează, în ordinea numelui, scripturile din <c>Infrastructure/Schema</c>
/// care nu au rulat încă. DbUp le ține minte în tabela <c>schemaversions</c>, după numele
/// fișierului (<c>0001_initial_schema.sql</c>), care nu depinde de numele proiectului sau al
/// assembly-ului. Fiecare script rulează în tranzacția lui. Un script deja rulat nu se mai
/// schimbă: o schimbare de schemă e un script nou.
/// </summary>
/// <remarks>
/// Se pornește cu <c>dotnet Logistics.Web.dll migrate</c>, la instalare și la fiecare versiune nouă.
/// Baza de date trebuie să existe. O bază care a rulat scripturi pe care aplicația nu le mai
/// are (o schemă mai veche, înlocuită) e refuzată, fără să se atingă ceva în ea.
/// </remarks>
public sealed class Migrator(string connectionString, ILogger<Migrator> logger)
{
    // resursele din assembly (Logistics.Web.csproj): Schema/0001_initial_schema.sql, …
    private const string Folder = "Schema/";

    public void Run()
    {
        var scripts = Scripts();
        RefuseUnknownScripts(scripts);

        var result = DeployChanges.To
            .PostgresqlDatabase(connectionString)
            .WithScripts(scripts)
            .WithTransactionPerScript()
            .LogTo(logger)
            .Build()
            .PerformUpgrade();

        if (!result.Successful)
        {
            ExceptionDispatchInfo.Throw(result.Error);
        }
    }

    /// <summary>Scripturile aplicației, în ordinea numelui, fiecare cu numele fișierului lui.</summary>
    internal static IReadOnlyList<SqlScript> Scripts()
    {
        var assembly = typeof(Migrator).Assembly;

        return
        [
            .. assembly.GetManifestResourceNames()
                .Where(resource => resource.StartsWith(Folder, StringComparison.Ordinal))
                .Order(StringComparer.Ordinal)
                .Select(resource =>
                {
                    using var reader = new StreamReader(assembly.GetManifestResourceStream(resource)!, Encoding.UTF8);

                    return new SqlScript(resource[Folder.Length..], reader.ReadToEnd());
                }),
        ];
    }

    private void RefuseUnknownScripts(IReadOnlyList<SqlScript> scripts)
    {
        using var connection = new NpgsqlConnection(connectionString);
        connection.Open();
        if (connection.ExecuteScalar<string>("SELECT to_regclass('public.schemaversions')::text") is null)
        {
            return; // o bază nouă
        }

        var known = scripts.Select(script => script.Name).ToHashSet(StringComparer.Ordinal);
        var unknown = connection.Query<string>("SELECT scriptname FROM schemaversions ORDER BY schemaversionsid").Where(name => !known.Contains(name)).ToList();
        if (unknown.Count > 0)
        {
            throw new InvalidOperationException(
                $"Baza are o schemă pe care aplicația nu o mai cunoaște (scripturile {string.Join(", ", unknown)}). Pune aplicația pe o bază nouă, goală, și rulează din nou migrate.");
        }
    }
}
