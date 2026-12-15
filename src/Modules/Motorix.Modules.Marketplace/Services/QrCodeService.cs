using QRCoder;

namespace Motorix.Modules.Marketplace.Services;

/// <summary>توليد QR عبر QRCoder (SVG نقي + PNG بلا System.Drawing) — المحتوى = الرابط الموحَّد.</summary>
public sealed class QrCodeService : IQrCodeService
{
    public string RenderSvg(string content)
    {
        using var data = new QRCodeGenerator().CreateQrCode(content, QRCodeGenerator.ECCLevel.Q);
        return new SvgQRCode(data).GetGraphic(5);
    }

    public byte[] RenderPng(string content)
    {
        using var data = new QRCodeGenerator().CreateQrCode(content, QRCodeGenerator.ECCLevel.Q);
        return new PngByteQRCode(data).GetGraphic(8);
    }
}
