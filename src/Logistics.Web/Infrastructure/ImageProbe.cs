using System.Buffers.Binary;

namespace Logistics.Web.Infrastructure;

/// <summary>Ce fel de imagine e (după conținut, nu după nume) și cât de mare: PNG, JPEG sau WebP.</summary>
public sealed record ImageInfo(string MimeType, string Extension, int Width, int Height);

/// <summary>
/// Citește tipul și mărimea unei imagini din antetul ei (semnătura formatului și blocul cu
/// dimensiunile), fără s-o decodeze. Altceva decât PNG, JPEG sau WebP: null.
/// </summary>
public static class ImageProbe
{
    public static ImageInfo? Read(ReadOnlySpan<byte> data)
    {
        // PNG: semnătura, apoi IHDR cu lățimea și înălțimea
        if (data.Length >= 24 && data[..8].SequenceEqual((byte[])[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]) && data[12..16].SequenceEqual("IHDR"u8))
        {
            return new ImageInfo("image/png", "png", BinaryPrimitives.ReadInt32BigEndian(data[16..]), BinaryPrimitives.ReadInt32BigEndian(data[20..]));
        }
        if (data.Length >= 4 && data[0] == 0xFF && data[1] == 0xD8)
        {
            return Jpeg(data);
        }
        if (data.Length >= 30 && data[..4].SequenceEqual("RIFF"u8) && data[8..12].SequenceEqual("WEBP"u8))
        {
            return WebP(data);
        }

        return null;
    }

    // JPEG: segmentele până la primul SOF (C0–CF, fără C4, C8, CC), care are înălțimea și lățimea
    private static ImageInfo? Jpeg(ReadOnlySpan<byte> data)
    {
        var at = 2;
        while (at + 9 < data.Length)
        {
            if (data[at] != 0xFF)
            {
                return null;
            }
            var marker = data[at + 1];
            if (marker == 0xFF)
            {
                at++;
                continue;
            }
            var length = BinaryPrimitives.ReadUInt16BigEndian(data[(at + 2)..]);
            if (marker is >= 0xC0 and <= 0xCF and not 0xC4 and not 0xC8 and not 0xCC)
            {
                return new ImageInfo("image/jpeg", "jpg", BinaryPrimitives.ReadUInt16BigEndian(data[(at + 7)..]), BinaryPrimitives.ReadUInt16BigEndian(data[(at + 5)..]));
            }
            at += 2 + length;
        }

        return null;
    }

    // WebP: VP8 (cu pierderi), VP8L (fără pierderi) sau VP8X (extins)
    private static ImageInfo? WebP(ReadOnlySpan<byte> data)
    {
        var chunk = data[12..16];
        if (chunk.SequenceEqual("VP8 "u8) && data.Length >= 30)
        {
            return new ImageInfo("image/webp", "webp", BinaryPrimitives.ReadUInt16LittleEndian(data[26..]) & 0x3FFF, BinaryPrimitives.ReadUInt16LittleEndian(data[28..]) & 0x3FFF);
        }
        if (chunk.SequenceEqual("VP8L"u8) && data.Length >= 25)
        {
            var bits = BinaryPrimitives.ReadUInt32LittleEndian(data[21..]);

            return new ImageInfo("image/webp", "webp", (int)(bits & 0x3FFF) + 1, (int)((bits >> 14) & 0x3FFF) + 1);
        }
        if (chunk.SequenceEqual("VP8X"u8) && data.Length >= 30)
        {
            return new ImageInfo("image/webp", "webp", (data[24] | data[25] << 8 | data[26] << 16) + 1, (data[27] | data[28] << 8 | data[29] << 16) + 1);
        }

        return null;
    }
}
