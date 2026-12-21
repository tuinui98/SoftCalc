// QrPrintTests.cs - Codes for a print run and the page grid (round 6; Logic/QrPrint.cs)

using System.Drawing;
using SoftCalc.Logic;

namespace SoftCalc.Tests;

public class QrPrintTests
{
	[Fact]
	public void CopiesAreTheSameCodeUnlessTheyDiffer()
	{
		var same = QrPrint.Codes("hello", QrOptions.Auto, 3, differ: false);
		Assert.Equal(3, same.Count);
		Assert.All(same, code => Assert.Same(same[0], code));
	}

	[Fact]
	public void DifferingCopiesTakeEveryMaskThenRepeat()
	{
		var made = QrCode.Make("hello", QrOptions.Auto);
		var codes = QrPrint.Codes("hello", QrOptions.Auto, 10, differ: true);
		Assert.Equal(10, codes.Count);
		Assert.Equal(made.Code!.Mask, codes[0].Mask);    // Auto's first
		Assert.Equal(8, codes.Take(8).Select(code => code.Mask).Distinct().Count());
		Assert.Equal(codes[0].Mask, codes[8].Mask);
		Assert.All(codes, code => Assert.Equal(made.Code.Version, code.Version));
		var totals = codes.Take(8).Skip(1).Select(code => made.Scores[code.Mask].Total).ToList();
		Assert.Equal(totals.OrderBy(total => total), totals);    // the others from the lowest penalty up
	}

	[Fact]
	public void ACodeThatCannotBeMadePrintsNothing()
	{
		Assert.Empty(QrPrint.Codes("", QrOptions.Auto, 4, differ: true));
	}

	[Theory]
	[InlineData(700, 1000, 150, 20, 4, 6)]    // 4*150+3*20 = 660 <= 700; 6*150+5*20 = 1000 <= 1000
	[InlineData(100, 100, 150, 20, 0, 0)]
	[InlineData(150, 150, 150, 20, 1, 1)]
	public void TheGridFitsWithGaps(int width, int height, int cell, int gap, int columns, int rows)
	{
		Assert.Equal((columns, rows), QrPrint.Grid(new Size(width, height), new Size(cell, cell), gap));
	}

	[Fact]
	public void TheSizeIsTheCodesOwnTheQuietZoneAndFrameAdd()
	{
		var code = QrCode.Make("hello", QrOptions.Auto).Code!;
		int n = code.Size - 8;
		var plain = QrPrint.PictureCm(code, new QrStyle(), null, 4);
		Assert.Equal(4.0 * (n + 8) / n, plain.Width, 4);
		Assert.Equal(plain.Width, plain.Height, 4);
		var framed = QrPrint.PictureCm(code, new QrStyle { Frame = "line" }, "hi", 4);
		Assert.Equal(4.0 * (n + 8 + 2 + 4) / n, framed.Width, 4);    // a 1-module border and 2-module margin each side
		Assert.Equal(4.0 * (n + 8 + 2 + 4 + 4) / n, framed.Height, 4);    // and the caption's band
	}

	[Fact]
	public void AGridThatFitsExactlyIsNotLostToRounding()
	{
		Assert.Equal((4, 1), QrPrint.Grid(new SizeF(660f, 100f), new SizeF(150.002f, 100f), 20f));
		Assert.Equal((3, 1), QrPrint.Grid(new SizeF(659f, 100f), new SizeF(150f, 100f), 20f));
	}

	[Fact]
	public void PagesRoundUp()
	{
		Assert.Equal(3, QrPrint.Pages(41, (4, 5)));
		Assert.Equal(1, QrPrint.Pages(20, (4, 5)));
		Assert.Equal(0, QrPrint.Pages(5, (0, 5)));
	}

	// Print several (owner 2026-12-21): a kept code's caption worked out as the window does
	[Fact]
	public void AKeptCodesCaptionComesFromWhatItHolds()
	{
		const string link = "https://example.com/softcalc";
		var code = QrCode.Make(link, QrOptions.Auto).Code;
		var style = new QrStyle { CaptionFromCode = true };
		var words = SoftCalc.UI.QrWindow.WordsOf(style, link, SoftCalc.UI.QrWindow.KindOf(link, code), code);
		Assert.Equal("example.com", words?.Bottom);
		Assert.Null(SoftCalc.UI.QrWindow.WordsOf(new QrStyle(), link, SoftCalc.UI.QrWindow.KindOf(link, code), code));
		var bar = QrCode.Make("SOFTCALC-01", QrOptions.Auto with { Format = "CODE_128" }).Code;
		Assert.Equal("SOFTCALC-01", SoftCalc.UI.QrWindow.WordsOf(style, "SOFTCALC-01", SoftCalc.UI.QrWindow.KindOf("SOFTCALC-01", bar), bar)?.Bottom);
	}
}
