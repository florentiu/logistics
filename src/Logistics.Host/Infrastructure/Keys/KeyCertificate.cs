using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Logistics.Host.Infrastructure.Keys;

/// <summary>
/// Certificatul instalării (X.509, un fișier <c>.pfx</c> cu cheie RSA): cu el sunt criptate
/// cheile Data Protection înainte să ajungă în bază, deci o copie a bazei singură nu le poate
/// citi. Se dă în configurare: <c>Logistics:DataProtection:CertificatePath</c> și
/// <c>Logistics:DataProtection:CertificatePassword</c> (sau <c>Logistics__DataProtection__...</c>).
/// </summary>
/// <remarks>
/// Fără certificat pornește doar mediul Development, unde cheile stau necriptate în bază (Data
/// Protection scrie un avertisment). Cu alt certificat, cheile vechi nu se mai pot citi: toată
/// lumea iese din cont, iar secretele firmei trebuie puse din nou din Setări.
/// </remarks>
public static class KeyCertificate
{
    public const string PathSetting = "Logistics:DataProtection:CertificatePath";

    public const string PasswordSetting = "Logistics:DataProtection:CertificatePassword";

    /// <summary>Certificatul din configurare; null doar în Development, fără certificat.</summary>
    /// <exception cref="InvalidOperationException">Lipsește (în afara Development) sau nu se poate folosi.</exception>
    public static X509Certificate2? Load(IConfiguration configuration, IHostEnvironment environment)
    {
        var path = configuration[PathSetting];
        if (string.IsNullOrWhiteSpace(path))
        {
            return environment.IsDevelopment()
                ? null
                : throw new InvalidOperationException(
                    $"Lipsește certificatul cu care se criptează cheile aplicației ({PathSetting} și {PasswordSetting}). Vezi README, „Instalarea”.");
        }

        X509Certificate2 certificate;
        try
        {
            certificate = X509CertificateLoader.LoadPkcs12FromFile(path, configuration[PasswordSetting]);
        }
        catch (Exception exception) when (exception is CryptographicException or IOException or UnauthorizedAccessException)
        {
            throw new InvalidOperationException($"Certificatul {path} ({PathSetting}) nu se poate citi: {exception.Message}", exception);
        }

        using var key = certificate.GetRSAPrivateKey();

        return key is not null
            ? certificate
            : throw new InvalidOperationException($"Certificatul {path} ({PathSetting}) trebuie să aibă o cheie privată RSA.");
    }
}
