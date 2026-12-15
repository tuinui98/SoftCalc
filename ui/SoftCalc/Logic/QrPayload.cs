// QrPayload.cs - Texts in the forms phones act on (owner 2026-12-08, QR window round 1)
//
// Wi-Fi: the WIFI: form phones join a network from (the form ZXing reads,
// and the Android and iOS cameras): T: security, S: name, P: password,
// H:true for a hidden network. \ ; , : " in a value go with a \ before.
//
// Round 7 (owner 2026-12-15), the forms phone cameras act on: a link
// (https:// added when it has no scheme), tel:, SMSTO:number:message,
// mailto: with subject and body, a vCard 3.0 contact, a VEVENT event
// (local time, or whole days) and geo:latitude,longitude. Each gives the
// text, or throws QrFieldException naming the field that is wrong.

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace SoftCalc.Logic;

internal enum WifiSecurity
{
	Wpa,     // WPA, WPA2 and WPA3 all go as T:WPA
	Wep,
	None,
}

internal static class QrPayload
{
	public static string Wifi(string name, string password, WifiSecurity security, bool hidden)
	{
		var text = new StringBuilder("WIFI:");
		text.Append(security switch
		{
			WifiSecurity.Wpa => "T:WPA;",
			WifiSecurity.Wep => "T:WEP;",
			_ => "T:nopass;",
		});
		text.Append("S:").Append(Escape(name)).Append(';');
		if (security != WifiSecurity.None)
		{
			text.Append("P:").Append(Escape(password)).Append(';');
		}
		if (hidden)
		{
			text.Append("H:true;");
		}
		return text.Append(';').ToString();
	}

