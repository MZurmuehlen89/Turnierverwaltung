using QRCoder;

namespace Fussballturnierverwaltung.Praesentation.Helpers;

/// <summary>Ein QR-Code als PNG.</summary>
public static class QrBild
{
    private const int PIXEL_JE_MODUL = 8;

    public static byte[] Png(Uri link)
    {
        using var generator = new QRCodeGenerator();
        using var daten = generator.CreateQrCode(link.AbsoluteUri, QRCodeGenerator.ECCLevel.M);
        using var png = new PngByteQRCode(daten);
        return png.GetGraphic(PIXEL_JE_MODUL);
    }
}
