using System.Drawing;
using System.IO;
using System.Windows.Media.Imaging;
using QRCoder;
using ZXing;
using ZXing.Windows.Compatibility;

namespace GogoGaga.Modules.Services;

public static class QrCodeUtility
{
    public static BitmapImage GenerateQrBitmapImage(string text, int pixelsPerModule = 10)
    {
        using var gen = new QRCodeGenerator();
        using var data = gen.CreateQrCode(text, QRCodeGenerator.ECCLevel.M);
        using var png = new PngByteQRCode(data);
        var bytes = png.GetGraphic(pixelsPerModule);
        return BytesToBitmapImage(bytes);
    }

    public static byte[] GenerateQrPngBytes(string text, int pixelsPerModule = 10)
    {
        using var gen = new QRCodeGenerator();
        using var data = gen.CreateQrCode(text, QRCodeGenerator.ECCLevel.M);
        using var png = new PngByteQRCode(data);
        return png.GetGraphic(pixelsPerModule);
    }

    public static string? DecodeQrFromFile(string imagePath)
    {
        if (!File.Exists(imagePath)) return null;
        using var bmp = new Bitmap(imagePath);
        return DecodeQrFromBitmap(bmp);
    }

    public static string? DecodeQrFromBitmap(Bitmap bitmap)
    {
        var reader = new BarcodeReader
        {
            AutoRotate = true,
            Options = new ZXing.Common.DecodingOptions
            {
                TryHarder = true,
                PossibleFormats = [BarcodeFormat.QR_CODE]
            }
        };
        var result = reader.Decode(bitmap);
        return result?.Text;
    }

    public static BitmapImage BytesToBitmapImage(byte[] bytes)
    {
        var bi = new BitmapImage();
        using var ms = new MemoryStream(bytes);
        bi.BeginInit();
        bi.CacheOption = BitmapCacheOption.OnLoad;
        bi.StreamSource = ms;
        bi.EndInit();
        bi.Freeze();
        return bi;
    }
}
