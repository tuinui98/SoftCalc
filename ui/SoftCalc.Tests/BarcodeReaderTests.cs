// BarcodeReaderTests.cs - Barcodes read from pictures, and product numbers' GS1 offices (owner 2026-12-16, round A)

using System.Drawing;
using SoftCalc.Logic;
using ZXing;
using ZXing.Common;

namespace SoftCalc.Tests;

public class BarcodeReaderTests
{
	// A barcode drawn by ZXing's writer on a grey screen-clip-like picture
	internal static Bitmap Clip(BarcodeFormat format, string text, int width = 300, int height = 120)
	{
		var hints = new Dictionary<EncodeHintType, object> { [EncodeHintType.MARGIN] = 10, [EncodeHintType.CHARACTER_SET] = "UTF-8" };
		var matrix = new MultiFormatWriter().encode(text, format, width, height, hints);
		var picture = new Bitmap(matrix.Width + 80, matrix.Height + 80);
		using (var g = Graphics.FromImage(picture))
		{
			g.Clear(Color.FromArgb(240, 240, 240));
			g.FillRectangle(Brushes.White, 40, 40, matrix.Width, matrix.Height);
		}
		for (int y = 0; y < matrix.Height; y++)
		{
			for (int x = 0; x < matrix.Width; x++)
			{
				if (matrix[x, y])
				{
					picture.SetPixel(x + 40, y + 40, Color.Black);
				}
			}
		}
		return picture;
	}

	public static TheoryData<BarcodeFormat, string, string, string> Kinds => new()
	{
		{ BarcodeFormat.EAN_13, "8850999220000", "EAN-13", "GS1 Thailand (885)" },
		{ BarcodeFormat.EAN_8, "96385074", "EAN-8", "GS1 Global Office (short numbers) (963)" },
		{ BarcodeFormat.UPC_A, "036000291452", "UPC-A", "GS1 US (United States and Canada) (003)" },
		{ BarcodeFormat.UPC_E, "01234565", "UPC-E", "GS1 US (United States and Canada) (000)" },
		{ BarcodeFormat.CODE_128, "SoftCalc-128", "Code 128", "a Code 128 code, text" },
		{ BarcodeFormat.CODE_39, "SOFTCALC 39", "Code 39", "a Code 39 code, text" },
		{ BarcodeFormat.CODE_93, "SOFTCALC93", "Code 93", "a Code 93 code, text" },
		{ BarcodeFormat.ITF, "12345678901231", "ITF", "an ITF code, text" },
		{ BarcodeFormat.CODABAR, "A40156B", "Codabar", "a Codabar code, text" },
		{ BarcodeFormat.DATA_MATRIX, "https://example.com/dm", "Data Matrix", "a Data Matrix code, a link" },
		{ BarcodeFormat.PDF_417, "สวัสดี PDF417", "PDF417", "a PDF417 code, text" },
		{ BarcodeFormat.AZTEC, "WIFI:T:WPA;S:Home;P:pass1234;;", "Aztec", "an Aztec code, a Wi-Fi network, Home" },
	};

	[Theory]
	[MemberData(nameof(Kinds))]
	public void ReadsEachKind(BarcodeFormat format, string text, string name, string says)
	{
		bool square = format is BarcodeFormat.DATA_MATRIX or BarcodeFormat.AZTEC;
		using var picture = Clip(format, text, square ? 200 : 300, square ? 200 : 120);
		var found = Assert.Single(QrReader.Read(picture));
		Assert.Equal(name, found.Format);
		Assert.Equal(format == BarcodeFormat.CODABAR ? text[1..^1] : text, found.Text);    // Codabar's start and stop letters go
		Assert.Contains(says, found.Label);
	}

	[Fact]
	public void ReadsAQrCodeAndABarcodeTogether()
	{
		using var bar = Clip(BarcodeFormat.EAN_13, "9786160000005");
		using var picture = new Bitmap(800, 400);
		using (var g = Graphics.FromImage(picture))
		{
			g.Clear(Color.White);
			using var qr = QrCode.Make("first").Code!.Picture(5);
			g.DrawImage(qr, 20, 20);
			g.DrawImage(bar, 420, 200);
		}
		var found = QrReader.Read(picture);
		Assert.Equal(2, found.Count);
		Assert.Null(found[0].Format);    // QR, above
		Assert.Equal("first", found[0].Text);
		Assert.Equal("EAN-13", found[1].Format);
		Assert.Contains("a book (ISBN)", found[1].Label);
	}

