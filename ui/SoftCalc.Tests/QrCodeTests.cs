// QrCodeTests.cs - QR codes read back by ZXing.Net (owner 2026-12-03; Logic/QrCode.cs)

using System.Drawing;
using SoftCalc.Logic;
using ZXing;
using ZXing.Common;

namespace SoftCalc.Tests;

public class QrCodeTests
{
	private static string Read(Bitmap picture)
	{
		var gray = new byte[picture.Width * picture.Height];
		for (int y = 0; y < picture.Height; y++)
		{
			for (int x = 0; x < picture.Width; x++)
			{
				gray[y * picture.Width + x] = picture.GetPixel(x, y).R;
			}
		}
		var source = new RGBLuminanceSource(gray, picture.Width, picture.Height, RGBLuminanceSource.BitmapFormat.Gray8);
		var hints = new Dictionary<DecodeHintType, object> { [DecodeHintType.PURE_BARCODE] = true };
		return new ZXing.QrCode.QRCodeReader().decode(new BinaryBitmap(new HybridBinarizer(source)), hints).Text;
	}

	[Theory]
	[InlineData("2*(5+1) = 12")]
	[InlineData("สวัสดี ครับ 12.5 บาท")]
	[InlineData("f(x)=x^2+3x\nx=5")]
	public void ReadsBackTheSameText(string text)
	{
		var (code, error) = QrCode.Make(text);
		Assert.Null(error);
		Assert.Equal('M', code!.Level);
		Assert.Equal(17 + 4 * code.Version + 8, code.Size);    // the 4-module quiet zone on each side
		using var picture = code.Picture(4);
		Assert.Equal(text, Read(picture));
	}

	[Fact]
	public void LevelLWhenMIsFullAndTooLongPastL()
	{
		var (m, _) = QrCode.Make(new string('a', 2331));
		Assert.Equal('M', m!.Level);
		Assert.Equal('L', QrCode.Make(new string('a', 2332)).Code!.Level);
		var (l, _) = QrCode.Make(new string('a', 2953));    // the most there is
		Assert.Equal('L', l!.Level);
		Assert.Equal(40, l.Version);
		using var picture = l.Picture(2);
		Assert.Equal(new string('a', 2953), Read(picture));
		var (none, error) = QrCode.Make(new string('a', 2954));
		Assert.Null(none);
		Assert.Equal("Too long for a QR code (2954 of 2953 bytes)", error);
		Assert.Equal("Nothing to put in a QR code", QrCode.Make("").Error);
	}

	[Fact]
	public void DarkOnWhite()
	{
		using var picture = QrCode.Make("1").Code!.Picture(3);
		Assert.Equal(Color.White.ToArgb(), picture.GetPixel(0, 0).ToArgb());    // the quiet zone
		Assert.Equal(Color.Black.ToArgb(), picture.GetPixel(4 * 3, 4 * 3).ToArgb());    // a finder's corner
	}
}
