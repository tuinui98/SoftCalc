// QrFields.cs - A code's text back in its form's fields, for Edit (owner 2026-12-17)
//
// The QR window's Edit opens the form a text came from, filled in: a link,
// Wi-Fi, PromptPay, a phone number, a text message, an e-mail, a contact
// (vCard or MECARD) or an event (a Google or Outlook.com link, a VEVENT or
// a whole VCALENDAR), whether the text was made here, read from a code or
// typed. The values are in the form's order and types (QrMakeDialog's
// fields, WifiDialog, PromptPayDialog). What the form has no field for
// (a second phone, a job title, a repeat rule) is named in KeptOut; for a
// contact or an event it can go at the end of the note (Extra, owner's
// choice in the form), else it is left out when the code is made again.
// Times in UTC come back in local time. data/qr-cases.json shares the
// answers with the web.

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace SoftCalc.Logic;

/// <summary>A text as its form's fields: the form ("link", "wifi", "promptpay", "phone", "sms", "email",
/// "contact", "event"), the values in the form's order, what the form cannot hold, the note's place
/// (-1: none) and those parts as lines for the note.</summary>
internal sealed record QrEdit(string Form, object[] Values, string[] KeptOut, int NoteField = -1, string Extra = "");

internal static class QrFields
{
	/// <summary>The form and fields for a text, or null when it is none of the kinds.</summary>
	public static QrEdit? Read(string text)
	{
		string t = text.Trim();
		if (t.Length == 0)
		{
			return null;
		}
		if (t.StartsWith("WIFI:", StringComparison.OrdinalIgnoreCase))
		{
			return Wifi(t);
		}
		if (PromptPay.Read(t) is { } pay)
		{
			return Payment(t, pay);
		}
		if (Regex.IsMatch(t, @"^geo:", RegexOptions.IgnoreCase))
		{
			return new QrEdit("place", new object[] { t }, []);    // the desktop's Place form takes geo: as it is
		}
		if (Regex.IsMatch(t, @"^tel:", RegexOptions.IgnoreCase))
		{
			return new QrEdit("phone", new object[] { Uri.UnescapeDataString(t[4..]) }, []);
		}
		if (Regex.IsMatch(t, @"^(sms|smsto):", RegexOptions.IgnoreCase))
		{
			return Sms(t);
		}
		if (Regex.IsMatch(t, @"^mailto:", RegexOptions.IgnoreCase))
		{
			return Mail(t);
		}
		if (t.StartsWith("MATMSG:", StringComparison.OrdinalIgnoreCase))
		{
			var parts = Semicolons(t[7..]);
			return new QrEdit("email", new object[] { parts.GetValueOrDefault("TO", ""), parts.GetValueOrDefault("SUB", ""),
				parts.GetValueOrDefault("BODY", "") }, []);
		}
		if (t.StartsWith("BEGIN:VCARD", StringComparison.OrdinalIgnoreCase))
		{
			return Card(t);
		}
		if (t.StartsWith("MECARD:", StringComparison.OrdinalIgnoreCase))
		{
			return MeCard(t);
		}
		if (t.StartsWith("BEGIN:VEVENT", StringComparison.OrdinalIgnoreCase) || t.StartsWith("BEGIN:VCALENDAR", StringComparison.OrdinalIgnoreCase))
		{
			return Calendar(t);
		}
		if (Uri.TryCreate(t, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" && !t.Any(char.IsWhiteSpace))
		{
			return EventLink(uri) ?? new QrEdit("link", new object[] { t }, []);
		}
		return null;
	}

	//==================================================================
	//  Wi-Fi and PromptPay
	//==================================================================
	private static QrEdit Wifi(string text)
	{
		var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		var kept = new List<string>();
		foreach (string part in SplitEscaped(text[5..], ';'))
		{
			int colon = IndexUnescaped(part, ':');
			if (colon <= 0)
			{
				continue;
			}
			string key = part[..colon];
			string value = Unescape(part[(colon + 1)..]);
			if (key.ToUpperInvariant() is "T" or "S" or "P" or "H")
			{
				fields[key] = value;
			}
			else
			{
				kept.Add($"{key}: {value}");
			}
		}
		string type = fields.GetValueOrDefault("T", "").ToUpperInvariant();
		int security = type == "WEP" ? 1 : type == "NOPASS" || (type == "" && !fields.ContainsKey("P")) ? 2 : 0;
		if (type is not ("WPA" or "WEP" or "NOPASS" or ""))
		{
			kept.Add("security " + fields["T"]);
		}
		bool hidden = string.Equals(fields.GetValueOrDefault("H", ""), "true", StringComparison.OrdinalIgnoreCase);
		return new QrEdit("wifi", new object[] { fields.GetValueOrDefault("S", ""), fields.GetValueOrDefault("P", ""), security, hidden },
			kept.ToArray());
	}

	private static QrEdit Payment(string text, PromptPayCode pay)
	{
		string amount = pay.Amount is { } a ? a.ToString("0.##", CultureInfo.InvariantCulture) : "";
		// a bill reference, a merchant name and the like: what the form would not write again
		var (again, _) = PromptPay.Make(pay.Id, pay.Amount);
		string[] kept = again != null && again[..^4] == text[..^4] ? [] : ["other payment details (a bill reference, a shop's name)"];
		return new QrEdit("promptpay", new object[] { pay.Id, amount }, kept);
	}

	//==================================================================
	//  Text message and e-mail
	//==================================================================
	private static QrEdit Sms(string text)
	{
		if (text.StartsWith("smsto:", StringComparison.OrdinalIgnoreCase))
		{
			string rest = text[6..];
			int colon = rest.IndexOf(':');
			return new QrEdit("sms", new object[] { colon < 0 ? rest : rest[..colon], colon < 0 ? "" : rest[(colon + 1)..], 2 }, []);
		}
		string body = text[4..];
		int question = body.IndexOf('?');
		int amp = body.IndexOf('&');
		int form = 0;
		string number = body;
		string query = "";
		if (question >= 0 && (amp < 0 || question < amp))
		{
			number = body[..question];
			query = body[(question + 1)..];
		}
		else if (amp >= 0)
		{
			number = body[..amp];
			query = body[(amp + 1)..];
			form = 1;
		}
		var fields = Query(query);
		return new QrEdit("sms", new object[] { Uri.UnescapeDataString(number), fields.GetValueOrDefault("body", ""), form },
			fields.Keys.Where(key => key != "body").Select(key => key + ": " + fields[key]).ToArray());
	}

	private static QrEdit Mail(string text)
	{
		string rest = text[7..];
		int question = rest.IndexOf('?');
		string to = Uri.UnescapeDataString(question < 0 ? rest : rest[..question]);
		var fields = Query(question < 0 ? "" : rest[(question + 1)..]);
		string body = fields.GetValueOrDefault("body", "").ReplaceLineEndings("\n");
		var kept = fields.Keys.Where(key => key is not ("subject" or "body")).Select(key => key + ": " + fields[key]).ToArray();
		return new QrEdit("email", new object[] { to, fields.GetValueOrDefault("subject", ""), body }, kept);
	}

	//==================================================================
	//  Contact
	//==================================================================
	private static QrEdit Card(string text)
	{
		string given = "", family = "", full = "", phone = "", mail = "", org = "", address = "", site = "", note = "";
		var kept = new List<string>();
		foreach (var (name, value) in Lines(text))
		{
			switch (name)
			{
				case "BEGIN" or "END" or "VERSION":
					break;
				case "N":
				{
					var parts = SplitEscaped(value, ';').Select(Unescape).ToArray();
					family = parts.ElementAtOrDefault(0) ?? "";
					given = parts.ElementAtOrDefault(1) ?? "";
					string more = string.Join(" ", parts.Skip(2).Where(part => part.Length > 0));
					if (more.Length > 0)
					{
						kept.Add("name parts: " + more);
					}
					break;
				}
				case "FN":
					full = Unescape(value);
					break;
				case "TEL" when phone.Length == 0:
					phone = Unescape(value);
					break;
				case "EMAIL" when mail.Length == 0:
					mail = Unescape(value);
					break;
				case "ORG" when org.Length == 0:
					org = string.Join(", ", SplitEscaped(value, ';').Select(Unescape).Where(part => part.Length > 0));
					break;
				case "ADR" when address.Length == 0:
				{
					var parts = SplitEscaped(value, ';').Select(Unescape).ToArray();
					address = parts.Length > 2 && parts.Where((_, i) => i != 2).All(part => part.Length == 0)
						? parts[2] : string.Join(", ", parts.Where(part => part.Length > 0));
					break;
				}
				case "URL" when site.Length == 0:
					site = Unescape(value);
					break;
				case "NOTE" when note.Length == 0:
					note = Unescape(value);
					break;
				default:
					kept.Add(Named(name) + ": " + Unescape(value));
					break;
			}
		}
		if (given.Length == 0 && family.Length == 0 && full.Length > 0 && full != org)
		{
			given = full;
		}
		return Contact(given, family, phone, mail, org, address, site, note, kept);
	}

	private static QrEdit MeCard(string text)
	{
		string given = "", family = "", phone = "", mail = "", org = "", address = "", site = "", note = "";
		var kept = new List<string>();
		foreach (string part in SplitEscaped(text[7..], ';'))
		{
			int colon = part.IndexOf(':');
			if (colon <= 0)
			{
				continue;
			}
			string key = part[..colon].ToUpperInvariant();
			string value = Unescape(part[(colon + 1)..]);
			switch (key)
			{
				case "N":
				{
					int comma = value.IndexOf(',');
					family = comma < 0 ? value : value[..comma];
					given = comma < 0 ? "" : value[(comma + 1)..];
					break;
				}
				case "TEL" when phone.Length == 0:
					phone = value;
					break;
				case "EMAIL" when mail.Length == 0:
					mail = value;
					break;
				case "ORG" when org.Length == 0:
					org = value;
					break;
				case "ADR" when address.Length == 0:
					address = value;
					break;
				case "URL" when site.Length == 0:
					site = value;
					break;
				case "NOTE" when note.Length == 0:
					note = value;
					break;
				default:
					kept.Add(Named(key) + ": " + value);
					break;
			}
		}
		return Contact(given, family, phone, mail, org, address, site, note, kept);
	}

	private static QrEdit Contact(string given, string family, string phone, string mail, string org, string address, string site,
		string note, List<string> kept) =>
		new("contact", new object[] { given, family, phone, mail, org, address, site, note }, kept.ToArray(), 7, string.Join("\n", kept));

	// A property's name as people read it
	private static string Named(string name) => name switch
	{
		"TEL" => "another phone",
		"EMAIL" => "another e-mail",
		"ORG" => "another organisation",
		"ADR" => "another address",
		"URL" => "another website",
		"NOTE" => "another note",
		"TITLE" => "title",
		"BDAY" => "birthday",
		"PHOTO" => "photo",
		"NICKNAME" => "nickname",
		"ROLE" => "role",
		_ => name.ToLowerInvariant(),
	};

	//==================================================================
	//  Event
	//==================================================================
	private static QrEdit Calendar(string text)
	{
		bool whole = text.StartsWith("BEGIN:VCALENDAR", StringComparison.OrdinalIgnoreCase);
		string title = "", place = "", notes = "";
		DateTime? start = null, end = null;
		bool allDay = false;
		var kept = new List<string>();
		int depth = 0;
		foreach (var (name, value, parameters) in LinesWithParameters(text))
		{
			if (name == "BEGIN")
			{
				depth += value.Equals("VEVENT", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
				if (!value.Equals("VEVENT", StringComparison.OrdinalIgnoreCase) && !value.Equals("VCALENDAR", StringComparison.OrdinalIgnoreCase))
				{
					kept.Add(value.ToLowerInvariant());
				}
				continue;
			}
			if (name is "END" or "VERSION" or "PRODID" or "UID" or "DTSTAMP" or "CALSCALE" or "METHOD")
			{
				continue;
			}
			switch (name)
			{
				case "SUMMARY":
					title = Unescape(value);
					break;
				case "DTSTART":
					start = When(value, parameters, out allDay);
					break;
				case "DTEND":
					end = When(value, parameters, out _);
					break;
				case "LOCATION":
					place = Unescape(value);
					break;
				case "DESCRIPTION":
					notes = Unescape(value);
					break;
				default:
					if (depth > 0)
					{
						kept.Add(name.ToLowerInvariant() + ": " + Unescape(value));
					}
					break;
			}
		}
		DateTime from = start ?? DateTime.Today;
		// a whole-day end is the day after the last; no end: an hour on, or the same day
		DateTime to = end is { } e ? (allDay ? e.AddDays(-1) : e) : (allDay ? from : from.AddHours(1));
		if (allDay && to < from)
		{
			to = from;
		}
		return new QrEdit("event", new object[] { title, from, to, allDay, place, notes, whole ? 2 : 1 }, kept.ToArray(), 5,
			string.Join("\n", kept));
	}

	// An iCalendar time: a date (whole day), UTC (Z) in local time, else local time as written
	private static DateTime? When(string value, Dictionary<string, string> parameters, out bool date)
	{
		date = value.Length == 8 || parameters.GetValueOrDefault("VALUE", "").Equals("DATE", StringComparison.OrdinalIgnoreCase);
		if (date && DateTime.TryParseExact(value[..Math.Min(8, value.Length)], "yyyyMMdd", CultureInfo.InvariantCulture,
			DateTimeStyles.None, out var day))
		{
			return day;
		}
		bool utc = value.EndsWith('Z');
		if (DateTime.TryParseExact(value.TrimEnd('Z'), "yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
		{
			return utc ? DateTime.SpecifyKind(time, DateTimeKind.Utc).ToLocalTime() : time;
		}
		return null;
	}

	// Google Calendar's and Outlook.com's new-event links
	private static QrEdit? EventLink(Uri uri)
	{
		var fields = Query(uri.Query.TrimStart('?'));
		if (uri.Host.Equals("calendar.google.com", StringComparison.OrdinalIgnoreCase) && fields.GetValueOrDefault("action") == "TEMPLATE")
		{
			string[] dates = fields.GetValueOrDefault("dates", "").Split('/');
			bool allDay = dates.Length == 2 && dates[0].Length == 8;
			DateTime from = (dates.Length > 0 ? When(dates[0], new(), out _) : null) ?? DateTime.Today;
			DateTime? to = dates.Length > 1 ? When(dates[1], new(), out _) : null;
			DateTime end = to is { } e ? (allDay ? e.AddDays(-1) : e) : (allDay ? from : from.AddHours(1));
			var kept = fields.Keys.Where(key => key is not ("action" or "text" or "dates" or "location" or "details"))
				.Select(key => key + ": " + fields[key]).ToList();
			return new QrEdit("event", new object[] { fields.GetValueOrDefault("text", ""), from, end, allDay,
				fields.GetValueOrDefault("location", ""), fields.GetValueOrDefault("details", ""), 0 }, kept.ToArray(), 5, string.Join("\n", kept));
		}
		if (uri.Host.Equals("outlook.live.com", StringComparison.OrdinalIgnoreCase) && uri.AbsolutePath.Contains("/action/compose"))
		{
			bool allDay = fields.GetValueOrDefault("allday", "") == "true";
			DateTime Read(string key, DateTime fallback)
			{
				string value = fields.GetValueOrDefault(key, "");
				if (allDay && DateTime.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
				{
					return day;
				}
				return DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal,
					out var time) ? DateTime.SpecifyKind(time, DateTimeKind.Utc).ToLocalTime() : fallback;
			}
			DateTime from = Read("startdt", DateTime.Today);
			DateTime end = Read("enddt", allDay ? from.AddDays(1) : from.AddHours(1));
			if (allDay)
			{
				end = end.AddDays(-1) < from ? from : end.AddDays(-1);
			}
			var kept = fields.Keys.Where(key => key is not ("subject" or "startdt" or "enddt" or "allday" or "location" or "body"))
				.Select(key => key + ": " + fields[key]).ToList();
			return new QrEdit("event", new object[] { fields.GetValueOrDefault("subject", ""), from, end, allDay,
				fields.GetValueOrDefault("location", ""), fields.GetValueOrDefault("body", ""), 3 }, kept.ToArray(), 5, string.Join("\n", kept));
		}
		return null;
	}

	//==================================================================
	//  Helpers
	//==================================================================
	// key=value pairs of a query, decoded (+ stays a plus, as the forms write %20)
	private static Dictionary<string, string> Query(string query)
	{
		var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		foreach (string pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
		{
			int equals = pair.IndexOf('=');
			string key = Uri.UnescapeDataString(equals < 0 ? pair : pair[..equals]).ToLowerInvariant();
			fields.TryAdd(key, equals < 0 ? "" : Uri.UnescapeDataString(pair[(equals + 1)..]));
		}
		return fields;
	}

	// MATMSG-style KEY:value; parts
	private static Dictionary<string, string> Semicolons(string text)
	{
		var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		foreach (string part in SplitEscaped(text, ';'))
		{
			int colon = part.IndexOf(':');
			if (colon > 0)
			{
				fields.TryAdd(part[..colon], Unescape(part[(colon + 1)..]));
			}
		}
		return fields;
	}

	// vCard and iCalendar lines, folded lines joined: (NAME, value)
	private static IEnumerable<(string Name, string Value)> Lines(string text) =>
		LinesWithParameters(text).Select(line => (line.Name, line.Value));

	private static IEnumerable<(string Name, string Value, Dictionary<string, string> Parameters)> LinesWithParameters(string text)
	{
		string unfolded = Regex.Replace(text.ReplaceLineEndings("\n"), @"\n[ \t]", "");
		foreach (string line in unfolded.Split('\n'))
		{
			int colon = line.IndexOf(':');
			if (colon <= 0)
			{
				continue;
			}
			string[] head = line[..colon].Split(';');
			var parameters = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
			foreach (string parameter in head.Skip(1))
			{
				int equals = parameter.IndexOf('=');
				parameters[equals < 0 ? "TYPE" : parameter[..equals]] = equals < 0 ? parameter : parameter[(equals + 1)..];
			}
			string name = head[0].ToUpperInvariant();
			int dot = name.IndexOf('.');    // item1.TEL
			yield return (dot >= 0 ? name[(dot + 1)..] : name, line[(colon + 1)..], parameters);
		}
	}

	// Parts split at a separator that has no \ before it
	private static List<string> SplitEscaped(string text, char separator)
	{
		var parts = new List<string>();
		var part = new StringBuilder();
		for (int i = 0; i < text.Length; i++)
		{
			if (text[i] == '\\' && i + 1 < text.Length)
			{
				part.Append(text[i]).Append(text[i + 1]);
				i++;
			}
			else if (text[i] == separator)
			{
				parts.Add(part.ToString());
				part.Clear();
			}
			else
			{
				part.Append(text[i]);
			}
		}
		if (part.Length > 0)
		{
			parts.Add(part.ToString());
		}
		return parts;
	}

	private static int IndexUnescaped(string text, char wanted)
	{
		for (int i = 0; i < text.Length; i++)
		{
			if (text[i] == '\\')
			{
				i++;
			}
			else if (text[i] == wanted)
			{
				return i;
			}
		}
		return -1;
	}

	// \n as a new line, \x as x
	private static string Unescape(string value)
	{
		var text = new StringBuilder(value.Length);
		for (int i = 0; i < value.Length; i++)
		{
			if (value[i] == '\\' && i + 1 < value.Length)
			{
				i++;
				text.Append(value[i] is 'n' or 'N' ? '\n' : value[i]);
			}
			else
			{
				text.Append(value[i]);
			}
		}
		return text.ToString();
	}
}
