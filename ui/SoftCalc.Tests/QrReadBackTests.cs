// QrReadBackTests.cs - A QR code read from a picture gives back its own modules, level and mask (owner 2026-12-21)

using System.Drawing;
using SoftCalc.Logic;

namespace SoftCalc.Tests;

public class QrReadBackTests
{
	[Theory]
	[InlineData("hello", 'L', 0)]
	[InlineData("https://example.com/a/b?c=d", 'M', 3)]
	[InlineData("สวัสดี SoftCalc 12345", 'Q', 5)]
	[InlineData("WIFI:T:WPA;S:home;P:secret;;", 'H', 7)]
	public void ReadsTheCodeAsMade(string text, char level, int mask)
	{
		var made = QrCode.Make(text, new QrOptions(level, mask, QrOptions.StandardWeights)).Code!;
		using var picture = made.Picture(6);
		var read = Assert.Single(QrReader.Read(picture)).Read;
		Assert.NotNull(read);
		Assert.Equal(level, read.Level);
		Assert.Equal(mask, read.Mask);
		Assert.Equal(made.Version, read.Version);
		var again = read.Code(text);
		Assert.Equal(made.Width, again.Width);
		for (int y = 0; y < made.Height; y++)
		{
			for (int x = 0; x < made.Width; x++)
			{
				Assert.Equal(made.Modules[y, x], again.Modules[y, x]);
			}
		}
	}

	[Fact]
	public void ReadsEachOfTwoCodes()
	{
		var one = QrCode.Make("first code", new QrOptions('L', 1, QrOptions.StandardWeights)).Code!;
		var two = QrCode.Make("second code", new QrOptions('H', 6, QrOptions.StandardWeights)).Code!;
		using var a = one.Picture(6);
		using var b = two.Picture(6);
		using var both = new Bitmap(a.Width + b.Width + 40, Math.Max(a.Height, b.Height));
		using (var g = Graphics.FromImage(both))
		{
			g.Clear(Color.White);
			g.DrawImage(a, 0, 0);
			g.DrawImage(b, a.Width + 40, 0);
		}
		var found = QrReader.Read(both);
		Assert.Equal(2, found.Count);
		Assert.Equal((char?)'L', found.Single(f => f.Text == "first code").Read?.Level);
		Assert.Equal(6, found.Single(f => f.Text == "second code").Read?.Mask);
	}
}
