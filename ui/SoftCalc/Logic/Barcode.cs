// Barcode.cs - A text as a 1D barcode or a 2D code other than QR (round B, owner 2026-12-16)
//
// ZXing.Net (Apache-2.0) encodes, as for QR; the bars or modules come out as a
// QrCode so the window draws, styles, prints and keeps them the same way.
// Each kind's text is checked first, with the reason when it does not fit:
// EAN and UPC take digits and add their check digit (or check the one
// typed), Code 39 its own letters, ITF an even count of digits, Codabar
// digits and - $ : / . +; 1D codes take no Thai (the 2D ones do, as UTF-8).
//
// Height (owner 2026-12-16): a 1D code's bars a share of its width; a PDF417
// row a number of modules high; a Data Matrix square or a rectangle. Turned:
// the code drawn a quarter turn (clockwise), quiet zone and all.

using System.Text;
using ZXing;
using ZXing.Common;

namespace SoftCalc.Logic;

/// <summary>A code kind: its ZXing format, the name shown, and whether it is 2D.</summary>
internal sealed record BarcodeKind(string Format, string Name, bool Is2D);

/// <summary>A barcode made, or why not, and a word on what was done to the text (a check digit added).</summary>
internal sealed record BarcodeMade(QrCode? Code, string? Error, string? Note);

internal static class Barcode
{
	public const string Qr = "QR_CODE";
	private const int QuietBars = 10;    // modules of white each side of a 1D code
	private const int Quiet2D = 2;

	public static readonly BarcodeKind[] Kinds =
	{
		new("EAN_13", "EAN-13", false), new("EAN_8", "EAN-8", false), new("UPC_A", "UPC-A", false),
		new("UPC_E", "UPC-E", false), new("CODE_128", "Code 128", false), new("CODE_39", "Code 39", false),
		new("CODE_93", "Code 93", false), new("ITF", "ITF (Interleaved 2 of 5)", false), new("CODABAR", "Codabar", false),
		new("DATA_MATRIX", "Data Matrix", true), new("PDF_417", "PDF417", true), new("AZTEC", "Aztec", true),
	};

	public static BarcodeKind? Kind(string format) => Kinds.FirstOrDefault(kind => kind.Format == format);

	/// <summary>The kind a reader names (QrReader.FormatName), or null (QR, or a kind not made here).</summary>
	public static BarcodeKind? FromName(string? name) =>
		name == null ? null : Kinds.FirstOrDefault(kind => kind.Name == name || kind.Name.StartsWith(name + " "));

	/// <summary>The name of a format: a kind's name, else QR code.</summary>
	public static string Name(string format) => Kind(format)?.Name ?? "QR code";

	/// <summary>A text as a code of a kind with the options' height and turn.</summary>
	public static BarcodeMade Make(string text, QrOptions options)
	{
		var kind = Kind(options.Format);
		if (kind == null)
		{
			return new BarcodeMade(null, "Not a barcode kind: " + options.Format, null);
		}
		if (text.Length == 0)
		{
			return new BarcodeMade(null, $"Nothing to put in {Article(kind.Name)} {kind.Name}", null);
		}
		var (content, reads, note, error) = Check(kind, text);
		if (error != null)
		{
			return new BarcodeMade(null, error, null);
		}
		BitMatrix matrix;
		try
		{
			var hints = new Dictionary<EncodeHintType, object> { [EncodeHintType.MARGIN] = 0 };
			if (kind.Is2D)
			{
				hints[EncodeHintType.CHARACTER_SET] = "UTF-8";
			}
			if (kind.Format == "DATA_MATRIX")
			{
				hints[EncodeHintType.DATA_MATRIX_SHAPE] = options.Rectangle
					? ZXing.Datamatrix.Encoder.SymbolShapeHint.FORCE_RECTANGLE
					: ZXing.Datamatrix.Encoder.SymbolShapeHint.FORCE_SQUARE;
			}
			matrix = new MultiFormatWriter().encode(content, Enum.Parse<BarcodeFormat>(kind.Format), 0, 0, hints);
		}
		catch (Exception e) when (e is ArgumentException or WriterException or InvalidOperationException)
		{
			string why = kind.Format == "DATA_MATRIX" && options.Rectangle ? "too long for a rectangle; try Square"
				: e.Message.TrimEnd('.');
			return new BarcodeMade(null, $"Cannot make {Article(kind.Name)} {kind.Name}: {why}", null);
		}
		bool[,] modules = kind.Is2D ? Modules2D(kind, matrix, options) : Bars(matrix, options.BarHeight);
		int quiet = kind.Is2D ? Quiet2D : QuietBars, quietY = kind.Is2D ? Quiet2D : 2;
		if (options.Turned)
		{
			modules = Turn(modules);
			(quiet, quietY) = (quietY, quiet);
		}
		var code = new QrCode(modules, '-', 0, Encoding.UTF8.GetByteCount(content))
		{
			Format = kind.Format, QuietX = quiet, QuietY = quietY, Content = reads,
		};
		return new BarcodeMade(code, null, note);
	}

