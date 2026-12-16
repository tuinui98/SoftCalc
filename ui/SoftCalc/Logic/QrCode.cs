// QrCode.cs - A text as a QR code's modules and as a picture (owner 2026-12-03)
//
// ZXing.Net (Apache-2.0) encodes (owner 2026-12-08: one library to make and
// read codes, and it lets a mask be chosen later); SoftCalc draws the modules
// itself, dark on white with the 4-module quiet zone, in every theme. Level
// M, or L when M cannot hold the text; the text goes as UTF-8 (Thai too),
// without an ECI mark, as before. Too long for L: an error naming the bytes,
// as the engine's `:qr` says it (qr.py).
//
// Mask and level (owner 2026-12-14): the level Auto (M, else L) or L/M/Q/H;
// the mask Auto or 0-7. Every mask is scored by the four penalty rules
// (ZXing's MaskUtil: N1 runs of 5+, N2 2x2 blocks, N3 finder-like runs, N4
// dark away from 50%), each scaled by the user's weight over the standard's
// (3, 3, 40, 10); Auto takes the lowest total, the lowest mask on a tie, so
// the standard weights pick as ZXing does. A mask does not change the size.
//
// Barcodes (round B, owner 2026-12-16): the options' Format another kind,
// made by Barcode.cs as a QrCode too: its modules a rectangle, its own quiet
// zone, no level, version or mask, and the text a reader gives back.

using System.Drawing;
using System.Drawing.Imaging;
using System.Text;
using ZXing;
using ZXing.QrCode.Internal;

namespace SoftCalc.Logic;

/// <summary>How to make a code: Level null for Auto (M, else L), Mask null for Auto, the four penalty weights,
/// Version null for the smallest that holds the text.</summary>
internal sealed record QrOptions(char? Level, int? Mask, int[] Weights, int? Version = null)
{
	public static readonly int[] StandardWeights = { 3, 3, 40, 10 };    // N1, N2, N3, N4 in the standard
	public static readonly QrOptions Auto = new(null, null, StandardWeights);

	public string Format { get; init; } = Barcode.Qr;    // a ZXing format name; another kind is a barcode
	public int BarHeight { get; init; } = 40;    // a 1D code's bars, percent of its width
	public int RowHeight { get; init; } = 3;    // a PDF417 row, modules
	public bool Rectangle { get; init; }    // a Data Matrix a rectangle, else square
	public bool Turned { get; init; }    // a barcode a quarter turn
	public bool IsQr => Format == Barcode.Qr;
}

/// <summary>One mask's score: the four rules' penalties as the standard counts them, the share of dark modules
/// in percent, and the total by the weights used.</summary>
internal sealed record MaskScore(int Mask, int N1, int N2, int N3, int N4, double Dark, double Total);

/// <summary>A code made, or why not, with the eight masks' scores and the mask Auto takes (a barcode: none), and
/// a word on what was done to the text.</summary>
internal sealed record QrMade(QrCode? Code, string? Error, IReadOnlyList<MaskScore> Scores, int AutoMask, string? Note = null);

internal sealed record QrCode(bool[,] Modules, char Level, int Version, int Bytes, int Mask = -1)
{
	public const int MaxBytes = 2953;    // version 40, level L, byte mode
	private const int QuietZone = 4;    // white modules around the code

	public string Format { get; init; } = Barcode.Qr;
	public int QuietX { get; init; } = QuietZone;    // white modules left and right
	public int QuietY { get; init; } = QuietZone;    // white modules above and below
	public string? Content { get; init; }    // what a reader gives back when not the text (a check digit added)
	public bool IsQr => Format == Barcode.Qr;

	/// <summary>The modules across, quiet zone included.</summary>
	public int Size => Modules.GetLength(1);
	public int Width => Modules.GetLength(1);
	public int Height => Modules.GetLength(0);

	/// <summary>The code's own width in modules, no quiet zone.</summary>
	public int Span => Width - 2 * QuietX;

	/// <summary>The code for a text, or the reason there is none (level Auto, mask Auto).</summary>
	public static (QrCode? Code, string? Error) Make(string text)
	{
		var made = Make(text, QrOptions.Auto);
		return (made.Code, made.Error);
	}

