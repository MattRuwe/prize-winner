using QRCoder;

namespace PickAName.Core.Sessions;

/// <summary>
/// The QR code on the host screen (CAP-03-UC-01 step 5, plan A12): a PNG as a data URI for an
/// <c>&lt;img src&gt;</c>, so no markup is built from it. <see cref="PngByteQRCode"/> writes the PNG
/// itself, with no System.Drawing. Error correction Q, as the old site used. No QRCoder type leaves
/// this class.
/// </summary>
public static class JoinLinkQrCode
{
    private const int PixelsPerModule = 10;

    public static string CreatePngDataUri(string joinLink)
    {
        ArgumentException.ThrowIfNullOrEmpty(joinLink);
        using var data = QRCodeGenerator.GenerateQrCode(joinLink, QRCodeGenerator.ECCLevel.Q);
        var png = new PngByteQRCode(data).GetGraphic(PixelsPerModule);
        return "data:image/png;base64," + Convert.ToBase64String(png);
    }
}
