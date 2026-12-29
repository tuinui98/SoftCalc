// QrReader.cs - QR codes and barcodes read from a picture, and what kind of text each holds (owner 2026-12-08, round 2)
//
// ZXing.Net (Apache-2.0) finds every QR code in a picture (a screen clip on
// the clipboard, or a picture file), light-on-dark ones too. Since
// 2026-12-16 (owner, barcodes round A) the other kinds too: EAN-13, EAN-8,
// UPC-A, UPC-E, Code 128, Code 39, Code 93, ITF, Codabar, GS1 DataBar,
// Data Matrix, PDF417, Aztec, MaxiCode. Not MSI or Plessey: ZXing finds
// them in pictures that hold none. A product number says the GS1 office
// that gave it out (Gs1Prefix.cs), not where the goods were made. Kind tells a
// link, a Wi-Fi network, an e-mail, a phone number, a contact, an event,
// a place and a payment code (EMVCo, such as PromptPay) from plain text,
// with ZXing's parsers; nothing is opened or joined by reading. With
// nothing found, a second look for a small code of thin strokes, as a
// handwritten one (QrGrid.cs, owner 2026-12-29).

using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using ZXing;
using ZXing.Client.Result;
using ZXing.Common;

namespace SoftCalc.Logic;

internal enum QrKind
{
	Text,
	Link,
	Wifi,
	Email,
	Phone,
	Sms,
	Contact,
	Event,
	Place,
	Payment,
}

/// <summary>A code's text and what it holds; Wifi's name and password when it is a network; Format the
/// barcode's kind ("EAN-13") or null for a QR code.</summary>
internal sealed record QrFound(string Text, QrKind Kind, string Label, string? Network = null, string? Password = null,
	string? Format = null, QrAsRead? Read = null);

internal static class QrReader
{
	/// <summary>The barcode kinds read besides QR.</summary>
	public static readonly BarcodeFormat[] Others =
	[
		BarcodeFormat.EAN_13, BarcodeFormat.EAN_8, BarcodeFormat.UPC_A, BarcodeFormat.UPC_E,
		BarcodeFormat.CODE_128, BarcodeFormat.CODE_39, BarcodeFormat.CODE_93, BarcodeFormat.ITF, BarcodeFormat.CODABAR,
		BarcodeFormat.RSS_14, BarcodeFormat.RSS_EXPANDED,
		BarcodeFormat.DATA_MATRIX, BarcodeFormat.PDF_417, BarcodeFormat.AZTEC, BarcodeFormat.MAXICODE,
	];

	private static readonly BarcodeFormat[][] Families =
	[
		Others.Where(f => f is not (BarcodeFormat.DATA_MATRIX or BarcodeFormat.PDF_417 or BarcodeFormat.AZTEC
			or BarcodeFormat.MAXICODE)).ToArray(),    // the 1D kinds
		[BarcodeFormat.DATA_MATRIX], [BarcodeFormat.PDF_417], [BarcodeFormat.AZTEC], [BarcodeFormat.MAXICODE],
	];

