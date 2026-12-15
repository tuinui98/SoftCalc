// QrStoreTests.cs - QR codes kept in SoftCalc: qr-codes.json and qr-images\ (round 8; Persistence/QrStore.cs)

using System.Drawing;
using System.Drawing.Imaging;
using SoftCalc.Logic;
using SoftCalc.Persistence;

namespace SoftCalc.Tests;

public sealed class QrStoreTests : IDisposable
{
	private readonly string _dir = Path.Combine(Path.GetTempPath(), "softcalc-qr-" + Guid.NewGuid().ToString("N"));

	public QrStoreTests() => Directory.CreateDirectory(_dir);

	public void Dispose()
	{
		try
		{
			Directory.Delete(_dir, true);
		}
		catch (IOException)
		{
		}
	}

	private string Picture(string name, Color colour)
	{
		string path = Path.Combine(_dir, name);
		using var bitmap = new Bitmap(16, 16);
		using (var g = Graphics.FromImage(bitmap))
		{
			g.Clear(colour);
		}
		bitmap.Save(path, ImageFormat.Png);
		return path;
	}

	[Fact]
	public void KeptCodesComeBackWithTheirPictures()
	{
		string logo = Picture("logo.png", Color.Red), sticker = Picture("sticker.png", Color.Blue);
		var store = new QrStore(_dir);
		var style = new QrStyle { Logo = logo, Dots = "circle", TopCaption = "Scan", Font = "Georgia" };
		style.Stickers.Add(new QrSticker { Image = sticker, X = 0.1, Y = 0.1 });
		style.Stickers.Add(new QrSticker { Icon = "fill/wifi", Color = "#123456" });
		var options = new QrOptions('H', 3, (int[])QrOptions.StandardWeights.Clone(), 7);
		var saved = store.Add("Home", "WIFI:T:WPA;S:Home;P:x;;", options, style);
		File.Delete(logo);    // the kept code has its own copy
		File.Delete(sticker);

		var again = new QrStore(_dir);
		var back = Assert.Single(again.File.Codes);
		Assert.Equal((saved.Id, "Home", 'H', 3, 7), (back.Id, back.Name, back.Level!.Value, back.Mask!.Value, back.Version!.Value));
		Assert.Equal(("circle", "Scan", "Georgia"), (back.Style.Dots, back.Style.TopCaption, back.Style.Font));
		Assert.StartsWith(again.ImagesPath, back.Style.Logo);
		Assert.True(File.Exists(back.Style.Logo));
		Assert.True(File.Exists(back.Style.Stickers[0].Image));
		Assert.Equal("#123456", back.Style.Stickers[1].Color);
		Assert.Equal(2, Directory.GetFiles(again.ImagesPath).Length);
		Assert.Same(back.Style.Stickers, back.Style.Stickers);
		Assert.NotSame(style.Stickers, saved.Style.Stickers);    // a copy is kept, not the window's style
	}

	[Fact]
	public void UpdateRenameDuplicateDeleteAndPrune()
	{
		string logo = Picture("logo.png", Color.Green);
		var store = new QrStore(_dir);
		var options = QrOptions.Auto;
		var first = store.Add("One", "1", options, new QrStyle { Logo = logo });
		var second = store.Add("Two", "2", options, new QrStyle());
		Assert.Equal(new[] { "Two", "One" }, store.File.Codes.Select(c => c.Name));    // the newest first
		store.Update(second, "22", options with { Level = 'Q' }, new QrStyle { Frame = "line" });
		store.Rename(first, "Uno");
		var copy = store.Duplicate(first, "Uno (copy)");
		Assert.Equal(new[] { "Two", "Uno", "Uno (copy)" }, store.File.Codes.Select(c => c.Name));
		Assert.NotSame(first.Style, copy.Style);
		var again = new QrStore(_dir);
		Assert.Equal(("22", 'Q', "line"), (again.Find(second.Id)!.Text, again.Find(second.Id)!.Level!.Value, again.Find(second.Id)!.Style.Frame));
		store.Delete(first);
		Assert.Single(Directory.GetFiles(store.ImagesPath));    // the copy still uses the logo
		store.Delete(copy);
		Assert.Empty(Directory.GetFiles(store.ImagesPath));    // no kept code uses it now
		Assert.Single(new QrStore(_dir).File.Codes);
	}

	[Fact]
	public void ABrokenFileIsKeptAsBak()
	{
		File.WriteAllText(Path.Combine(_dir, "qr-codes.json"), "{ not json");
		var store = new QrStore(_dir);
		Assert.Empty(store.File.Codes);
		Assert.True(File.Exists(Path.Combine(_dir, "qr-codes.json.bak")));
		File.WriteAllText(Path.Combine(_dir, "qr-codes.json"),
			"{\"Codes\":[{\"Id\":\"a\",\"Name\":\"x\",\"Text\":\"t\",\"Level\":\"Z\",\"Version\":99,\"Mask\":9,\"Style\":{\"Space\":50}}]}");
		var odd = Assert.Single(new QrStore(_dir).File.Codes);
		Assert.Equal((null, null, null, 10), (odd.Level, odd.Version, odd.Mask, odd.Style.Space));
	}
}
