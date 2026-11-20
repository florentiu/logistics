using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.XmlEncryption;

namespace Tms.Web.Infrastructure.Keys;

/// <summary>
/// Cheile Data Protection, criptate cu cheia aplicației (AES-256-GCM) înainte să ajungă în
/// bază. Cu altă cheie a aplicației nu se mai pot citi: Data Protection face atunci o cheie
/// nouă, iar ce era criptat cu cele vechi (cookie-uri, secrete) nu mai e bun.
/// </summary>
public sealed class AppKeyXmlEncryptor(AppKey key) : IXmlEncryptor
{
    private const int NonceSize = 12;
    private const int TagSize = 16;

    public EncryptedXmlInfo Encrypt(XElement plaintextElement)
    {
        var plain = Encoding.UTF8.GetBytes(plaintextElement.ToString(SaveOptions.DisableFormatting));
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var tag = new byte[TagSize];
        var cipher = new byte[plain.Length];
        using (var aes = new AesGcm(key.Bytes.Span, TagSize))
        {
            aes.Encrypt(nonce, plain, cipher, tag);
        }

        var element = new XElement(
            "encryptedKey",
            new XComment(" criptată cu cheia aplicației (Tms:AppKey) "),
            new XElement("value", Convert.ToBase64String([.. nonce, .. tag, .. cipher])));

        return new EncryptedXmlInfo(element, typeof(AppKeyXmlDecryptor));
    }

    internal static XElement Decrypt(AppKey key, XElement encryptedElement)
    {
        var data = Convert.FromBase64String((string?)encryptedElement.Element("value") ?? "");
        if (data.Length < NonceSize + TagSize)
        {
            throw new CryptographicException("Cheia criptată e incompletă.");
        }
        var plain = new byte[data.Length - NonceSize - TagSize];
        using (var aes = new AesGcm(key.Bytes.Span, TagSize))
        {
            aes.Decrypt(data.AsSpan(0, NonceSize), data.AsSpan(NonceSize + TagSize), data.AsSpan(NonceSize, TagSize), plain);
        }

        return XElement.Parse(Encoding.UTF8.GetString(plain));
    }
}

/// <summary>Citirea cheilor criptate de <see cref="AppKeyXmlEncryptor"/> (Data Protection o creează singur).</summary>
public sealed class AppKeyXmlDecryptor(IServiceProvider services) : IXmlDecryptor
{
    public XElement Decrypt(XElement encryptedElement) =>
        AppKeyXmlEncryptor.Decrypt(services.GetRequiredService<AppKey>(), encryptedElement);
}