	/// <summary>The texts of the QR codes and barcodes in a picture, top to bottom, left to right; none when there
	/// is no code. thin: also look for a small code of thin strokes; not when asking whether a code made here
	/// scans, as other readers may not.</summary>
	public static List<QrFound> Read(Bitmap picture, bool thin = true)
	{
		var (gray, width, height) = Gray(picture);
		var symbols = new Dictionary<string, QrAsRead>();    // each QR code's own modules (QrReadBack)
		var found = Rounds(gray, width, height, symbols);
		if (found.Count == 0)
		{
			for (int i = 0; i < gray.Length; i++)
			{
				gray[i] = (byte)(255 - gray[i]);    // light on dark
			}
			found = Rounds(gray, width, height, symbols);
		}
		// a small picture (a screen region) read again at twice the size: a shrunk Data Matrix reads then
		if ((long)picture.Width * picture.Height <= 1_000_000)
		{
			using var twice = new Bitmap(picture.Width * 2, picture.Height * 2);
			using (var g = Graphics.FromImage(twice))
			{
				g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
				g.DrawImage(picture, 0, 0, twice.Width, twice.Height);
			}
			var (big, bigWidth, bigHeight) = Gray(twice);
			foreach (var result in Rounds(big, bigWidth, bigHeight, symbols))
			{
				if (!found.Any(f => f.Text == result.Text && f.BarcodeFormat == result.BarcodeFormat))
				{
					var points = result.ResultPoints ?? [];
					for (int i = 0; i < points.Length; i++)
					{
						points[i] = new ResultPoint(points[i].X / 2, points[i].Y / 2);
					}
					found.Add(result);
				}
			}
		}
		if (found.Count == 0 && thin)
		{
			found = Thin(picture, symbols);
		}
		// chance runs of a QR code's modules can read as a barcode, a UPC-E most often (owner 2026-12-29)
		var squares = found.Where(r => r.BarcodeFormat == BarcodeFormat.QR_CODE).ToList();
		found.RemoveAll(r => r.BarcodeFormat != BarcodeFormat.QR_CODE
			&& squares.Any(qr => MiddleInside(r, qr, symbols.GetValueOrDefault(qr.Text)?.Version)));
		return found
			.OrderBy(r => r.ResultPoints is { Length: > 0 } points ? points.Min(p => p.Y) : 0)
			.ThenBy(r => r.ResultPoints is { Length: > 0 } points ? points.Min(p => p.X) : 0)
			.Select(r => Kind(r.Text, r.BarcodeFormat) with
			{
				Read = r.BarcodeFormat == BarcodeFormat.QR_CODE ? symbols.GetValueOrDefault(r.Text) : null,
			})
			.GroupBy(f => (f.Text, f.Format)).Select(g => g.First())    // one code seen twice
			.ToList();
	}

	// Whether the middle of a barcode is on a QR code: ZXing's first three points of one are its finder
	// patterns' middles (bottom left, top left, top right), 3.5 modules in from its edges
	private static bool MiddleInside(Result barcode, Result qr, int? version)
	{
		if (barcode.ResultPoints?.Where(p => p != null).ToList() is not { Count: > 0 } points
			|| qr.ResultPoints is not [{ } below, { } corner, { } right, ..])
		{
			return false;
		}
		double x = (points.Min(p => p.X) + points.Max(p => p.X)) / 2.0 - corner.X;
		double y = (points.Min(p => p.Y) + points.Max(p => p.Y)) / 2.0 - corner.Y;
		double ux = right.X - corner.X, uy = right.Y - corner.Y, vx = below.X - corner.X, vy = below.Y - corner.Y;
		double area = ux * vy - uy * vx;
		if (area == 0)
		{
			return false;
		}
		double along = (x * vy - y * vx) / area, down = (ux * y - uy * x) / area;    // 0 to 1 between the finders
		double edge = 3.5 / (4 * (version ?? 40) + 10);
		return along >= -edge && along <= 1 + edge && down >= -edge && down <= 1 + edge;
	}

	// A 21x21 code of strokes thinner than its modules (QrGrid), its corrected modules read as a clean picture;
	// a large photo may hold it small, so that one is also read at twice the size
	private static List<Result> Thin(Bitmap picture, Dictionary<string, QrAsRead> symbols)
	{
		var (gray, width, height) = Gray(picture);
		int part = QrGrid.Part(width, height);
		var modules = QrGrid.Read(gray, width, height, part);
		if (modules == null && part > 1)
		{
			modules = QrGrid.Read(gray, width, height, part / 2);
		}
		if (modules == null)
		{
			return [];
		}
		const int scale = 8, edge = 4;
		int count = modules.GetLength(0), side = (count + 2 * edge) * scale;
		var clean = new byte[side * side];
		for (int i = 0; i < clean.Length; i++)
		{
			int row = i / side / scale - edge, column = i % side / scale - edge;
			bool dark = row >= 0 && column >= 0 && row < count && column < count && modules[row, column];
			clean[i] = (byte)(dark ? 0 : 255);
		}
		return Rounds(clean, side, side, symbols).Where(r => r.BarcodeFormat == BarcodeFormat.QR_CODE).ToList();
	}

