using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.Options;
using Npgsql;
using Tms.Shared;

namespace Tms.Web.Infrastructure.Keys;

public static class KeyServices
{
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Cheile ASP.NET Data Protection (cu ele se protejează cookie-urile și secretele firmei):
        /// în bază (<see cref="DbXmlRepository"/>), aceleași pentru toate instanțele aplicației,
        /// criptate cu certificatul instalării (<see cref="KeyCertificate"/>). Secretele firmei
        /// (<see cref="DbSecrets"/>) se protejează cu ele.
        /// </summary>
        public IServiceCollection AddTmsKeys(IConfiguration configuration, IHostEnvironment environment)
        {
            var dataProtection = services.AddDataProtection().SetApplicationName("Tms");
            if (KeyCertificate.Load(configuration, environment) is { } certificate)
            {
                dataProtection.ProtectKeysWithCertificate(certificate).UnprotectKeysWithAnyCertificate(certificate);
            }
            services.AddSingleton<IConfigureOptions<KeyManagementOptions>>(provider => new ConfigureOptions<KeyManagementOptions>(options =>
                options.XmlRepository = new DbXmlRepository(provider.GetRequiredService<NpgsqlDataSource>())));
            services.AddSingleton<ISecrets, DbSecrets>();

            return services;
        }
    }
}
