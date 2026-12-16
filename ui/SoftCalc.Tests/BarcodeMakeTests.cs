// BarcodeMakeTests.cs - Making 1D and 2D codes (round B; Logic/Barcode.cs): each kind made and read back, the text
// checked with its reason, Thai in 2D, the height, the shape and the quarter turn

using SoftCalc.Logic;
using SoftCalc.Persistence;

namespace SoftCalc.Tests;

public sealed class BarcodeMakeTests
{
	private static QrOptions Kind(string format) => QrOptions.Auto with { Format = format };

	private static string? ReadBack(QrCode code, QrStyle? style = null)
	{
		using var picture = QrArt.Picture(code, style ?? new QrStyle(), null, null, 3);
		return QrReader.Read(picture).FirstOrDefault()?.Text;
	}

	[Theory]
	[InlineData("EAN_13", "885123456789", "8851234567898")]
	[InlineData("EAN_8", "9638507", "96385074")]
	[InlineData("UPC_A", "03600029145", "036000291452")]
	[InlineData("UPC_E", "0123456", "01234565")]
	[InlineData("CODE_128", "SoftCalc 1.16", "SoftCalc 1.16")]
	[InlineData("CODE_39", "SOFT-CALC 1", "SOFT-CALC 1")]
	[InlineData("CODE_93", "SOFTCALC", "SOFTCALC")]
	[InlineData("ITF", "15400141288763", "15400141288763")]
	[InlineData("CODABAR", "A40156B", "40156")]
	[InlineData("DATA_MATRIX", "https://example.com/a", "https://example.com/a")]
	[InlineData("PDF_417", "Lot 42; 2026-12-16", "Lot 42; 2026-12-16")]
	[InlineData("AZTEC", "WIFI:S:Home;T:WPA;P:pass;;", "WIFI:S:Home;T:WPA;P:pass;;")]
	public void EachKindIsMadeAndReadsBack(string format, string text, string reads)
	{
		var made = QrCode.Make(text, Kind(format));
		Assert.Null(made.Error);
		var code = made.Code!;
		Assert.False(code.IsQr);
		Assert.Equal(format, code.Format);
		Assert.Equal(reads, code.Content);
		Assert.Equal(reads, ReadBack(code));
	}

	[Theory]
	[InlineData("DATA_MATRIX")]
	[InlineData("PDF_417")]
	[InlineData("AZTEC")]
	public void TwoDTakesThai(string format)
	{
		const string Thai = "สวัสดีครับ SoftCalc";
		var code = QrCode.Make(Thai, Kind(format)).Code!;
		Assert.Equal(Thai, ReadBack(code));
	}

	[Theory]
	[InlineData("EAN_13", "885123456789", "check digit 8 added")]
	[InlineData("EAN_13", "8851234567898", null)]
	[InlineData("UPC_E", "0123456", "check digit 5 added")]
	public void ACheckDigitIsAddedAndSaid(string format, string text, string? note) =>
		Assert.Equal(note, QrCode.Make(text, Kind(format)).Note);

	[Theory]
	[InlineData("EAN_13", "8851234567890", "check digit should be 8")]
	[InlineData("EAN_13", "88512", "takes 12 digits")]
	[InlineData("EAN_13", "88512345678A", "digits only")]
	[InlineData("UPC_E", "2123456", "starts with 0 or 1")]
	[InlineData("CODE_39", "softcalc", "Code 128 takes small letters")]
	[InlineData("ITF", "12345", "even count")]
	[InlineData("CODABAR", "12x4", "not 'x'")]
	[InlineData("CODE_128", "สวัสดี", "choose 2D")]
	[InlineData("DATA_MATRIX", "", "Nothing to put")]
	public void ATextThatDoesNotFitSaysWhy(string format, string text, string why)
	{
		var made = QrCode.Make(text, Kind(format));
		Assert.Null(made.Code);
		Assert.Contains(why, made.Error);
	}

	[Fact]
	public void BarsAreAShareOfTheWidthHigh()
	{
		var low = QrCode.Make("SoftCalc", Kind("CODE_128") with { BarHeight = 20 }).Code!;
		var high = QrCode.Make("SoftCalc", Kind("CODE_128") with { BarHeight = 80 }).Code!;
		Assert.Equal(low.Span, high.Span);
		Assert.Equal(Math.Round(low.Span * 0.2), low.Height - 2 * low.QuietY);
		Assert.Equal(Math.Round(high.Span * 0.8), high.Height - 2 * high.QuietY);
		Assert.Equal("SoftCalc", ReadBack(low));
	}