	private static Dictionary<DecodeHintType, object> Hints(IList<BarcodeFormat> formats) => new()
	{
		[DecodeHintType.TRY_HARDER] = true,
		[DecodeHintType.POSSIBLE_FORMATS] = formats,
		[DecodeHintType.CHARACTER_SET] = "UTF-8",
	};

	// Codes found are blanked and the picture read again, until nothing new: the Data Matrix and Aztec
	// finders start from the middle of the picture, and another code there hides theirs
	private static List<Result> Rounds(byte[] gray, int width, int height, Dictionary<string, QrAsRead> symbols)
	{
		var found = new List<Result>();
		for (int round = 0; round < 4; round++)
		{
			var fresh = Decode(new RGBLuminanceSource(gray, width, height, RGBLuminanceSource.BitmapFormat.Gray8), symbols)
				.Where(r => !found.Any(f => f.Text == r.Text && f.BarcodeFormat == r.BarcodeFormat))
				.ToList();
			if (fresh.Count == 0)
			{
				break;
			}
			found.AddRange(fresh);
			foreach (var result in fresh)
			{
				Blank(gray, width, height, result);
			}
		}
		return found;
	}

	// White over a code found: its points' box, grown (a 1D code's two points are on one line across its bars)
	private static void Blank(byte[] gray, int width, int height, Result result)
	{
		if (result.ResultPoints is not { Length: > 0 } points)
		{
			return;
		}
		float left = points.Min(p => p.X), right = points.Max(p => p.X);
		float top = points.Min(p => p.Y), bottom = points.Max(p => p.Y);
		float across = Math.Max(right - left, bottom - top);
		float grow = across * 0.25f + 8;
		float tall = points.Length <= 2 ? across / 3 + grow : grow;
		int x0 = Math.Max(0, (int)(left - grow)), x1 = Math.Min(width - 1, (int)(right + grow));
		int y0 = Math.Max(0, (int)(top - tall)), y1 = Math.Min(height - 1, (int)(bottom + tall));
		for (int y = y0; y <= y1; y++)
		{
			Array.Fill(gray, (byte)255, y * width + x0, x1 - x0 + 1);
		}
	}

	// QR codes with ZXing's QR reader (it finds several best), then the other kinds
	private static List<Result> Decode(LuminanceSource source, Dictionary<string, QrAsRead> symbols)
	{
		var bitmap = new BinaryBitmap(new HybridBinarizer(source));
		var found = new List<Result>();
		var qrHints = Hints([BarcodeFormat.QR_CODE]);
		try
		{
			var several = new ZXing.Multi.QrCode.QRCodeMultiReader().decodeMultiple(bitmap, qrHints);
			if (several is { Length: > 0 })
			{
				found.AddRange(several);
			}
			else if (new ZXing.QrCode.QRCodeReader().decode(bitmap, qrHints) is { } one)
			{
				found.Add(one);
			}
			if (found.Any(r => !symbols.ContainsKey(r.Text)))
			{
				QrReadBack.Collect(bitmap.BlackMatrix, qrHints, symbols);
			}
		}
		catch (ReaderException)
		{
		}
		// a pass a family: one reader for all stops at the first kind it finds in a part of the picture
		foreach (var family in Families)
		{
			try
			{
				var others = new ZXing.Multi.GenericMultipleBarcodeReader(new MultiFormatReader())
					.decodeMultiple(bitmap, Hints(family));
				if (others is { Length: > 0 })
				{
					found.AddRange(others.Where(r => r.BarcodeFormat != BarcodeFormat.QR_CODE));
				}
				else if (family[0] is BarcodeFormat.DATA_MATRIX or BarcodeFormat.AZTEC)
				{
					found.AddRange(Tiles(source, family));
				}
			}
			catch (ReaderException)
			{
			}
		}
		return found;
	}

