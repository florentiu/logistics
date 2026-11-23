using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Logistics.Host.Tests.Support;

/// <summary>
/// Certificate pentru cheile Data Protection în teste (<c>Logistics:DataProtection:CertificatePath</c>):
/// făcute o dată pe rulare, ca fișiere <c>.pfx</c> cu parolă, cum le are o instalare.
/// </summary>
public static class TestCertificate
{
    public const string Password = "parola-certificatului-de-test";

    private static readonly Lazy<string> Installed = new(() => Create("logistics-test"));

    private static readonly Lazy<string> Other = new(() => Create("logistics-alt"));

    /// <summary>Certificatul instalării de test (același pentru toate instanțele aplicației).</summary>
    public static string Path => Installed.Value;

    /// <summary>Alt certificat: cu el, cheile făcute cu <see cref="Path"/> nu se pot citi.</summary>
    public static string OtherPath => Other.Value;

    private static string Create(string name)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest($"CN={name}", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));
        var file = System.IO.Path.Combine(Directory.CreateTempSubdirectory("logistics-cert-").FullName, $"{name}.pfx");
        File.WriteAllBytes(file, certificate.Export(X509ContentType.Pfx, Password));

        return file;
    }
}