	[Fact]
	public void PdfRowsTakeTheirHeight()
	{
		var three = QrCode.Make("Lot 42", Kind("PDF_417") with { RowHeight = 3 }).Code!;
		var six = QrCode.Make("Lot 42", Kind("PDF_417") with { RowHeight = 6 }).Code!;
		Assert.Equal((three.Height - 4) * 2, six.Height - 4);
		Assert.Equal("Lot 42", ReadBack(six));
	}

	[Fact]
	public void ADataMatrixCanBeARectangle()
	{
		var square = QrCode.Make("Hello world 12345", Kind("DATA_MATRIX")).Code!;
		var oblong = QrCode.Make("Hello world 12345", Kind("DATA_MATRIX") with { Rectangle = true }).Code!;
		Assert.Equal(square.Width, square.Height);
		Assert.True(oblong.Width > oblong.Height);
		Assert.Equal("Hello world 12345", ReadBack(oblong));
	}

	[Theory]
	[InlineData("CODE_128", "SoftCalc")]
	[InlineData("EAN_13", "8851234567898")]
	[InlineData("DATA_MATRIX", "SoftCalc")]
	public void ATurnedCodeReads(string format, string text)
	{
		var flat = QrCode.Make(text, Kind(format)).Code!;
		var turned = QrCode.Make(text, Kind(format) with { Turned = true }).Code!;
		Assert.Equal(flat.Width, turned.Height);
		Assert.Equal(flat.Height, turned.Width);
		Assert.Equal(flat.QuietX, turned.QuietY);
		Assert.Equal(text, ReadBack(turned));
	}

	[Fact]
	public void AStyledBarcodeKeepsSquareBarsAndReads()
	{
		var style = new QrStyle { Dots = "circle", Corners = "circle", Frame = "rounded", DotColor = "#1E3A8A", Caption = "Lot 42" };
		var code = QrCode.Make("SoftCalc", Kind("CODE_128")).Code!;
		var layout = QrArt.Layout(code, style, new QrWords(null, "Lot 42", null), 3, System.Drawing.Point.Empty);
		Assert.Equal(code.Span, layout.Span);
		Assert.True(layout.Keep.Width > layout.Keep.Height);
		Assert.Equal("SoftCalc", ReadBack(code, style));
		Assert.Contains("<path", QrArt.Svg(code, style, null, null));
	}

	[Fact]
	public void TheCheckDigitIsTheGs1One()
	{
		Assert.Equal('8', Barcode.CheckDigit("885123456789"));
		Assert.Equal('2', Barcode.CheckDigit("03600029145"));
		Assert.Equal('3', Barcode.CheckDigit("1540014128876"));
	}

	[Fact]
	public void TheKindReadIsTheKindMade()
	{
		Assert.Equal("ITF", Barcode.FromName("ITF")?.Format);
		Assert.Equal("CODE_128", Barcode.FromName("Code 128")?.Format);
		Assert.Null(Barcode.FromName("QR"));
		Assert.Null(Barcode.FromName("GS1 DataBar"));
	}

	[Fact]
	public void ABarcodePrintsByItsOwnWidth()
	{
		var code = QrCode.Make("SoftCalc", Kind("CODE_128")).Code!;
		var cm = QrPrint.PictureCm(code, new QrStyle(), null, 5);
		Assert.Equal(5.0 * code.Width / code.Span, cm.Width, 3);
		Assert.Equal(3, QrPrint.Codes("SoftCalc", Kind("CODE_128"), 3, differ: true).Count);
	}

	[Fact]
	public void AKeptBarcodeComesBackAsOne()
	{
		string dir = Path.Combine(Path.GetTempPath(), "softcalc-bc-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(dir);
		try
		{
			var store = new QrStore(dir);
			var options = Kind("PDF_417") with { RowHeight = 5 };
			store.Add("lot", "Lot 42", options, new QrStyle { Turned = true });
			var again = new QrStore(dir).File.Codes.Single();
			var back = QrStore.OptionsOf(again);
			Assert.Equal("PDF_417", back.Format);
			Assert.Equal(5, back.RowHeight);
			Assert.True(back.Turned);
			store.Add("qr", "plain", QrOptions.Auto, new QrStyle());
			Assert.Null(new QrStore(dir).File.Codes.First().Format);
		}
		finally
		{
			Directory.Delete(dir, true);
		}
	}
}