	/// <summary>A web link; https:// put before one with no scheme.</summary>
	public static string Url(string url)
	{
		url = url.Trim();
		if (url.Length == 0)
		{
			throw new QrFieldException(0, "Type the link");
		}
		if (!Regex.IsMatch(url, @"^[a-zA-Z][a-zA-Z0-9+.-]*:"))
		{
			url = "https://" + url;
		}
		if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Scheme is "http" or "https" && uri.Host.Length == 0)
			|| url.Any(char.IsWhiteSpace))
		{
			throw new QrFieldException(0, "Not a link");
		}
		return url;
	}

	/// <summary>A phone number for tel: and SMSTO:, spaces, dashes, dots and brackets taken out.</summary>
	public static string Number(string number, int field)
	{
		string kept = Regex.Replace(number.Trim(), @"[\s\-.()]", "");
		if (!Regex.IsMatch(kept, @"^\+?[0-9*#]{3,}$"))
		{
			throw new QrFieldException(field, kept.Length == 0 ? "Type the phone number" : "Not a phone number: digits, and + at the start");
		}
		return kept;
	}

	public static string Phone(string number) => "tel:" + Number(number, 0);

	/// <summary>A text message ready to send: SMSTO:number:message.</summary>
	public static string Sms(string number, string message) => $"SMSTO:{Number(number, 0)}:{message}";

	/// <summary>An e-mail ready to send: mailto: with its subject and body.</summary>
	public static string Email(string to, string subject, string body)
	{
		to = to.Trim();
		if (!Regex.IsMatch(to, @"^[^@\s,;?]+@[^@\s,;?]+$"))
		{
			throw new QrFieldException(0, to.Length == 0 ? "Type the address" : "Not an e-mail address");
		}
		var query = new List<string>();
		if (subject.Length > 0)
		{
			query.Add("subject=" + Uri.EscapeDataString(subject));
		}
		if (body.Length > 0)
		{
			query.Add("body=" + Uri.EscapeDataString(body.ReplaceLineEndings("\r\n")));
		}
		return "mailto:" + to + (query.Count > 0 ? "?" + string.Join("&", query) : "");
	}

	/// <summary>A contact as a vCard 3.0: given and family name, phone, e-mail, organisation, address, website, note.</summary>
	public static string Contact(string given, string family, string phone, string email, string organisation,
		string address, string website, string note)
	{
		given = given.Trim();
		family = family.Trim();
		if (given.Length == 0 && family.Length == 0 && organisation.Trim().Length == 0)
		{
			throw new QrFieldException(0, "Type a name, or the organisation");
		}
		string full = string.Join(" ", new[] { given, family }.Where(part => part.Length > 0));
		var text = new StringBuilder("BEGIN:VCARD\nVERSION:3.0\n");
		text.Append("N:").Append(Card(family)).Append(';').Append(Card(given)).Append(";;;\n");
		text.Append("FN:").Append(Card(full.Length > 0 ? full : organisation.Trim())).Append('\n');
		if (organisation.Trim().Length > 0)
		{
			text.Append("ORG:").Append(Card(organisation.Trim())).Append('\n');
		}
		if (phone.Trim().Length > 0)
		{
			text.Append("TEL:").Append(Number(phone, 2)).Append('\n');
		}
		if (email.Trim().Length > 0)
		{
			if (!Regex.IsMatch(email.Trim(), @"^[^@\s]+@[^@\s]+$"))
			{
				throw new QrFieldException(3, "Not an e-mail address");
			}
			text.Append("EMAIL:").Append(Card(email.Trim())).Append('\n');
		}
		if (address.Trim().Length > 0)
		{
			text.Append("ADR:;;").Append(Card(address.Trim())).Append(";;;;\n");
		}
		if (website.Trim().Length > 0)
		{
			string link;
			try
			{
				link = Url(website);
			}
			catch (QrFieldException wrong)
			{
				throw new QrFieldException(6, wrong.Message);
			}
			text.Append("URL:").Append(Card(link)).Append('\n');
		}
		if (note.Trim().Length > 0)
		{
			text.Append("NOTE:").Append(Card(note.Trim())).Append('\n');
		}
		return text.Append("END:VCARD").ToString();
	}

	/// <summary>An event (VEVENT): title, start and end in local time, or whole days when allDay, place and notes.</summary>
	public static string Event(string title, DateTime start, DateTime end, bool allDay, string place, string notes)
	{
		title = title.Trim();
		if (title.Length == 0)
		{
			throw new QrFieldException(0, "Type the event's title");
		}
		if (allDay ? end.Date < start.Date : end < start)
		{
			throw new QrFieldException(2, "It ends before it starts");
		}
		var text = new StringBuilder("BEGIN:VEVENT\n");
		text.Append("SUMMARY:").Append(Card(title)).Append('\n');
		if (allDay)
		{
			// the end day is the day after the last (RFC 5545)
			text.Append("DTSTART;VALUE=DATE:").Append(start.ToString("yyyyMMdd", CultureInfo.InvariantCulture)).Append('\n');
			text.Append("DTEND;VALUE=DATE:").Append(end.Date.AddDays(1).ToString("yyyyMMdd", CultureInfo.InvariantCulture)).Append('\n');
		}
		else
		{
			text.Append("DTSTART:").Append(start.ToString("yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture)).Append('\n');
			text.Append("DTEND:").Append(end.ToString("yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture)).Append('\n');
		}
		if (place.Trim().Length > 0)
		{
			text.Append("LOCATION:").Append(Card(place.Trim())).Append('\n');
		}
		if (notes.Trim().Length > 0)
		{
			text.Append("DESCRIPTION:").Append(Card(notes.Trim())).Append('\n');
		}
		return text.Append("END:VEVENT").ToString();
	}

	/// <summary>A place, geo:latitude,longitude, from "13.7563, 100.5018" (as a map copies it).</summary>
	public static string Place(string where)
	{
		var match = Regex.Match(where.Trim(), @"^(-?\d+(?:\.\d+)?)\s*[,;\s]\s*(-?\d+(?:\.\d+)?)$");
		if (!match.Success)
		{
			throw new QrFieldException(0, where.Trim().Length == 0 ? "Type the latitude and longitude"
				: "Type the latitude and longitude, as 13.7563, 100.5018");
		}
		double latitude = double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
		double longitude = double.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
		if (Math.Abs(latitude) > 90 || Math.Abs(longitude) > 180)
		{
			throw new QrFieldException(0, "The latitude goes from -90 to 90, the longitude from -180 to 180");
		}
		return $"geo:{match.Groups[1].Value},{match.Groups[2].Value}";
	}

	// A vCard or iCalendar text value: \ , ; with a \ before, a new line as \n
	private static string Card(string value)
	{
		var text = new StringBuilder(value.Length);
		foreach (char c in value.ReplaceLineEndings("\n"))
		{
			if (c is '\\' or ',' or ';')
			{
				text.Append('\\').Append(c);
			}
			else if (c == '\n')
			{
				text.Append("\\n");
			}
			else
			{
				text.Append(c);
			}
		}
		return text.ToString();
	}

	private static string Escape(string value)
	{
		var text = new StringBuilder(value.Length);
		foreach (char c in value)
		{
			if (c is '\\' or ';' or ',' or ':' or '"')
			{
				text.Append('\\');
			}
			text.Append(c);
		}
		return text.ToString();
	}
}

/// <summary>A field of a code's form that is wrong: its place in the form and what to say.</summary>
internal sealed class QrFieldException(int field, string message) : Exception(message)
{
	public int Field { get; } = field;
}
