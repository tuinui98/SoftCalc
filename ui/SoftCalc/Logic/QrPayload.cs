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
// Text messages and events come in several forms, picked in their forms,
// as scanners differ (owner 2026-12-15, to try each and cut later).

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

/// <summary>How a text message is written (owner 2026-12-15: scanners differ; picked in its form).</summary>
internal enum SmsForm
{
	Android,    // sms:number?body=message (RFC 5724); owner's Android phones open SMS with it (2026-12-15)
	Iphone,     // sms:number&body=message
	Smsto,      // SMSTO:number:message, ZXing's; owner's phones only copied it
}

/// <summary>How an event is written (owner 2026-12-15: scanners differ; picked in its form).</summary>
internal enum EventForm
{
	Google,       // a Google Calendar link that opens its new-event page; owner's phones add it (2026-12-15)
	Vevent,       // BEGIN:VEVENT alone, local time, as ZXing writes it; owner's phones only copied it
	Icalendar,    // a whole VCALENDAR (RFC 5545): CRLF, UID, DTSTAMP, UTC times
	Outlook,      // an Outlook.com link that opens its new-event page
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

	/// <summary>A text message ready to send, in the form picked.</summary>
	public static string Sms(string number, string message, SmsForm form = SmsForm.Android)
	{
		string to = Number(number, 0);
		return form switch
		{
			SmsForm.Android => $"sms:{to}" + (message.Length > 0 ? "?body=" + Uri.EscapeDataString(message) : ""),
			SmsForm.Iphone => $"sms:{to}" + (message.Length > 0 ? "&body=" + Uri.EscapeDataString(message) : ""),
			_ => $"SMSTO:{to}:{message}",
		};
	}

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

	/// <summary>An event: title, start and end in local time, or whole days when allDay, place and notes, in the
	/// form picked; stamp and uid for a VCALENDAR (now and a new one when not given).</summary>
	public static string Event(string title, DateTime start, DateTime end, bool allDay, string place, string notes,
		EventForm form = EventForm.Google, DateTime? stamp = null, string? uid = null)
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
		if (form is EventForm.Google or EventForm.Outlook)
		{
			return EventLink(title.Trim(), start, end, allDay, place.Trim(), notes.Trim(), form);
		}
		bool whole = form == EventForm.Icalendar;
		var text = new StringBuilder(whole ? "BEGIN:VCALENDAR\nVERSION:2.0\nPRODID:-//SoftCalc//QR Code//EN\nBEGIN:VEVENT\n" : "BEGIN:VEVENT\n");
		if (whole)
		{
			text.Append("UID:").Append(uid ?? Guid.NewGuid().ToString("N") + "@softcalc").Append('\n');
			text.Append("DTSTAMP:").Append(Utc(stamp ?? DateTime.UtcNow)).Append('\n');
		}
		text.Append("SUMMARY:").Append(Card(title)).Append('\n');
		if (allDay)
		{
			// the end day is the day after the last (RFC 5545)
			text.Append("DTSTART;VALUE=DATE:").Append(start.ToString("yyyyMMdd", CultureInfo.InvariantCulture)).Append('\n');
			text.Append("DTEND;VALUE=DATE:").Append(end.Date.AddDays(1).ToString("yyyyMMdd", CultureInfo.InvariantCulture)).Append('\n');
		}
		else if (whole)
		{
			text.Append("DTSTART:").Append(Utc(start)).Append('\n');
			text.Append("DTEND:").Append(Utc(end)).Append('\n');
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
		text.Append("END:VEVENT");
		if (whole)
		{
			// RFC 5545 lines end in CRLF
			text.Append("\nEND:VCALENDAR");
			return text.ToString().Replace("\n", "\r\n");
		}
		return text.ToString();
	}

	private static string Utc(DateTime time) =>
		(time.Kind == DateTimeKind.Utc ? time : time.ToUniversalTime()).ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);

	// Google Calendar's and Outlook.com's new-event pages, times in UTC
	private static string EventLink(string title, DateTime start, DateTime end, bool allDay, string place, string notes, EventForm form)
	{
		var query = new List<string>();
		void Add(string key, string value)
		{
			if (value.Length > 0)
			{
				query.Add(key + "=" + Uri.EscapeDataString(value));
			}
		}
		string link;
		if (form == EventForm.Google)
		{
			link = "https://calendar.google.com/calendar/render?action=TEMPLATE";
			Add("text", title);
			query.Add("dates=" + (allDay
				? start.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + "/" + end.Date.AddDays(1).ToString("yyyyMMdd", CultureInfo.InvariantCulture)
				: Utc(start) + "/" + Utc(end)));
			Add("location", place);
			Add("details", notes);
		}
		else
		{
			link = "https://outlook.live.com/calendar/0/action/compose?";
			Add("subject", title);
			if (allDay)
			{
				query.Add("startdt=" + start.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
				query.Add("enddt=" + end.Date.AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
				query.Add("allday=true");
			}
			else
			{
				string Iso(DateTime time) => time.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
				query.Add("startdt=" + Uri.EscapeDataString(Iso(start)));
				query.Add("enddt=" + Uri.EscapeDataString(Iso(end)));
			}
			Add("location", place);
			Add("body", notes);
			return link + string.Join("&", query);
		}
		return link + "&" + string.Join("&", query);
	}

	/// <summary>A place, geo:latitude,longitude, from "13.7563, 100.5018" as a map copies it, geo:, or a map
	/// link (Logic/QrMaps.cs); a short link must be looked up first.</summary>
	public static string Place(string where)
	{
		where = where.Trim();
		if (QrMaps.Locate(where) is { } found)
		{
			return $"geo:{found.Lat},{found.Lon}";
		}
		throw new QrFieldException(0, where.Length == 0 ? "Type the latitude and longitude, or paste a map link"
			: QrMaps.IsShortLink(where) ? "A short link holds no place: press Look up"
			: "No place in it: type the latitude and longitude (-90 to 90, -180 to 180), as 13.7563, 100.5018, or paste a map link");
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
