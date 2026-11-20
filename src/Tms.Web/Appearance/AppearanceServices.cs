using Tms.Web.Infrastructure;

namespace Tms.Web.Appearance;

public static class AppearanceServices
{
    extension(IServiceCollection services)
    {
        /// <summary>Aspectul firmei: o dată pe cerere (îl citesc paginile, meniul și API-ul).</summary>
        public IServiceCollection AddTmsAppearance() =>
            services.AddScoped(provider => new CompanyAppearance(new DbSettingsRepository(provider.GetRequiredService<Database>(), CompanyAppearance.Row)));
    }
}
