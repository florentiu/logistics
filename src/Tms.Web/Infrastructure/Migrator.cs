using System.Runtime.ExceptionServices;
using System.Text;
using DbUp;

namespace Tms.Web.Infrastructure;

/// <summary>
/// Schema bazei: rulează, în ordinea numelui, scripturile din <c>Infrastructure/Schema</c>
/// care nu au rulat încă. DbUp le ține minte în tabela <c>schemaversions</c>. Fiecare script
/// rulează în tranzacția lui. Un script deja rulat nu se mai schimbă: o schimbare de schemă
/// e un script nou.
/// </summary>
/// <remarks>
/// Se pornește cu <c>dotnet Tms.Web.dll migrate</c>, la instalare și la fiecare versiune nouă
/// (ca <c>php artisan migrate</c>). Baza de date trebuie să existe.
/// </remarks>
public sealed class Migrator(string connectionString, ILogger<Migrator> logger)
{
    private const string Prefix = "Tms.Web.Schema.";

    public void Run()
    {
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
}