	/// <summary>The code for a text with a level, a mask and penalty weights, and every mask's score.</summary>
	public static QrMade Make(string text, QrOptions options)
	{
		if (!options.IsQr)
		{
			var barcode = Barcode.Make(text, options);
			return new QrMade(barcode.Code, barcode.Error, Array.Empty<MaskScore>(), -1, barcode.Note);
		}
		int bytes = Encoding.UTF8.GetByteCount(text);
		if (text.Length == 0)
		{
			return new QrMade(null, "Nothing to put in a QR code", Array.Empty<MaskScore>(), -1);
		}
		char[] letters = options.Level is char chosen ? new[] { chosen } : new[] { 'M', 'L' };
		foreach (char letter in letters)
		{
			var level = EcLevel(letter);
			ZXing.QrCode.Internal.QRCode first;
			try
			{
				first = ZXing.QrCode.Internal.Encoder.encode(text, level, Hints(null, options.Version));
			}
			catch (WriterException)
			{
				continue;    // level L next, or too long
			}
			//==================================================================
			//  BLOCK 1 — Masks : the same text, version and level under each mask
			//==================================================================
			int version = first.Version.VersionNumber;
			var matrices = new ByteMatrix[8];
			var scores = new MaskScore[8];
			for (int mask = 0; mask < 8; mask++)
			{
				var matrix = mask == first.MaskPattern ? first.Matrix
					: ZXing.QrCode.Internal.Encoder.encode(text, level, Hints(mask, version)).Matrix;
				matrices[mask] = matrix;
				scores[mask] = Score(mask, matrix, options.Weights);
			}
			int auto = scores.OrderBy(score => score.Total).ThenBy(score => score.Mask).First().Mask;
			int used = options.Mask is int picked and >= 0 and < 8 ? picked : auto;
			// end BLOCK 1
			var data = matrices[used];
			int size = data.Width + 2 * QuietZone;
			var modules = new bool[size, size];
			for (int y = 0; y < data.Height; y++)
			{
				for (int x = 0; x < data.Width; x++)
				{
					modules[y + QuietZone, x + QuietZone] = data[x, y] == 1;
				}
			}
			return new QrMade(new QrCode(modules, letter, version, bytes, used), null, scores, auto);
		}
		if (options.Version is int asked && Make(text, options with { Version = null }).Code is { } smallest)
		{
			return new QrMade(null, $"Too long for version {asked} ({bytes} bytes; version {smallest.Version} or larger at level {smallest.Level})",
				Array.Empty<MaskScore>(), -1);
		}
		string error = options.Level is char named and not 'L'
			? $"Too long for a QR code at level {named} ({bytes} bytes; a lower level holds more)"
			: $"Too long for a QR code ({bytes} of {MaxBytes} bytes)";
		return new QrMade(null, error, Array.Empty<MaskScore>(), -1);
	}

	private static ErrorCorrectionLevel EcLevel(char letter) => letter switch
	{
		'L' => ErrorCorrectionLevel.L,
		'Q' => ErrorCorrectionLevel.Q,
		'H' => ErrorCorrectionLevel.H,
		_ => ErrorCorrectionLevel.M,
	};

	private static Dictionary<EncodeHintType, object> Hints(int? mask, int? version)
	{
		var hints = new Dictionary<EncodeHintType, object>
		{
			[EncodeHintType.CHARACTER_SET] = "UTF-8",
			[EncodeHintType.DISABLE_ECI] = true,
		};
		if (mask is int m)
		{
			hints[EncodeHintType.QR_MASK_PATTERN] = m;
		}
		if (version is int v)
		{
			hints[EncodeHintType.QR_VERSION] = v;
		}
		return hints;
	}

	// A mask's four penalties as the standard counts them, and the total by the weights given
	private static MaskScore Score(int mask, ByteMatrix matrix, int[] weights)
	{
		int n1 = MaskUtil.applyMaskPenaltyRule1(matrix), n2 = MaskUtil.applyMaskPenaltyRule2(matrix);
		int n3 = MaskUtil.applyMaskPenaltyRule3(matrix), n4 = MaskUtil.applyMaskPenaltyRule4(matrix);
		int dark = 0;
		for (int y = 0; y < matrix.Height; y++)
		{
			for (int x = 0; x < matrix.Width; x++)
			{
				dark += matrix[x, y] == 1 ? 1 : 0;
			}
		}
		var std = QrOptions.StandardWeights;
		double total = n1 * (double)weights[0] / std[0] + n2 * (double)weights[1] / std[1]
			+ n3 * (double)weights[2] / std[2] + n4 * (double)weights[3] / std[3];
		return new MaskScore(mask, n1, n2, n3, n4, 100.0 * dark / (matrix.Width * matrix.Height), Math.Round(total, 2));
	}

	/// <summary>The code as a picture, scale pixels a module, quiet zone included.</summary>
	public Bitmap Picture(int scale)
	{
		var picture = new Bitmap(Width * scale, Height * scale, PixelFormat.Format24bppRgb);
		using var g = Graphics.FromImage(picture);
		Paint(g, new Rectangle(0, 0, picture.Width, picture.Height));
		return picture;
	}

	/// <summary>The code as an SVG picture, one unit a module, quiet zone included: it prints sharp at any
	/// size. A dark run in a row is one rectangle of the path.</summary>
	public string Svg()
	{
		var path = new StringBuilder();
		for (int y = 0; y < Height; y++)
		{
			for (int x = 0; x < Width; x++)
			{
				if (!Modules[y, x] || (x > 0 && Modules[y, x - 1]))
				{
					continue;
				}
				int run = 1;
				while (x + run < Width && Modules[y, x + run])
				{
					run++;
				}
				path.Append($"M{x} {y}h{run}v1h-{run}z");
			}
		}
		return $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {Width} {Height}\" width=\"{Width * 10}\" height=\"{Height * 10}\" "
			+ $"shape-rendering=\"crispEdges\">\n<rect width=\"{Width}\" height=\"{Height}\" fill=\"#fff\"/>\n"
			+ $"<path fill=\"#000\" d=\"{path}\"/>\n</svg>\n";
	}

	/// <summary>Draws the code centred in an area, whole pixels a module so it stays sharp.</summary>
	public void Paint(Graphics g, Rectangle area)
	{
		int scale = Math.Max(1, Math.Min(area.Width / Width, area.Height / Height));
		int left = area.Left + (area.Width - Width * scale) / 2, top = area.Top + (area.Height - Height * scale) / 2;
		g.FillRectangle(Brushes.White, left, top, Width * scale, Height * scale);
		for (int y = 0; y < Height; y++)
		{
			for (int x = 0; x < Width; x++)
			{
				if (Modules[y, x])
				{
					g.FillRectangle(Brushes.Black, left + x * scale, top + y * scale, scale, scale);
				}
			}
		}
	}
}
