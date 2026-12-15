namespace Motorix.Modules.Marketplace.Services;

/// <summary>توليد رموز QR (SVG/PNG) للسيارات والمعارض (docs/04 — QRCoder).</summary>
public interface IQrCodeService
{
    string RenderSvg(string content);

    byte[] RenderPng(string content);
}
