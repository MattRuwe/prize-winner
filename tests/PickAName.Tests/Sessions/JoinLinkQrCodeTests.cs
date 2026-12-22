using PickAName.Core.Sessions;
using StbImageSharp;
using ZXing;
using ZXing.Common;
using ZXing.QrCode;

namespace PickAName.Tests.Sessions;

/// <summary>CAP-03-UC-01 step 5, plan A12: the QR code opens the join link.</summary>
[TestClass]
public class JoinLinkQrCodeTests
{
    private const string Prefix = "data:image/png;base64,";

    // AC-03-01: "a QR code that opens the join link". The PNG is decoded and the code read back.
    [TestMethod]
    public void AC_03_01_TheQrCodeEncodesTheJoinLink()
    {
        const string joinLink = "https://www.picka.name/join/k7Qm2xVt9LpR";

        var dataUri = JoinLinkQrCode.CreatePngDataUri(joinLink);

        Assert.StartsWith(Prefix, dataUri);
        var png = Convert.FromBase64String(dataUri[Prefix.Length..]);
        var image = ImageResult.FromMemory(png, ColorComponents.RedGreenBlueAlpha);
        var luminance = new RGBLuminanceSource(image.Data, image.Width, image.Height, RGBLuminanceSource.BitmapFormat.RGBA32);
        var result = new QRCodeReader().decode(new BinaryBitmap(new HybridBinarizer(luminance)));

        Assert.IsNotNull(result, "no QR code found in the PNG");
        Assert.AreEqual(joinLink, result.Text);
        Assert.AreEqual(BarcodeFormat.QR_CODE, result.BarcodeFormat);
        // Error correction Q, as the old site used.
        Assert.AreEqual("Q", result.ResultMetadata[ResultMetadataType.ERROR_CORRECTION_LEVEL]?.ToString());
    }
}