	// The Data Matrix and Aztec finders look out from the middle of the picture: a code off to one side is
	// read in one of nine half-size tiles, its points moved back to the whole picture
	private static List<Result> Tiles(LuminanceSource source, BarcodeFormat[] family)
	{
		var found = new List<Result>();
		int width = source.Width / 2, height = source.Height / 2;
		if (width < 40 || height < 40)
		{
			return found;
		}
		var reader = new MultiFormatReader();
		for (int row = 0; row < 3; row++)
		{
			for (int column = 0; column < 3; column++)
			{
				int left = column * width / 2, top = row * height / 2;
				try
				{
					var tile = new BinaryBitmap(new HybridBinarizer(source.crop(left, top, width, height)));
					if (reader.decode(tile, Hints(family)) is not { } result
						|| found.Any(f => f.Text == result.Text))
					{
						continue;
					}
					var points = result.ResultPoints ?? [];
					for (int i = 0; i < points.Length; i++)
					{
						points[i] = new ResultPoint(points[i].X + left, points[i].Y + top);
					}
					found.Add(result);
				}
				catch (ReaderException)
				{
				}
			}
		}
		return found;
	}

	/// <summary>A barcode kind's name as people write it: "EAN-13", "Data Matrix".</summary>
	public static string FormatName(BarcodeFormat format) => format switch
	{
		BarcodeFormat.QR_CODE => "QR",
		BarcodeFormat.EAN_13 => "EAN-13",
		BarcodeFormat.EAN_8 => "EAN-8",
		BarcodeFormat.UPC_A => "UPC-A",
		BarcodeFormat.UPC_E => "UPC-E",
		BarcodeFormat.CODE_128 => "Code 128",
		BarcodeFormat.CODE_39 => "Code 39",
		BarcodeFormat.CODE_93 => "Code 93",
		BarcodeFormat.ITF => "ITF",
		BarcodeFormat.CODABAR => "Codabar",
		BarcodeFormat.RSS_14 => "GS1 DataBar",
		BarcodeFormat.RSS_EXPANDED => "GS1 DataBar Expanded",
		BarcodeFormat.DATA_MATRIX => "Data Matrix",
		BarcodeFormat.PDF_417 => "PDF417",
		BarcodeFormat.AZTEC => "Aztec",
		BarcodeFormat.MAXICODE => "MaxiCode",
		_ => format.ToString(),
	};

	/// <summary>What a code of a kind holds: a QR code as Kind(text); a product number with its GS1 office; other
	/// barcodes their kind and what their text holds.</summary>
	public static QrFound Kind(string text, BarcodeFormat format)
	{
		if (format == BarcodeFormat.QR_CODE)
		{
			return Kind(text);
		}
		string name = FormatName(format);
		if (format is BarcodeFormat.EAN_13 or BarcodeFormat.EAN_8 or BarcodeFormat.UPC_A or BarcodeFormat.UPC_E)
		{
			return new QrFound(text, QrKind.Text, Gs1Prefix.Product(text, name), Format: name);
		}
		var inner = Kind(text);
		string article = name[0] is 'A' or 'E' or 'I' ? "an" : "a";    // an Aztec, an ITF; a Code 128
		return inner with { Label = $"{article} {name} code, {inner.Label}", Format = name };
	}

