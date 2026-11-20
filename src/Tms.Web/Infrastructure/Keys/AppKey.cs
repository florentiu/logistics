using System.Security.Cryptography;

namespace Tms.Web.Infrastructure.Keys;

/// <summary>
/// Cheia aplicației (ca <c>APP_KEY</c> din Laravel): 32 de octeți, scriși
/// <c>base64:...</c>, în configurare (<c>Tms:AppKey</c>, sau variabila <c>Tms__AppKey</c>), nu
/// în bază. Cu ea sunt criptate cheile din <c>data_protection_keys</c>. Dacă se schimbă,
/// toată lumea iese din cont, iar secretele (cheile API) trebuie puse din nou, ca în Laravel.
/// </summary>
public sealed class AppKey
{
    public const string Setting = "Tms:AppKey";

    private const string Prefix = "base64:";

    private const int Length = 32;

    private AppKey(byte[] bytes) => Bytes = bytes;

    public ReadOnlyMemory<byte> Bytes { get; }

    /// <summary>O cheie nouă, întâmplătoare (comanda <c>key:generate</c>).</summary>
    public static string Generate() => Prefix + Convert.ToBase64String(RandomNumberGenerator.GetBytes(Length));

    public static AppKey Parse(string? value)
    {
        const string generate = "Generează una cu: dotnet Tms.Web.dll key:generate";
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException($"Lipsește cheia aplicației ({Setting}). {generate}");
        }

        byte[]? bytes = null;
        if (value.StartsWith(Prefix, StringComparison.Ordinal))
        {
            try
            {
                bytes = Convert.FromBase64String(value[Prefix.Length..]);
            }
            catch (FormatException)
            {
                bytes = null;
            }
        }

        return bytes is { Length: Length }
            ? new AppKey(bytes)
            : throw new InvalidOperationException($"Cheia aplicației ({Setting}) trebuie să fie „base64:” urmat de {Length} de octeți. {generate}");
    }
}
