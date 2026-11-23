using QRCoder;

namespace Logistics.Domain.Labels;

/// <summary>
/// Codurile QR de pe foi, ca SVG (vectorial, clar la orice imprimantă), făcute de QRCoder:
/// corecție M (se citește și cu o pată sau o îndoitură), marginea albă standard de 4 module,
/// mărimea dată de pagină (<c>viewBox</c>).
/// </summary>
public static class QrSvg
{
    public static string Render(string data)
    {
        using var code = QRCodeGenerator.GenerateQrCode(data, QRCodeGenerator.ECCLevel.M);
        using var svg = new SvgQRCode(code);

        return svg.GetGraphic(1, "#000000", "#ffffff", drawQuietZones: true, SvgQRCode.SizingMode.ViewBoxAttribute);
    }
}
