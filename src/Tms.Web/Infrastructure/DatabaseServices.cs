using Npgsql;
using Tms.Settings;

namespace Tms.Web.Infrastructure;

public static class DatabaseServices
{
    /// <summary>Numele șirului de conexiune: <c>ConnectionStrings:Tms</c> (sau <c>ConnectionStrings__Tms</c>).</summary>
    public const string ConnectionName = "Tms";

    extension(IServiceCollection services)
    {
        /// <summary>
        /// Baza de date (un singur șir de conexiune: o instalare are o singură bază), migrările
        /// schemei și setările firmei. Repository-urile modulelor le înregistrează modulele.
        /// </summary>
        public IServiceCollection AddTmsDatabase(string connectionString)
        {
            services.AddSingleton(_ => NpgsqlDataSource.Create(connectionString));
            services.AddSingleton<Database>();
            services.AddSingleton(provider => new Migrator(connectionString, provider.GetRequiredService<ILogger<Migrator>>()));
            services.AddSingleton<ISettingsRepository>(provider => new DbSettingsRepository(provider.GetRequiredService<Database>()));

            return services;
        }
    }
}
