// QrCode.cs - A text as a QR code's modules and as a picture (owner 2026-12-03)
//
// ZXing.Net (Apache-2.0) encodes (owner 2026-12-08: one library to make and
// read codes, and it lets a mask be chosen later); SoftCalc draws the modules
// itself, dark on white with the 4-module quiet zone, in every theme. Level
// M, or L when M cannot hold the text; the text goes as UTF-8 (Thai too),
// without an ECI mark, as before. Too long for L: an error naming the bytes,
// as the engine's `:qr` says it (qr.py).

using System.Drawing;
using System.Drawing.Imaging;
using System.Text;
using ZXing;
using ZXing.QrCode.Internal;

namespace SoftCalc.Logic;

internal sealed record QrCode(bool[,] Modules, char Level, int Version, int Bytes)
{
	public const int MaxBytes = 2953;    // version 40, level L, byte mode
	private const int QuietZone = 4;    // white modules around the code

	public int Size => Modules.GetLength(0);

	/// <summary>The code for a text, or the reason there is none.</summary>
	public static (QrCode? Code, string? Error) Make(string text)
	{
		int bytes = Encoding.UTF8.GetByteCount(text);
		if (text.Length == 0)
		{
			return (null, "Nothing to put in a QR code");
		}
		foreach (var (level, letter) in new[] { (ErrorCorrectionLevel.M, 'M'), (ErrorCorrectionLevel.L, 'L') })
		{
			var hints = new Dictionary<EncodeHintType, object>
			{
				[EncodeHintType.CHARACTER_SET] = "UTF-8",
				[EncodeHintType.DISABLE_ECI] = true,
			};
			ZXing.QrCode.Internal.QRCode data;
			try
			{
				data = ZXing.QrCode.Internal.Encoder.encode(text, level, hints);
			}
			catch (WriterException)
			{
				continue;    // level L next, or too long
			}
			int size = data.Matrix.Width + 2 * QuietZone;
			var modules = new bool[size, size];
			for (int y = 0; y < data.Matrix.Height; y++)
			{
				for (int x = 0; x < data.Matrix.Width; x++)
				{
					modules[y + QuietZone, x + QuietZone] = data.Matrix[x, y] == 1;
				}
			}
			return (new QrCode(modules, letter, data.Version.VersionNumber, bytes), null);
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
