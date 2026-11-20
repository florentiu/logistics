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
        public IServiceCollection AddTmsDatabase()
        {
            services.AddSingleton(provider => NpgsqlDataSource.Create(ConnectionString(provider)));
            services.AddSingleton<Database>();
            services.AddSingleton(provider => new Migrator(ConnectionString(provider), provider.GetRequiredService<ILogger<Migrator>>()));
            services.AddSingleton<ISettingsRepository>(provider => new DbSettingsRepository(provider.GetRequiredService<Database>()));

            return services;
        }
    }

    // citit abia când e nevoie de bază, ca testele să-l poată schimba
    private static string ConnectionString(IServiceProvider provider) =>
        provider.GetRequiredService<IConfiguration>().GetConnectionString(ConnectionName)
        ?? throw new InvalidOperationException($"Lipsește șirul de conexiune la baza de date (ConnectionStrings:{ConnectionName}).");
}
