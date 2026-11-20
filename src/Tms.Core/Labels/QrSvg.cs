using System.Globalization;
using System.Text;
using QRCoder;

namespace Tms.Labels;

/// <summary>
/// Coduri QR ca SVG (vectorial, clar la print), cu corecție M și margine de un modul.
/// </summary>
/// <remarks>
/// Codul (matricea) îl face QRCoder; SVG-ul e scris exact ca de chillerlan/php-qrcode în
/// aplicația PHP: un singur path cu câte un pătrat pe modul negru, rând cu rând, câte 100 pe
/// linie. Așa foile arată la fel și se pot compara cu cele de dinainte.
/// </remarks>
public static class QrSvg
{
    /// <summary>Marginea albă din jurul codului, în module.</summary>
    private const int QuietZone = 1;

    /// <summary>QRCoder pune mereu o margine de 4 module în matrice.</summary>
    private const int QrCoderQuietZone = 4;

    public static string Render(string data)
    {
        // forceUtf8: tot textul într-un singur segment de octeți, ca la chillerlan. Altfel QRCoder
        // îl împarte în segmente (octeți, litere mari, cifre) și iese un cod mai mic, dar alt cod.
        using var code = QRCodeGenerator.GenerateQrCode(data, QRCodeGenerator.ECCLevel.M, forceUtf8: true);
        var trim = QrCoderQuietZone - QuietZone;
        var size = code.ModuleMatrix.Count - 2 * trim;

        var modules = new List<string>();
        for (var y = 0; y < size; y++)
        {
            var row = code.ModuleMatrix[y + trim];
            for (var x = 0; x < size; x++)
            {
                if (row[x + trim])
                {
                    modules.Add(string.Create(CultureInfo.InvariantCulture, $"M{x} {y} h1 v1 h-1Z"));
                }
            }
        }

        var svg = new StringBuilder()
            .Append(CultureInfo.InvariantCulture, $"<svg xmlns=\"http://www.w3.org/2000/svg\" class=\"qr-svg qrcode\" viewBox=\"0 0 {size} {size}\" preserveAspectRatio=\"xMidYMid\">\n")
            .Append("<path class=\"qr-data-dark dark qrcode\" fill=\"#000\" d=\"")
            .AppendJoin('\n', modules.Chunk(100).Select(line => string.Join(' ', line)))
            .Append("\"/>\n</svg>\n");

        return svg.ToString();
    }
}
