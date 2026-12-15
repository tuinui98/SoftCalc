// QrReaderTests.cs - Codes read from pictures, and their kinds (owner 2026-12-08; Logic/QrReader.cs)

using System.Drawing;
using SoftCalc.Logic;

namespace SoftCalc.Tests;

public class QrReaderTests
{
	// A screen-clip-like picture: grey around, each code at its place
	private static Bitmap Clip(int width, int height, params (string Text, int X, int Y, int Scale)[] codes)
	{
		var picture = new Bitmap(width, height);
		using var g = Graphics.FromImage(picture);
		g.Clear(Color.FromArgb(240, 240, 240));
		foreach (var (text, x, y, scale) in codes)
		{
			using var code = QrCode.Make(text).Code!.Picture(scale);
			g.DrawImage(code, x, y);
		}
		return picture;
	}

	[Fact]
	public void ReadsACodeInAClip()
	{
		using var picture = Clip(400, 300, ("สวัสดี 12.5 บาท", 60, 40, 4));
		var found = Assert.Single(QrReader.Read(picture));
		Assert.Equal("สวัสดี 12.5 บาท", found.Text);
		Assert.Equal(QrKind.Text, found.Kind);
	}

	[Fact]
	public void ReadsSeveralCodesTopToBottom()
	{
		using var picture = Clip(700, 700, ("second", 380, 380, 5), ("first", 20, 20, 5));
		Assert.Equal(["first", "second"], QrReader.Read(picture).Select(f => f.Text));
	}

	[Fact]
	public void ReadsLightOnDark()
	{
		using var picture = Clip(300, 300, ("inverted 1", 40, 40, 5));
		for (int y = 0; y < picture.Height; y++)
		{
			for (int x = 0; x < picture.Width; x++)
			{
				var c = picture.GetPixel(x, y);
				picture.SetPixel(x, y, Color.FromArgb(255 - c.R, 255 - c.G, 255 - c.B));
			}
		}
		Assert.Equal("inverted 1", Assert.Single(QrReader.Read(picture)).Text);
	}

	[Fact]
	public void NoCodeNothingFound()
	{
		using var picture = Clip(200, 200);
		Assert.Empty(QrReader.Read(picture));
	}

	[Theory]
	[InlineData("https://example.com/a?b=1", "Link")]
	[InlineData("2*(5+1) = 12", "Text")]
	[InlineData("WIFI:T:WPA;S:Home;P:secret;;", "Wifi")]
	[InlineData("mailto:someone@example.com", "Email")]
	[InlineData("tel:+6621234567", "Phone")]
	[InlineData("SMSTO:+6621234567:hello", "Sms")]
	[InlineData("BEGIN:VCARD\nVERSION:3.0\nFN:A Person\nEND:VCARD", "Contact")]
	[InlineData("BEGIN:VEVENT\nSUMMARY:Meet\nDTSTART:20261210T100000Z\nEND:VEVENT", "Event")]
	[InlineData("geo:13.7563,100.5018", "Place")]
	[InlineData("00020101021129370016A000000677010111011300668123456785802TH530376463041234", "Payment")]
	public void Kinds(string text, string kind)
	{
		Assert.Equal(kind, QrReader.Kind(text).Kind.ToString());
	}

	[Theory]
	[InlineData("a=5\r\nf(x) = x^2+a\r\n", true)]
	[InlineData("a=5\nb = 2", true)]
	[InlineData("[Graph]\nx^2+y^2=4\n", true)]
	[InlineData("a=5\r\n[Graph]\r\ny=x^2\r\n", true)]
	[InlineData("2*(5+1) = 12", false)]
	[InlineData("hello", false)]
	[InlineData("a=5\nhello", false)]
	[InlineData("a==5", false)]
	[InlineData("", false)]
	public void DefinitionsToAdd(string text, bool definitions)
	{
		Assert.Equal(definitions, SoftCalc.UI.QrWindow.Definitions(text) != null);
	}

	[Fact]
	public void WindowPicksHistoryLinesAndHasItsHelpTopic()
	{
		// owner 2026-12-09: History and Result became a list of History lines and a choice of what to send
		var entries = new List<SoftCalc.UI.HistoryEntry>
		{
			new("result", "2*(5+1)", "2*(5+1)", "12"),
			new("definition", "a=5", "a=5", "5"),
			new("result", "a+1", "a+1", "6"),
		};
		using var window = new SoftCalc.UI.QrWindow(() => entries, new SoftCalc.Persistence.QrPrefs());
		Assert.Equal("data-files", SoftCalc.UI.HelpWindow.TopicFor(window));
		Assert.Equal("14-data-files", HelpTopics.Find("data-files").Id);
		window.ShowEntry(entries[0], SoftCalc.UI.QrWindow.LinePart.Line);
		Assert.Equal("2*(5+1)", window.TextShown);
		window.ShowEntry(entries[0], SoftCalc.UI.QrWindow.LinePart.Whole);
		Assert.Equal("2*(5+1) = 12", window.TextShown);
		Assert.Equal("2*(5+1) = 12", window.LinePicked);
		window.ShowEntry(entries[2], SoftCalc.UI.QrWindow.LinePart.Result);
		Assert.Equal("6", window.TextShown);
		Assert.Equal("a+1 = 6", window.LinePicked);
		window.ShowText("typed");
		Assert.Equal("typed", window.TextShown);
		Assert.Null(window.LinePicked);
	}

	[Fact]
	public void WifiNameAndPassword()
	{
		var found = QrReader.Kind(QrPayload.Wifi("บ้าน 5G", "a;b", WifiSecurity.Wpa, false));
		Assert.Equal("บ้าน 5G", found.Network);
		Assert.Equal("a;b", found.Password);
		Assert.Null(QrReader.Kind(QrPayload.Wifi("Cafe", "", WifiSecurity.None, false)).Password);
	}
}
