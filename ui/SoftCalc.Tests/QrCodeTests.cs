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

	[Theory]
	[InlineData("Home", "pass word", 0, false, "WIFI:T:WPA;S:Home;P:pass word;;")]
	[InlineData("a;b,c", "x:y\\z\"", 0, true, "WIFI:T:WPA;S:a\\;b\\,c;P:x\\:y\\\\z\\\";H:true;;")]
	[InlineData("บ้าน", "1234", 1, false, "WIFI:T:WEP;S:บ้าน;P:1234;;")]
	[InlineData("Cafe", "ignored", 2, false, "WIFI:T:nopass;S:Cafe;;")]
	public void WifiText(string name, string password, int security, bool hidden, string expected)
	{
		Assert.Equal(expected, QrPayload.Wifi(name, password, (WifiSecurity)security, hidden));
	}

	[Theory]
	[InlineData("a;b,c", "x:y\\z\"", 0, true)]
	[InlineData("บ้าน 5G", "รหัส 1234", 0, false)]
	[InlineData("Cafe", "", 2, false)]
	public void WifiReadBackAsANetwork(string name, string password, int security, bool hidden)
	{
		using var picture = QrCode.Make(QrPayload.Wifi(name, password, (WifiSecurity)security, hidden)).Code!.Picture(4);
		var parsed = Assert.IsType<ZXing.Client.Result.WifiParsedResult>(
			ZXing.Client.Result.ResultParser.parseResult(new Result(Read(picture), null, null, BarcodeFormat.QR_CODE)));
		Assert.Equal(name, parsed.Ssid);
		Assert.Equal(security == 2 ? "" : password, parsed.Password ?? "");
		Assert.Equal(hidden, parsed.Hidden);
	}

	[Fact]
	public void SvgHoldsTheSameModules()
	{
		var code = QrCode.Make("สวัสดี 12.5").Code!;
		string svg = code.Svg();
		Assert.StartsWith("<svg xmlns=\"http://www.w3.org/2000/svg\"", svg);
		Assert.Contains($"viewBox=\"0 0 {code.Size} {code.Size}\"", svg);
		var drawn = new bool[code.Size, code.Size];
		string path = System.Text.RegularExpressions.Regex.Match(svg, "d=\"([^\"]*)\"").Groups[1].Value;
		foreach (System.Text.RegularExpressions.Match run in System.Text.RegularExpressions.Regex.Matches(path, @"M(\d+) (\d+)h(\d+)v1h-\3z"))
		{
			int x = int.Parse(run.Groups[1].Value), y = int.Parse(run.Groups[2].Value), length = int.Parse(run.Groups[3].Value);
			for (int i = 0; i < length; i++)
			{
				Assert.False(drawn[y, x + i]);    // each module once
				drawn[y, x + i] = true;
			}
		}
		Assert.Empty(System.Text.RegularExpressions.Regex.Replace(path, @"M(\d+) (\d+)h(\d+)v1h-\3z", ""));    // nothing else in it
		for (int y = 0; y < code.Size; y++)
		{
			for (int x = 0; x < code.Size; x++)
			{
				Assert.Equal(code.Modules[y, x], drawn[y, x]);
			}
		}
	}

	[Fact]
	public void DarkOnWhite()
	{
		using var picture = QrCode.Make("1").Code!.Picture(3);
		Assert.Equal(Color.White.ToArgb(), picture.GetPixel(0, 0).ToArgb());    // the quiet zone
		Assert.Equal(Color.Black.ToArgb(), picture.GetPixel(4 * 3, 4 * 3).ToArgb());    // a finder's corner
	}

	//==================================================================
	//  Mask, level and penalty weights (owner 2026-12-14)
	//==================================================================
	[Theory]
	[InlineData("2*(5+1) = 12")]
	[InlineData("สวัสดี ครับ 12.5 บาท")]
	[InlineData("https://example.com/a/b?c=1")]
	public void StandardWeightsPickAsZxingDoes(string text)
	{
		var made = QrCode.Make(text, QrOptions.Auto);
		var hints = new Dictionary<EncodeHintType, object> { [EncodeHintType.CHARACTER_SET] = "UTF-8", [EncodeHintType.DISABLE_ECI] = true };
		int zxing = ZXing.QrCode.Internal.Encoder.encode(text, ZXing.QrCode.Internal.ErrorCorrectionLevel.M, hints).MaskPattern;
		Assert.Equal(zxing, made.AutoMask);
		Assert.Equal(zxing, made.Code!.Mask);
		Assert.Equal(8, made.Scores.Count);
	}

	[Fact]
	public void EveryMaskReadsBackAtTheSameSize()
	{
		const string text = "สวัสดี 2*(5+1) = 12";
		int version = QrCode.Make(text).Code!.Version;
		for (int mask = 0; mask < 8; mask++)
		{
			var made = QrCode.Make(text, QrOptions.Auto with { Mask = mask });
			Assert.Equal(mask, made.Code!.Mask);
			Assert.Equal(version, made.Code.Version);
			using var picture = made.Code.Picture(4);
			Assert.Equal(text, Read(picture));
		}
		// the masks' patterns differ
		var a = QrCode.Make(text, QrOptions.Auto with { Mask = 0 }).Code!.Modules;
		var b = QrCode.Make(text, QrOptions.Auto with { Mask = 1 }).Code!.Modules;
		Assert.False(a.Cast<bool>().SequenceEqual(b.Cast<bool>()));
	}

	[Fact]
	public void LevelsAndTheirSizes()
	{
		string text = new string('a', 100);
		var l = QrCode.Make(text, QrOptions.Auto with { Level = 'L' }).Code!;
		var h = QrCode.Make(text, QrOptions.Auto with { Level = 'H' }).Code!;
		Assert.Equal('L', l.Level);
		Assert.Equal('H', h.Level);
		Assert.True(h.Version > l.Version);
		using var picture = h.Picture(4);
		Assert.Equal(text, Read(picture));
		var tooLong = QrCode.Make(new string('a', 1500), QrOptions.Auto with { Level = 'H' });
		Assert.Null(tooLong.Code);
		Assert.Equal("Too long for a QR code at level H (1500 bytes; a lower level holds more)", tooLong.Error);
	}

	[Fact]
	public void AChosenVersionPadsAndReads()
	{
		var made = QrCode.Make("hello", QrOptions.Auto with { Version = 10 });
		var code = made.Code!;
		Assert.Equal(10, code.Version);
		Assert.Equal(17 + 4 * 10 + 8, code.Size);
		Assert.Equal(8, made.Scores.Count);
		using var picture = code.Picture(4);
		Assert.Equal("hello", Read(picture));
		var small = QrCode.Make(new string('a', 100), QrOptions.Auto with { Version = 1 });
		Assert.Null(small.Code);
		Assert.Equal("Too long for version 1 (100 bytes; version 6 or larger at level M)", small.Error);
	}

	[Fact]
	public void WeightsChangeWhatAutoPicks()
	{
		const string text = "2*(5+1) = 12";
		var standard = QrCode.Make(text, QrOptions.Auto);
		// only N4 counted: Auto takes the mask nearest half dark (the lowest mask on a tie)
		var onlyN4 = QrCode.Make(text, QrOptions.Auto with { Weights = new[] { 0, 0, 0, 10 } });
		int nearest = onlyN4.Scores.OrderBy(s => s.N4).ThenBy(s => s.Mask).First().Mask;
		Assert.Equal(nearest, onlyN4.AutoMask);
		Assert.All(onlyN4.Scores, s => Assert.Equal(s.N4, s.Total));
		// the penalties themselves do not change with the weights
		Assert.Equal(standard.Scores.Select(s => (s.N1, s.N2, s.N3, s.N4)), onlyN4.Scores.Select(s => (s.N1, s.N2, s.N3, s.N4)));
		Assert.All(standard.Scores, s => Assert.Equal(s.N1 + s.N2 + s.N3 + s.N4, s.Total));
	}
}
