// QrArtTests.cs - Styled QR codes: drawn, read back, laid out, written as SVG (round 5; Logic/QrArt.cs)

using System.Drawing;
using System.Xml.Linq;
using SoftCalc.Logic;

namespace SoftCalc.Tests;

public class QrArtTests
{
	private const string Text = "https://example.com/softcalc?q=12.5";

	private static QrCode Code(string text = Text, char? level = null) =>
		QrCode.Make(text, QrOptions.Auto with { Level = level }).Code!;

	private static bool Reads(Bitmap picture, string text) => QrReader.Read(picture).Any(found => found.Text == text);

	private static Bitmap Logo()
	{
		var logo = new Bitmap(64, 64);
		using var g = Graphics.FromImage(logo);
		g.Clear(Color.OrangeRed);
		g.FillEllipse(Brushes.White, 12, 12, 40, 40);
		return logo;
	}

	[Fact]
	public void PlainStyleDrawsAsBefore()
	{
		var code = Code();
		using var before = code.Picture(4);
		using var after = QrArt.Picture(code, new QrStyle(), null, null, 4);
		Assert.Equal(before.Size, after.Size);
		for (int y = 0; y < before.Height; y += 2)
		{
			for (int x = 0; x < before.Width; x += 2)
			{
				Assert.Equal(before.GetPixel(x, y).ToArgb(), after.GetPixel(x, y).ToArgb());
			}
		}
	}

	[Theory]
	[InlineData("square", "square", "none")]
	[InlineData("rounded", "rounded", "line")]
	[InlineData("circle", "circle", "rounded")]
	[InlineData("rounded", "circle", "thick")]
	[InlineData("circle", "square", "none")]
	public void EveryShapeAndFrameReads(string dots, string corners, string frame)
	{
		var code = Code();
		var style = new QrStyle { Dots = dots, Corners = corners, Frame = frame };
		QrPalette.All[2].ApplyTo(style);
		using var picture = QrArt.Picture(code, style, null, "สแกนเพื่อเปิด Scan me", 4);
		Assert.True(Reads(picture, Text));
	}

	[Fact]
	public void ALogoAtLevelHReads()
	{
		var code = Code(level: 'H');
		using var logo = Logo();
		var style = new QrStyle { Logo = "logo.png", LogoPercent = 30, Dots = "rounded" };
		using var picture = QrArt.Picture(code, style, logo, null, 4);
		Assert.True(Reads(picture, Text));
		var layout = QrArt.Layout(code, style, null, 4, Point.Empty);
		Assert.Equal((code.Size - 8) % 2, layout.LogoModules % 2);    // centred on the middle module
		Assert.Equal(Color.OrangeRed.ToArgb(), picture.GetPixel(layout.LogoBox.X + 2, layout.LogoBox.Y + layout.LogoBox.Height / 2).ToArgb());
	}

	[Fact]
	public void TheLayoutAddsFrameMarginAndCaption()
	{
		var code = Code();
		int side = code.Size;
		var none = QrArt.Layout(code, new QrStyle(), null, 1, Point.Empty);
		Assert.Equal(new Size(side, side), none.Whole.Size);
		var thick = QrArt.Layout(code, new QrStyle { Frame = "thick" }, "caption", 1, Point.Empty);
		Assert.Equal(side + 2 * (2 + 2), thick.Whole.Width);
		Assert.Equal(thick.Whole.Width + 4, thick.Whole.Height);
		Assert.Equal(thick.Code.Bottom - 1, thick.Caption.Top);
	}

	[Fact]
	public void PartsUnderThePointer()
	{
		var code = Code();
		var style = new QrStyle { Frame = "line" };
		var layout = QrArt.Layout(code, style, "hi", 4, Point.Empty);
		Assert.Equal("outside", QrArt.PartAt(code, style, layout, new Point(1, 1)));
		Assert.Equal("frame", QrArt.PartAt(code, style, layout, new Point(layout.Frame.X + 1, layout.Frame.Y + 20)));
		Assert.Equal("background", QrArt.PartAt(code, style, layout, new Point(layout.Code.X + 2, layout.Code.Y + 2)));
		Assert.Equal("corner", QrArt.PartAt(code, style, layout, new Point(layout.Code.X + 4 * 4 + 1, layout.Code.Y + 4 * 4 + 1)));
		Assert.Equal("caption", QrArt.PartAt(code, style, layout, new Point(layout.Caption.X + layout.Caption.Width / 2, layout.Caption.Bottom - 2)));
		Assert.Equal("", QrArt.PartAt(code, style, layout, new Point(-1, 5)));
		// a dark data module: the first one past the corner squares
		for (int y = 12; y < code.Size - 12; y++)
		{
			for (int x = 12; x < code.Size - 12; x++)
			{
				if (code.Modules[y, x])
				{
					Assert.Equal("dot", QrArt.PartAt(code, style, layout, new Point(layout.Code.X + x * 4 + 1, layout.Code.Y + y * 4 + 1)));
					return;
				}
			}
		}
	}

	[Fact]
	public void SvgIsWellFormedWithEveryPart()
	{
		var code = Code(level: 'H');
		using var logo = Logo();
		var style = new QrStyle { Dots = "rounded", Corners = "circle", Frame = "rounded", Logo = "logo.png" };
		QrPalette.All[3].ApplyTo(style);
		string svg = QrArt.Svg(code, style, logo, "Tom & Jerry <Wi-Fi>");
		var doc = XDocument.Parse(svg);
		XNamespace ns = "http://www.w3.org/2000/svg";
		Assert.NotEmpty(doc.Descendants(ns + "path"));
		Assert.Single(doc.Descendants(ns + "image"));
		Assert.Equal("Tom & Jerry <Wi-Fi>", doc.Descendants(ns + "text").Single().Value);
		Assert.Contains("fill=\"#166534\"", svg);    // the frame's colour
	}

	[Fact]
	public void ColoursAScannerMayNotRead()
	{
		Assert.Null(QrArt.ColourWarning(new QrStyle()));
		Assert.Contains("light dots", QrArt.ColourWarning(new QrStyle { DotColor = "#FFFFFF", Background = "#000000" }));
		Assert.Contains("low contrast", QrArt.ColourWarning(new QrStyle { DotColor = "#999999", Background = "#BBBBBB" }));
		foreach (var palette in QrPalette.All)
		{
			var style = new QrStyle();
			palette.ApplyTo(style);
			Assert.Null(QrArt.ColourWarning(style));
		}
	}

	[Fact]
	public void SettingsPutBackInRange()
	{
		var style = new QrStyle { Dots = "star", Frame = "wavy", DotColor = "red", Background = "#12345", LogoPercent = 90, Caption = null! };
		style.Check();
		Assert.Equal("square", style.Dots);
		Assert.Equal("none", style.Frame);
		Assert.Equal("#000000", style.DotColor);
		Assert.Equal("#FFFFFF", style.Background);
		Assert.Equal(30, style.LogoPercent);
		Assert.Equal("", style.Caption);
	}
}