	// Events whose QR code's modules also read as a barcode (an EAN-8, a DataBar, a UPC-E, an expanded DataBar)
	[Theory]
	[InlineData("ac75016e-8dbf-1d64-0c27-5e747cab4b9a")]
	[InlineData("85f57a17-4af8-8665-3d57-2a9394a41ba1")]
	[InlineData("a5bd68d7-fbc2-a773-ab25-278f48cc4bf5")]
	[InlineData("b92d9e98-c23e-f040-d17c-c1ad2caedadd")]
	public void NoBarcodeInsideAQrCode(string uid)
	{
		var start = new DateTime(2026, 12, 31, 19, 30, 0, DateTimeKind.Utc);
		var stamp = new DateTime(2026, 12, 29, 1, 2, 3, DateTimeKind.Utc);
		string text = QrPayload.Event("Party", start, start.AddHours(1), false, "", "", EventForm.Icalendar, stamp, uid);
		using var picture = QrCode.Make(text).Code!.Picture(4);
		Assert.Equal(text, Assert.Single(QrReader.Read(picture)).Text);
	}

	[Fact]
	public void ReadsABarcodeRightUnderAQrCode()
	{
		using var bar = Clip(BarcodeFormat.EAN_13, "9786160000005");
		using var qr = QrCode.Make("first").Code!.Picture(8);
		using var picture = new Bitmap(Math.Max(bar.Width, qr.Width), qr.Height + bar.Height);
		using (var g = Graphics.FromImage(picture))
		{
			g.Clear(Color.White);
			g.DrawImage(qr, (picture.Width - qr.Width) / 2, 0);
			g.DrawImage(bar, (picture.Width - bar.Width) / 2, qr.Height);
		}
		Assert.Equal(["first", "9786160000005"], QrReader.Read(picture).Select(f => f.Text));
	}

	[Fact]
	public void ReadsFourKindsInOnePicture()
	{
		using var picture = new Bitmap(900, 520);
		using (var g = Graphics.FromImage(picture))
		{
			g.Clear(Color.White);
			using var qr = QrCode.Make("QR first").Code!.Picture(5);
			g.DrawImage(qr, 20, 20);
			using var ean = Clip(BarcodeFormat.EAN_13, "885099922000");
			g.DrawImage(ean, 420, 30);
			using var code39 = Clip(BarcodeFormat.CODE_39, "SECOND ROW");
			g.DrawImage(code39, 20, 300);
			using var matrix = Clip(BarcodeFormat.DATA_MATRIX, "dm last", 160, 160);
			g.DrawImage(matrix, 560, 260);
		}
		var found = QrReader.Read(picture);
		Assert.Equal(["QR first", "8850999220000", "SECOND ROW", "dm last"], found.Select(f => f.Text).OrderBy(t => t switch
		{
			"QR first" => 0, "8850999220000" => 1, "SECOND ROW" => 2, _ => 3,
		}));
	}

	[Theory]
	[InlineData("8851234567892", "EAN-13", "an EAN-13 product number, given out by GS1 Thailand (885)")]
	[InlineData("9780306406157", "EAN-13", "an EAN-13 number, a book (ISBN) (978)")]
	[InlineData("9790260000438", "EAN-13", "an EAN-13 number, printed music (ISMN)")]
	[InlineData("9771234567003", "EAN-13", "an EAN-13 number, a serial publication (ISSN) (977)")]
	[InlineData("2001234567893", "EAN-13", "an EAN-13 number, a store's own number (200)")]
	[InlineData("4901234567894", "EAN-13", "an EAN-13 product number, given out by GS1 Japan (490)")]
	[InlineData("036000291452", "UPC-A", "a UPC-A product number, given out by GS1 US (United States and Canada) (003)")]
	[InlineData("5012345678900", "EAN-13", "an EAN-13 product number, given out by GS1 UK (501)")]
	[InlineData("6901234567892", "EAN-13", "an EAN-13 product number, given out by GS1 China (690)")]
	[InlineData("1401234567890", "EAN-13", "an EAN-13 number (140: a prefix no one holds)")]
	public void ProductNumbersSayTheirOffice(string digits, string kind, string says)
	{
		Assert.Equal(says, Gs1Prefix.Product(digits, kind));
	}

	[Fact]
	public void PrefixesFoundAndNot()
	{
		var seen = new HashSet<int>();
		for (int prefix = 0; prefix < 1000; prefix++)
		{
			if (Gs1Prefix.Who(prefix.ToString("000")) != null)
			{
				seen.Add(prefix);
			}
		}
		Assert.Contains(885, seen);
		Assert.DoesNotContain(140, seen);
		Assert.Null(Gs1Prefix.Who("88"));
	}
}
