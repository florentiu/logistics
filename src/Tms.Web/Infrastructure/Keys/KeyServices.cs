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
        /// Cheia aplicației, cheile Data Protection (în bază, criptate cu ea) și secretele firmei.
        /// Cheia se citește abia când e nevoie de ea: comenzile (migrate, key:generate) merg și fără.
        /// </summary>
        public IServiceCollection AddTmsKeys()
        {
            services.AddSingleton(provider => AppKey.Parse(provider.GetRequiredService<IConfiguration>()[AppKey.Setting]));
            services.AddDataProtection().SetApplicationName("Tms");
            services.AddSingleton<IConfigureOptions<KeyManagementOptions>>(provider => new ConfigureOptions<KeyManagementOptions>(options =>
            {
                options.XmlRepository = new DbXmlRepository(provider.GetRequiredService<NpgsqlDataSource>());
                options.XmlEncryptor = new AppKeyXmlEncryptor(provider.GetRequiredService<AppKey>());
            }));
            services.AddSingleton<ISecrets, DbSecrets>();

            return services;
        }
    }
}
