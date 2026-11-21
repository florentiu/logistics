using System.Xml.Linq;
using Logistics.Shared;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.XmlEncryption;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Logistics.Web.Infrastructure.Keys;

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
        /// <param name="configuration">Unde e certificatul.</param>
        /// <param name="environment">Fără certificat pornește doar Development.</param>
        /// <param name="command">
        /// O comandă din terminal: pornește și fără certificat (<c>migrate</c>, <c>users create</c>
        /// nu folosesc cheile), dar folosirea cheilor e refuzată cu același motiv, fără să se scrie
        /// vreo cheie necriptată. Aplicația web nu pornește fără el.
        /// </param>
        /// <exception cref="InvalidOperationException">Aplicația web, fără certificat (în afara Development).</exception>
        public IServiceCollection AddKeys(IConfiguration configuration, IHostEnvironment environment, bool command = false)
        {
            var dataProtection = services.AddDataProtection().SetApplicationName("Logistics");
            try
            {
                if (KeyCertificate.Load(configuration, environment) is { } certificate)
                {
                    dataProtection.ProtectKeysWithCertificate(certificate).UnprotectKeysWithAnyCertificate(certificate);
                }
            }
            catch (InvalidOperationException missing) when (command)
            {
                services.AddSingleton<IConfigureOptions<KeyManagementOptions>>(new ConfigureOptions<KeyManagementOptions>(options =>
                    options.XmlEncryptor = new MissingCertificate(missing.Message)));
            }
            services.AddSingleton<IConfigureOptions<KeyManagementOptions>>(provider => new ConfigureOptions<KeyManagementOptions>(options =>
                options.XmlRepository = new DbXmlRepository(provider.GetRequiredService<NpgsqlDataSource>())));
            services.AddSingleton<ISecrets, DbSecrets>();

            return services;
        }
    }
}

/// <summary>Criptarea cheilor într-o comandă pornită fără certificat: refuzată, cu motivul (cheile nu se scriu necriptate).</summary>
internal sealed class MissingCertificate(string reason) : IXmlEncryptor
{
    public EncryptedXmlInfo Encrypt(XElement plaintextElement) => throw new InvalidOperationException(reason);
}
