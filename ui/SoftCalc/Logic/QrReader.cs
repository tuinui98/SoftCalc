// QrReader.cs - QR codes read from a picture, and what kind of text each holds (owner 2026-12-08, round 2)
//
// ZXing.Net (Apache-2.0) finds every QR code in a picture (a screen clip on
// the clipboard, or a picture file), light-on-dark ones too. Kind tells a
// link, a Wi-Fi network, an e-mail, a phone number, a contact, an event,
// a place and a payment code (EMVCo, such as PromptPay) from plain text,
// with ZXing's parsers; nothing is opened or joined by reading.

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

/// <summary>A code's text and what it holds; Wifi's name and password when it is a network.</summary>
internal sealed record QrFound(string Text, QrKind Kind, string Label, string? Network = null, string? Password = null);

internal static class QrReader
{
	/// <summary>The texts of the QR codes in a picture, top to bottom, left to right; none when there is no code.</summary>
	public static List<QrFound> Read(Bitmap picture)
	{
		var source = Luminance(picture);
		var hints = new Dictionary<DecodeHintType, object>
		{
			[DecodeHintType.TRY_HARDER] = true,
			[DecodeHintType.POSSIBLE_FORMATS] = new List<BarcodeFormat> { BarcodeFormat.QR_CODE },
			[DecodeHintType.CHARACTER_SET] = "UTF-8",
		};
		var found = Decode(source, hints);
		if (found.Count == 0)
		{
			found = Decode(source.invert(), hints);    // light on dark
		}
		return found
			.OrderBy(r => r.ResultPoints.Length > 0 ? r.ResultPoints.Min(p => p.Y) : 0)
			.ThenBy(r => r.ResultPoints.Length > 0 ? r.ResultPoints.Min(p => p.X) : 0)
			.Select(r => Kind(r.Text))
			.GroupBy(f => f.Text).Select(g => g.First())    // one code seen twice
			.ToList();
	}

	private static List<Result> Decode(LuminanceSource source, IDictionary<DecodeHintType, object> hints)
	{
		var bitmap = new BinaryBitmap(new HybridBinarizer(source));
		try
		{
			var several = new ZXing.Multi.QrCode.QRCodeMultiReader().decodeMultiple(bitmap, hints);
			if (several is { Length: > 0 })
			{
				return several.ToList();
			}
			var one = new ZXing.QrCode.QRCodeReader().decode(bitmap, hints);
			return one == null ? [] : [one];
		}
		catch (ReaderException)
		{
			return [];
		}
	}

	// The picture's brightness, a byte a pixel
	private static RGBLuminanceSource Luminance(Bitmap picture)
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
		return new RGBLuminanceSource(gray, copy.Width, copy.Height, RGBLuminanceSource.BitmapFormat.Gray8);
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