	//==================================================================
	//  The text each kind takes: what goes in, what a reader gives back, a note, or why not
	//==================================================================
	private static (string Content, string Reads, string? Note, string? Error) Check(BarcodeKind kind, string text)
	{
		if (!kind.Is2D && text.Any(c => c > 127))
		{
			return (text, text, null, $"{Capital(Article(kind.Name))} {kind.Name} takes no Thai or other letters past ASCII: choose 2D for them");
		}
		switch (kind.Format)
		{
			case "EAN_13":
				return Digits(kind, text, 12);
			case "EAN_8":
				return Digits(kind, text, 7);
			case "UPC_A":
				return Digits(kind, text, 11);
			case "UPC_E":
			{
				if (text.Length is 7 or 8 && text[0] is not ('0' or '1'))
				{
					return (text, text, null, "A UPC-E number starts with 0 or 1");
				}
				var digits = Digits(kind, text, 7);
				if (digits.Error != null)
				{
					return digits;
				}
				// a UPC-E's check digit is the one of its UPC-A form
				string full = UpcEToA(digits.Content[..7]);
				char check = CheckDigit(full);
				if (text.Length == 8 && text[7] != check)
				{
					return (text, text, null, $"The check digit should be {check}, not {text[7]}");
				}
				string whole = digits.Content[..7] + check;
				return (whole, whole, text.Length == 7 ? $"check digit {check} added" : null, null);
			}
			case "CODE_39":
			{
				const string Letters = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ-. $/+%";
				int bad = Bad(text, Letters);
				return bad < 0 ? (text, text, null, null)
					: (text, text, null, $"Code 39 takes A-Z, 0-9 and - . space $ / + %, not '{text[bad]}' (Code 128 takes small letters)");
			}
			case "CODE_93":
			{
				const string Letters = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ-. $/+%";
				int bad = Bad(text, Letters);
				return bad < 0 ? (text, text, null, null)
					: (text, text, null, $"Code 93 takes A-Z, 0-9 and - . space $ / + %, not '{text[bad]}' (Code 128 takes small letters)");
			}
			case "ITF":
				if (!text.All(char.IsAsciiDigit))
				{
					return (text, text, null, "ITF takes digits only");
				}
				return text.Length % 2 == 0 ? (text, text, null, null)
					: (text, text, null, $"ITF takes an even count of digits, not {text.Length} (ITF-14: 14)");
			case "CODABAR":
			{
				string inner = text.Length >= 2 && "ABCD".Contains(char.ToUpperInvariant(text[0]))
					&& "ABCD".Contains(char.ToUpperInvariant(text[^1])) ? text[1..^1] : text;
				int bad = Bad(inner, "0123456789-$:/.+");
				return bad < 0 ? (text.ToUpperInvariant(), inner, null, null)
					: (text, text, null, $"Codabar takes 0-9 and - $ : / . +, not '{inner[bad]}' (A-D only at the ends)");
			}
			default:
				return (text, text, null, null);
		}
	}

