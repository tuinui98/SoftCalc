// QrCode.cs - A text as a QR code's modules and as a picture (owner 2026-12-03)
//
// QRCoder (MIT) encodes; SoftCalc draws the modules itself, dark on white
// with the 4-module quiet zone, in every theme. Level M, or L when M cannot
// hold the text; the text goes as UTF-8 (Thai too). Too long for L: an
// error naming the bytes, as the engine's `:qr` says it (qr.py).

using System.Drawing;
using System.Drawing.Imaging;
using System.Text;
using QRCoder;
using QRCoder.Exceptions;

namespace SoftCalc.Logic;

internal sealed record QrCode(bool[,] Modules, char Level, int Version, int Bytes)
{
	public const int MaxBytes = 2953;    // version 40, level L, byte mode

	public int Size => Modules.GetLength(0);

	/// <summary>The code for a text, or the reason there is none.</summary>
	public static (QrCode? Code, string? Error) Make(string text)
	{
		int bytes = Encoding.UTF8.GetByteCount(text);
		if (text.Length == 0)
		{
			return (null, "Nothing to put in a QR code");
		}
		foreach (var (level, letter) in new[] { (QRCodeGenerator.ECCLevel.M, 'M'), (QRCodeGenerator.ECCLevel.L, 'L') })
		{
			try
			{
				using var data = QRCodeGenerator.GenerateQrCode(text, level, forceUtf8: true);
				var rows = data.ModuleMatrix;
				var modules = new bool[rows.Count, rows.Count];
				for (int y = 0; y < rows.Count; y++)
				{
					for (int x = 0; x < rows.Count; x++)
					{
						modules[y, x] = rows[y][x];
					}
				}
				return (new QrCode(modules, letter, data.Version, bytes), null);
			}
			catch (DataTooLongException)
			{
				// level L next, or too long
			}
		}
		return (null, $"Too long for a QR code ({bytes} of {MaxBytes} bytes)");
	}

	/// <summary>The code as a picture, scale pixels a module, quiet zone included.</summary>
	public Bitmap Picture(int scale)
	{
		var picture = new Bitmap(Size * scale, Size * scale, PixelFormat.Format24bppRgb);
		using var g = Graphics.FromImage(picture);
		Paint(g, new Rectangle(0, 0, picture.Width, picture.Height));
		return picture;
	}

	/// <summary>The code as an SVG picture, one unit a module, quiet zone included: it prints sharp at any
	/// size. A dark run in a row is one rectangle of the path.</summary>
	public string Svg()
	{
		var path = new StringBuilder();
		for (int y = 0; y < Size; y++)
		{
			for (int x = 0; x < Size; x++)
			{
				if (!Modules[y, x] || (x > 0 && Modules[y, x - 1]))
				{
					continue;
				}
				int run = 1;
				while (x + run < Size && Modules[y, x + run])
				{
					run++;
				}
				path.Append($"M{x} {y}h{run}v1h-{run}z");
			}
		}
		return $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {Size} {Size}\" width=\"{Size * 10}\" height=\"{Size * 10}\" "
			+ $"shape-rendering=\"crispEdges\">\n<rect width=\"{Size}\" height=\"{Size}\" fill=\"#fff\"/>\n"
			+ $"<path fill=\"#000\" d=\"{path}\"/>\n</svg>\n";
	}

	/// <summary>Draws the code centred in an area, whole pixels a module so it stays sharp.</summary>
	public void Paint(Graphics g, Rectangle area)
	{
		int scale = Math.Max(1, Math.Min(area.Width, area.Height) / Size);
		int left = area.Left + (area.Width - Size * scale) / 2, top = area.Top + (area.Height - Size * scale) / 2;
		g.FillRectangle(Brushes.White, left, top, Size * scale, Size * scale);
		for (int y = 0; y < Size; y++)
		{
			for (int x = 0; x < Size; x++)
			{
				if (Modules[y, x])
				{
					g.FillRectangle(Brushes.Black, left + x * scale, top + y * scale, scale, scale);
				}
			}
		}
	}
}
