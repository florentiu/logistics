using System.Runtime.ExceptionServices;
using System.Text;
using Dapper;
using DbUp;
using Npgsql;

namespace Tms.Web.Infrastructure;

/// <summary>
/// Schema bazei: rulează, în ordinea numelui, scripturile din <c>Infrastructure/Schema</c>
/// care nu au rulat încă. DbUp le ține minte în tabela <c>schemaversions</c>. Fiecare script
/// rulează în tranzacția lui. Un script deja rulat nu se mai schimbă: o schimbare de schemă
/// e un script nou.
/// </summary>
/// <remarks>
/// Se pornește cu <c>dotnet Tms.Web.dll migrate</c>, la instalare și la fiecare versiune nouă.
/// Baza de date trebuie să existe. O bază care a rulat scripturi pe care aplicația nu le mai
/// are (o schemă mai veche, înlocuită) e refuzată, fără să se atingă ceva în ea.
/// </remarks>
public sealed class Migrator(string connectionString, ILogger<Migrator> logger)
{
    private const string Prefix = "Tms.Web.Schema.";

    public void Run()
    {
        RefuseUnknownScripts();

        var result = DeployChanges.To
            .PostgresqlDatabase(connectionString)
            .WithScriptsEmbeddedInAssembly(typeof(Migrator).Assembly, name => name.StartsWith(Prefix, StringComparison.Ordinal), Encoding.UTF8)
            .WithTransactionPerScript()
            .LogTo(logger)
            .Build()
            .PerformUpgrade();

        if (!result.Successful)
        {
            ExceptionDispatchInfo.Throw(result.Error);
        }
    }

    private void RefuseUnknownScripts()
    {
        using var connection = new NpgsqlConnection(connectionString);
        connection.Open();
        if (connection.ExecuteScalar<string>("SELECT to_regclass('public.schemaversions')::text") is null)
        {
            return; // o bază nouă
        }

        var known = typeof(Migrator).Assembly.GetManifestResourceNames().Where(name => name.StartsWith(Prefix, StringComparison.Ordinal)).ToHashSet();
        var unknown = connection.Query<string>("SELECT scriptname FROM schemaversions ORDER BY schemaversionsid").Where(name => !known.Contains(name)).ToList();
        if (unknown.Count > 0)
        {
            throw new InvalidOperationException(
                $"Baza are o schemă pe care aplicația nu o mai cunoaște (scripturile {string.Join(", ", unknown)}). Pune aplicația pe o bază nouă, goală, și rulează din nou migrate.");
        }
    }
}