	// EAN or UPC: the digits without their check digit, or with it checked
	private static (string Content, string Reads, string? Note, string? Error) Digits(BarcodeKind kind, string text, int count)
	{
		if (!text.All(char.IsAsciiDigit))
		{
			return (text, text, null, $"{Capital(Article(kind.Name))} {kind.Name} takes digits only");
		}
		if (text.Length != count && text.Length != count + 1)
		{
			return (text, text, null, $"{Capital(Article(kind.Name))} {kind.Name} takes {count} digits, or {count + 1} with the check digit; not {text.Length}");
		}
		if (kind.Format == "UPC_E")
		{
			return (text, text, null, null);    // its check digit comes from the UPC-A form
		}
		char check = CheckDigit(text[..count]);
		if (text.Length == count + 1 && text[count] != check)
		{
			return (text, text, null, $"The check digit should be {check}, not {text[count]}");
		}
		string whole = text[..count] + check;
		return (whole, whole, text.Length == count ? $"check digit {check} added" : null, null);
	}

	/// <summary>The GS1 check digit of digits (EAN, UPC, ITF-14): weights 3 and 1 from the right.</summary>
	public static char CheckDigit(string digits)
	{
		int sum = 0;
		for (int i = 0; i < digits.Length; i++)
		{
			int weight = (digits.Length - i) % 2 == 1 ? 3 : 1;
			sum += (digits[i] - '0') * weight;
		}
		return (char)('0' + (10 - sum % 10) % 10);
	}

	// A UPC-E number (system digit and six) as its UPC-A form, without the check digit
	private static string UpcEToA(string e)
	{
		char system = e[0];
		string d = e[1..7];
		string body = d[5] switch
		{
			'0' or '1' or '2' => d[..2] + d[5] + "0000" + d[2..5],
			'3' => d[..3] + "00000" + d[3..5],
			'4' => d[..4] + "00000" + d[4],
			_ => d[..5] + "0000" + d[5],
		};
		return system + body;
	}

	//==================================================================
	//  Modules : 1D bars a share of the width high; PDF417 rows a number of modules high
	//==================================================================
	private static bool[,] Bars(BitMatrix row, int heightPercent)
	{
		int width = row.Width, height = Math.Max(8, (int)Math.Round(width * Math.Clamp(heightPercent, 5, 300) / 100.0));
		var modules = new bool[height + 4, width + 2 * QuietBars];
		for (int x = 0; x < width; x++)
		{
			if (!row[x, 0])
			{
				continue;
			}
			for (int y = 0; y < height; y++)
			{
				modules[y + 2, x + QuietBars] = true;
			}
		}
		return modules;
	}

	private static bool[,] Modules2D(BarcodeKind kind, BitMatrix matrix, QrOptions options)
	{
		// ZXing draws each PDF417 row 4 modules high: one in four, then the user's row height
		int step = kind.Format == "PDF_417" ? 4 : 1, repeat = kind.Format == "PDF_417" ? Math.Clamp(options.RowHeight, 1, 10) : 1;
		int rows = matrix.Height / step;
		var modules = new bool[rows * repeat + 2 * Quiet2D, matrix.Width + 2 * Quiet2D];
		for (int r = 0; r < rows; r++)
		{
			for (int x = 0; x < matrix.Width; x++)
			{
				if (!matrix[x, r * step])
				{
					continue;
				}
				for (int k = 0; k < repeat; k++)
				{
					modules[r * repeat + k + Quiet2D, x + Quiet2D] = true;
				}
			}
		}
		return modules;
	}

	/// <summary>Modules a quarter turn clockwise.</summary>
	public static bool[,] Turn(bool[,] modules)
	{
		int height = modules.GetLength(0), width = modules.GetLength(1);
		var turned = new bool[width, height];
		for (int y = 0; y < height; y++)
		{
			for (int x = 0; x < width; x++)
			{
				turned[x, height - 1 - y] = modules[y, x];
			}
		}
		return turned;
	}

	// The first letter not in a set, or -1
	private static int Bad(string text, string letters)
	{
		for (int i = 0; i < text.Length; i++)
		{
			if (!letters.Contains(text[i]))
			{
				return i;
			}
		}
		return -1;
	}

	private static string Article(string name) => "AEIOU".Contains(name[0]) ? "an" : "a";

	private static string Capital(string word) => char.ToUpperInvariant(word[0]) + word[1..];
}