	// The picture's brightness, a byte a pixel
	private static (byte[] Gray, int Width, int Height) Gray(Bitmap picture)
	{
		using var copy = new Bitmap(picture.Width, picture.Height, PixelFormat.Format32bppArgb);
		using (var g = Graphics.FromImage(copy))
		{
			g.Clear(Color.White);    // a see-through picture reads as on white
			g.DrawImage(picture, 0, 0, picture.Width, picture.Height);
		}
		var data = copy.LockBits(new Rectangle(0, 0, copy.Width, copy.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
		var pixels = new byte[data.Stride * copy.Height];
		Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);
		copy.UnlockBits(data);
		var gray = new byte[copy.Width * copy.Height];
		for (int y = 0; y < copy.Height; y++)
		{
			for (int x = 0; x < copy.Width; x++)
			{
				int at = y * data.Stride + x * 4;    // B G R A
				gray[y * copy.Width + x] = (byte)((pixels[at] * 114 + pixels[at + 1] * 587 + pixels[at + 2] * 299) / 1000);
			}
		}
		return (gray, copy.Width, copy.Height);
	}

	/// <summary>A short line for a phone, text message, e-mail, contact, event or place code: whom or where
	/// (the caption from the code, owner 2026-12-15); null for other texts.</summary>
	public static string? Brief(string text)
	{
		if (SmsUri(text) is { } number)
		{
			return "SMS " + number;
		}
		var parsed = Parse(text);
		string? brief = parsed switch
		{
			TelParsedResult tel => tel.Number,
			SMSParsedResult sms => sms.Numbers is { Length: > 0 } numbers ? "SMS " + numbers[0] : null,
			EmailAddressParsedResult email => email.Tos is { Length: > 0 } tos ? tos[0] : null,
			AddressBookParsedResult card => card.Names is { Length: > 0 } names ? names[0] : card.Org,
			CalendarParsedResult day => day.Summary,
			GeoParsedResult geo => FormattableString.Invariant($"{geo.Latitude}, {geo.Longitude}"),
			_ => null,
		};
		return string.IsNullOrWhiteSpace(brief) ? null : brief;
	}

	// ZXing.Net 0.16.11 throws on sms:n?body= with no subject: sms: is read here, and a throw is plain text
	private static string? SmsUri(string text)
	{
		var match = System.Text.RegularExpressions.Regex.Match(text, @"^sms:([+0-9*#]+)(?:[?&].*)?$",
			System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Singleline);
		return match.Success ? match.Groups[1].Value : null;
	}

	private static ParsedResult? Parse(string text)
	{
		try
		{
			return ResultParser.parseResult(new Result(text, null, null, BarcodeFormat.QR_CODE));
		}
		catch (Exception)
		{
			return null;
		}
	}

	/// <summary>What a code's text holds.</summary>
	public static QrFound Kind(string text)
	{
		// EMVCo payment codes (PromptPay and others) start with the format version 01
		if (text.StartsWith("000201", StringComparison.Ordinal))
		{
			if (PromptPay.Read(text) is not { } pay)
			{
				return new QrFound(text, QrKind.Payment, "a payment code (EMVCo)");
			}
			string amount = pay.Amount is { } baht ? $", {baht:#,0.00} baht" : ", any amount";
			string check = pay.ChecksumGood ? "" : " (its checksum is wrong: do not pay with it)";
			return new QrFound(text, QrKind.Payment, $"a PromptPay code to {PromptPay.Shown(pay)} ({pay.IdKind}){amount}{check}");
		}
		if (SmsUri(text) != null)
		{
			return new QrFound(text, QrKind.Sms, "a text message");
		}
		var parsed = Parse(text);
		return parsed switch
		{
			URIParsedResult uri when uri.URI.StartsWith("http", StringComparison.OrdinalIgnoreCase)
				=> new QrFound(text, QrKind.Link, "a link"),
			WifiParsedResult wifi => new QrFound(text, QrKind.Wifi, $"a Wi-Fi network, {wifi.Ssid}", wifi.Ssid,
				string.IsNullOrEmpty(wifi.Password) ? null : wifi.Password),
			EmailAddressParsedResult => new QrFound(text, QrKind.Email, "an e-mail"),
			TelParsedResult => new QrFound(text, QrKind.Phone, "a phone number"),
			SMSParsedResult => new QrFound(text, QrKind.Sms, "a text message"),
			AddressBookParsedResult => new QrFound(text, QrKind.Contact, "a contact"),
			CalendarParsedResult => new QrFound(text, QrKind.Event, "an event"),
			GeoParsedResult => new QrFound(text, QrKind.Place, "a place"),
			_ => new QrFound(text, QrKind.Text, "text"),
		};
	}
}
