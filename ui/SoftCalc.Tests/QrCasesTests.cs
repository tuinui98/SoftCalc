// QrCasesTests.cs - The QR cases the desktop and the web share (data/qr-cases.json; owner 2026-12-16, web QR plan)
//
// The web app ports the desktop's QR logic to TypeScript (what a code holds,
// PromptPay, the product prefixes, the code made for a text and its mask
// scores). Both check themselves against data/qr-cases.json, so the two
// answer alike. The file is the desktop's own answers: this test fails when
// they change; set SOFTCALC_WRITE_QR_CASES=1 and run it to write the file
// again, then look at the diff.

using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using SoftCalc.Logic;
using ZXing;

namespace SoftCalc.Tests;

public class QrCasesTests
{
	private static readonly (string Text, BarcodeFormat Format)[] Kinds =
	[
		("https://example.com/a?b=1", BarcodeFormat.QR_CODE),
		("HTTP://EXAMPLE.COM", BarcodeFormat.QR_CODE),
		("www.example.com", BarcodeFormat.QR_CODE),
		("example.com", BarcodeFormat.QR_CODE),
		("ftp://example.com/file", BarcodeFormat.QR_CODE),
		("1.5", BarcodeFormat.QR_CODE),
		("2+3 = 5", BarcodeFormat.QR_CODE),
		("สวัสดี 12.5 บาท", BarcodeFormat.QR_CODE),
		("x=5\nf(x) = x^2 + sin(x)", BarcodeFormat.QR_CODE),
		("WIFI:T:WPA;S:home;P:pass1;;", BarcodeFormat.QR_CODE),
		("WIFI:S:my\\;net;T:WPA;P:p\\:w\\\\d;H:true;;", BarcodeFormat.QR_CODE),
		("WIFI:T:nopass;S:open cafe;;", BarcodeFormat.QR_CODE),
		("mailto:a@example.com?subject=Hi&body=There", BarcodeFormat.QR_CODE),
		("a@example.com", BarcodeFormat.QR_CODE),
		("MATMSG:TO:a@example.com;SUB:Hi;BODY:There;;", BarcodeFormat.QR_CODE),
		("SMTP:a@example.com:Hi:There", BarcodeFormat.QR_CODE),
		("tel:+66812345678", BarcodeFormat.QR_CODE),
		("TEL:0812345678", BarcodeFormat.QR_CODE),
		("sms:0812345678?body=Hello", BarcodeFormat.QR_CODE),
		("sms:0812345678&body=Hello", BarcodeFormat.QR_CODE),
		("SMSTO:0812345678:Hello", BarcodeFormat.QR_CODE),
		("smsto:0812345678", BarcodeFormat.QR_CODE),
		("BEGIN:VCARD\nVERSION:3.0\nN:Doe;Jane\nFN:Jane Doe\nTEL:0812345678\nEND:VCARD", BarcodeFormat.QR_CODE),
		("BEGIN:VCARD\nVERSION:3.0\nORG:Acme Ltd\nEND:VCARD", BarcodeFormat.QR_CODE),
		("MECARD:N:Doe,Jane;TEL:0812345678;;", BarcodeFormat.QR_CODE),
		("BEGIN:VEVENT\nSUMMARY:Meeting\nDTSTART:20261220T090000\nDTEND:20261220T100000\nEND:VEVENT", BarcodeFormat.QR_CODE),
		("BEGIN:VCALENDAR\nVERSION:2.0\nBEGIN:VEVENT\nSUMMARY:Party\nDTSTART:20261231T200000Z\nEND:VEVENT\nEND:VCALENDAR", BarcodeFormat.QR_CODE),
		("geo:13.7563,100.5018", BarcodeFormat.QR_CODE),
		("geo:13.7563,100.5018?q=Bangkok", BarcodeFormat.QR_CODE),
		("GEO:-33.8688,151.2093", BarcodeFormat.QR_CODE),
		("00020101021129370016A000000677010111011300668123456785802TH53037646304E1C2", BarcodeFormat.QR_CODE),
		("00020101021229370016A000000677010111021312345678901235802TH5303764540512.506304ABCD", BarcodeFormat.QR_CODE),
		("000201010211", BarcodeFormat.QR_CODE),
		("00020101021129370016A000000677010111011300668123456785802TH530376463045D82", BarcodeFormat.QR_CODE),
		("00020101021229390016A00000067701011103151234567890123455802TH530376454040.016304CCC0", BarcodeFormat.QR_CODE),
		("8851234567898", BarcodeFormat.EAN_13),
		("9780306406157", BarcodeFormat.EAN_13),
		("9790260000438", BarcodeFormat.EAN_13),
		("2001234567893", BarcodeFormat.EAN_13),
		("036000291452", BarcodeFormat.UPC_A),
		("01234565", BarcodeFormat.UPC_E),
		("96385074", BarcodeFormat.EAN_8),
		("https://example.com", BarcodeFormat.DATA_MATRIX),
		("HELLO-123", BarcodeFormat.CODE_39),
		("hello", BarcodeFormat.CODE_128),
		("12345678", BarcodeFormat.ITF),
		("A12345B", BarcodeFormat.CODABAR),
		("WIFI:T:WPA;S:home;P:pass1;;", BarcodeFormat.AZTEC),
		("tel:0812345678", BarcodeFormat.PDF_417),
	];

	private static readonly (string Id, decimal? Amount)[] Payments =
	[
		("081-234-5678", null),
		("0812345678", 12.5m),
		("66812345678", null),
		("1234567890123", 100m),
		("123456789012345", 0.01m),
		("12345", null),
		("08123x5678", null),
		("0812345678", 0m),
		("0812345678", 1.005m),
		("0812345678", 99999999999m),
	];

	private static readonly (string Text, char? Level, int? Mask, int? Version)[] Codes =
	[
		("HELLO", null, null, null),
		("https://example.com/a?b=1", null, null, null),
		("2+3 = 5", 'H', null, null),
		("12345678901234567890", 'Q', 3, null),
		("SoftCalc", 'L', null, 4),
		("WIFI:T:WPA;S:home;P:pass1;;", null, 6, null),
		("สวัสดี 12.5 บาท", null, null, null),
		("", null, null, null),
		("a much longer text that will not fit", null, null, 1),
	];

	// The texts the Link, Wi-Fi and Make forms write (web QR round W2): each the kind, its fields and
	// the text, or the field that is wrong and what is said. Events in UTC forms hang on the time
	// zone, so only whole days and local VEVENTs are shared; the web tests its UTC forms itself.
	private static readonly (string Kind, object[] Args)[] Payloads =
	[
		("wifi", ["home", "pass1", 0, false]),
		("wifi", ["my;net", "p:w\\d\"", 1, true]),
		("wifi", ["open cafe", "ignored", 2, false]),
		("url", ["example.com"]),
		("url", ["https://a.example/c?d=1&e=two"]),
		("url", ["mailto:x@example.com"]),
		("url", [""]),
		("url", ["not a link"]),
		("url", ["http://"]),
		("phone", ["081-234-5678"]),
		("phone", ["+66 (81) 234.5678"]),
		("phone", [""]),
		("phone", ["12"]),
		("phone", ["08x1234567"]),
		("sms", ["0812345678", "สวัสดี & hi! (it's *ok*)", 0]),
		("sms", ["0812345678", "สวัสดี & hi! (it's *ok*)", 1]),
		("sms", ["0812345678", "Hello: there", 2]),
		("sms", ["0812345678", "", 0]),
		("sms", ["0812345678", "", 1]),
		("sms", ["", "Hello", 0]),
		("email", ["a@example.com", "Hi there", "line 1\nline 2\r\nline 3"]),
		("email", ["a@example.com", "", ""]),
		("email", ["  a@example.com ", "", "only body ~_.-"]),
		("email", ["", "", ""]),
		("email", ["not mail", "", ""]),
		("contact", ["Jane", "Doe", "081-234-5678", "jane@example.com", "Acme; Ltd", "1 Road,\nBangkok", "example.com", "a\\b, c; d"]),
		("contact", ["", "", "", "", "Acme Ltd", "", "", ""]),
		("contact", ["สมชาย", "", "", "", "", "", "", ""]),
		("contact", ["", "", "", "", "", "", "", ""]),
		("contact", ["Jane", "", "", "not mail", "", "", "", ""]),
		("contact", ["Jane", "", "12", "", "", "", "", ""]),
		("contact", ["Jane", "", "", "", "", "", "not a link", ""]),
		("event", ["Meeting", "2026-12-20T09:00:00", "2026-12-20T10:30:00", false, "Room 1, floor 2", "Bring; notes", 1, "", ""]),
		("event", ["Trip", "2026-12-20T00:00:00", "2026-12-22T00:00:00", true, "", "", 1, "", ""]),
		("event", ["Trip", "2026-12-20T00:00:00", "2026-12-22T00:00:00", true, "Chiang Mai", "Pack & go", 0, "", ""]),
		("event", ["Trip", "2026-12-20T00:00:00", "2026-12-22T00:00:00", true, "Chiang Mai", "Pack & go", 3, "", ""]),
		("event", ["Party", "2026-12-31T00:00:00", "2026-12-31T00:00:00", true, "Home", "Line 1\nLine 2", 2, "2026-12-17T03:04:05Z", "fixed@softcalc"]),
		("event", ["", "2026-12-20T09:00:00", "2026-12-20T10:00:00", false, "", "", 0, "", ""]),
		("place", ["13.7563, 100.5018"]),
		("place", ["geo:13.7563,100.5018?q=Bangkok"]),
		("place", ["https://www.google.com/maps/place/X/@13.7,100.5,17z/data=!3m1!4b1!4m6!3m5!1s0x0:0x0!8m2!3d13.7563!4d100.5018"]),
		("place", ["https://maps.app.goo.gl/AbCdEf123"]),
		("place", [""]),
		("place", ["somewhere nice"]),
		("place", ["95, 100"]),
		("event", ["Late", "2026-12-20T10:00:00", "2026-12-20T09:00:00", false, "", "", 0, "", ""]),
		("event", ["Late", "2026-12-21T00:00:00", "2026-12-20T00:00:00", true, "", "", 0, "", ""]),
	];

	private static string Payload(string kind, object[] a)
	{
		static DateTime When(object value) =>
			DateTime.Parse((string)value, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind);
		return kind switch
		{
			"wifi" => QrPayload.Wifi((string)a[0], (string)a[1], (WifiSecurity)(int)a[2], (bool)a[3]),
			"url" => QrPayload.Url((string)a[0]),
			"phone" => QrPayload.Phone((string)a[0]),
			"sms" => QrPayload.Sms((string)a[0], (string)a[1], (SmsForm)(int)a[2]),
			"email" => QrPayload.Email((string)a[0], (string)a[1], (string)a[2]),
			"contact" => QrPayload.Contact((string)a[0], (string)a[1], (string)a[2], (string)a[3], (string)a[4], (string)a[5],
				(string)a[6], (string)a[7]),
			"place" => QrPayload.Place((string)a[0]),
			"event" => QrPayload.Event((string)a[0], When(a[1]), When(a[2]), (bool)a[3], (string)a[4], (string)a[5], (EventForm)(int)a[6],
				(string)a[7] == "" ? null : When(a[7]), (string)a[8] == "" ? null : (string)a[8]),
			_ => throw new ArgumentException(kind),
		};
	}

	// Texts back in their forms' fields (Edit, owner 2026-12-17): each made text above that is not in UTC,
	// and texts from elsewhere with parts the forms cannot hold
	// Latitude and longitude found in what maps give (QrMaps.Find), and short links (W2b, owner 2026-12-17)
	private static readonly string[] Places =
	[
		"13.7563, 100.5018",
		"13.7563,100.5018",
		"geo:-33.8688,151.2093",
		"geo:13.7563,100.5018?q=Bangkok",
		"13.7563 100.5018",
		"https://www.google.com/maps/place/X/@13.7,100.5,17z/data=!3m1!4b1!4m6!3m5!1s0x0:0x0!8m2!3d13.7563!4d100.5018",
		"https://www.google.com/maps/search/?api=1&query=13.7563,100.5018",
		"https://www.google.com/maps?q=13.76,+100.53",
		"https://www.google.com/maps/search/13.7563,+100.5018",
		"https://www.google.com/maps/@13.7563,100.5018,15z",
		"https://www.openstreetmap.org/?mlat=13.7563&mlon=100.5018#map=17/13.7563/100.5018",
		"https://www.openstreetmap.org/#map=17/13.7563/100.5018",
		"https://www.bing.com/maps?cp=13.7563~100.5018&lvl=17",
		"https://www.bing.com/maps?cp=13.7563%7E100.5018",
		"https://maps.apple.com/?ll=13.7563,100.5018&q=Here",
		"https://map.longdo.com/?lat=13.7563&long=100.5018&zoom=17",
		"https://maps.app.goo.gl/AbCdEf123",
		"https://goo.gl/maps/AbCdEf",
		"https://goo.gl/other",
		"95, 100",
		"13.7, 190",
		"no place here",
	];

	// Barcodes (web QR W3, owner 2026-12-20): text, kind, bar height %, PDF417 row height, rectangle, turned
	private static readonly (string Text, string Format, int Bar, int Row, bool Rect, bool Turned)[] Barcodes =
	[
		("590123412345", "EAN_13", 40, 3, false, false),
		("5901234123457", "EAN_13", 40, 3, false, false),
		("5901234123458", "EAN_13", 40, 3, false, false),
		("59012341234", "EAN_13", 40, 3, false, false),
		("59012341234A", "EAN_13", 40, 3, false, false),
		("9638507", "EAN_8", 25, 3, false, false),
		("96385074", "EAN_8", 40, 3, false, true),
		("03600029145", "UPC_A", 40, 3, false, false),
		("0123456", "UPC_E", 40, 3, false, false),
		("01234565", "UPC_E", 40, 3, false, false),
		("01234567", "UPC_E", 40, 3, false, false),
		("2123456", "UPC_E", 40, 3, false, false),
		("CODE128 test 1", "CODE_128", 40, 3, false, false),
		("Hello, World!", "CODE_128", 60, 3, false, true),
		("CODE 39-$/+%.", "CODE_39", 40, 3, false, false),
		("code39", "CODE_39", 40, 3, false, false),
		("TEST93", "CODE_93", 40, 3, false, false),
		("test93", "CODE_93", 40, 3, false, false),
		("12345678", "ITF", 40, 3, false, false),
		("1234567", "ITF", 40, 3, false, false),
		("12a4", "ITF", 40, 3, false, false),
		("A40156B", "CODABAR", 40, 3, false, false),
		("31117013206375", "CODABAR", 40, 3, false, false),
		("12X4", "CODABAR", 40, 3, false, false),
		("สวัสดี", "CODE_128", 40, 3, false, false),
		("", "EAN_13", 40, 3, false, false),
		("Data Matrix 123", "DATA_MATRIX", 40, 3, false, false),
		("สวัสดี ครับ", "DATA_MATRIX", 40, 3, false, true),
		("PDF417 sample text", "PDF_417", 40, 3, false, false),
		("PDF417 rows 5", "PDF_417", 40, 5, false, false),
		("Aztec 2026", "AZTEC", 40, 3, false, false),
		("https://example.com/aztec", "AZTEC", 40, 3, false, true),
	];

	private static readonly string[] Edits =
	[
		"WIFI:T:WPA;S:my\\;net;P:p\\:w\\\\d\";H:true;;",
		"WIFI:S:cafe;;",
		"WIFI:T:WEP;S:old;P:k;;",
		"WIFI:T:WPA2-EAP;S:work;E:PEAP;I:me;P:pw;;",
		"https://twis.pro",
		"http://example.com/a?b=1&c=2",
		"tel:0812345678",
		"tel:+66%20812345678",
		"sms:0812345678?body=%E0%B8%AA%E0%B8%A7%20%26%20hi",
		"sms:0812345678&body=Hello%20there",
		"SMSTO:0812345678:Hello: there",
		"sms:0812345678",
		"mailto:a@example.com?subject=Hi%20there&body=line%201%0D%0Aline%202",
		"mailto:a@example.com?cc=b@example.com&subject=Hi",
		"MATMSG:TO:a@example.com;SUB:Hi;BODY:There;;",
		"BEGIN:VCARD\nVERSION:3.0\nN:Doe;Jane;;;\nFN:Jane Doe\nORG:Acme\\; Ltd\nTEL:0812345678\nEMAIL:jane@example.com\nADR:;;1 Road\\,\\nBangkok;;;;\nURL:https://example.com\nNOTE:a\\\\b\\, c\\; d\nEND:VCARD",
		"BEGIN:VCARD\nVERSION:3.0\nN:;;;;\nFN:Acme Ltd\nORG:Acme Ltd\nEND:VCARD",
		"BEGIN:VCARD\r\nVERSION:3.0\r\nN:Doe;John;Q;Dr;\r\nFN:Dr John Q Doe\r\nTITLE:Manager\r\nTEL;TYPE=CELL:081-111-1111\r\nTEL;TYPE=WORK:02-222-2222\r\nEMAIL;TYPE=INTERNET:john@example.com\r\nADR;TYPE=WORK:;;99 Road;Bangkok;;10110;Thailand\r\nBDAY:1990-01-02\r\nNOTE:Met at the fair\r\nEND:VCARD",
		"MECARD:N:Doe,Jane;TEL:0812345678;EMAIL:jane@example.com;NICKNAME:JD;;",
		"BEGIN:VEVENT\nSUMMARY:Meeting\nDTSTART:20261220T090000\nDTEND:20261220T103000\nLOCATION:Room 1\\, floor 2\nDESCRIPTION:Bring\\; notes\nEND:VEVENT",
		"BEGIN:VEVENT\nSUMMARY:Trip\nDTSTART;VALUE=DATE:20261220\nDTEND;VALUE=DATE:20261223\nEND:VEVENT",
		"BEGIN:VEVENT\nSUMMARY:Weekly\nDTSTART:20261220T090000\nDTEND:20261220T100000\nRRULE:FREQ=WEEKLY\nEND:VEVENT",
		"BEGIN:VCALENDAR\r\nVERSION:2.0\r\nPRODID:-//SoftCalc//QR Code//EN\r\nBEGIN:VEVENT\r\nUID:fixed@softcalc\r\nDTSTAMP:20261217T030405Z\r\nSUMMARY:Party\r\nDTSTART;VALUE=DATE:20261231\r\nDTEND;VALUE=DATE:20270101\r\nLOCATION:Home\r\nDESCRIPTION:Line 1\\nLine 2\r\nEND:VEVENT\r\nEND:VCALENDAR",
		"https://calendar.google.com/calendar/render?action=TEMPLATE&text=Trip&dates=20261220/20261223&location=Chiang%20Mai&details=Pack%20%26%20go",
		"https://outlook.live.com/calendar/0/action/compose?subject=Trip&startdt=2026-12-20&enddt=2026-12-23&allday=true&location=Chiang%20Mai&body=Pack%20%26%20go",
		"00020101021129370016A000000677010111011300668123456785802TH53037646304E1C2",
		"00020101021229370016A000000677010111021312345678901235802TH5303764540512.506304ABCD",
		"geo:13.7563,100.5018",
		"just some text",
		"2+3 = 5",
	];

	[Fact]
	public void TheSharedFileHoldsTheDesktopsAnswers()
	{
		string path = Path.Combine(Root(), "data", "qr-cases.json");
		var options = new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
		string now = Build().ToJsonString(options).Replace("\r\n", "\n") + "\n";
		if (Environment.GetEnvironmentVariable("SOFTCALC_WRITE_QR_CASES") == "1")
		{
			File.WriteAllText(path, now);
		}
		Assert.Equal(now, File.ReadAllText(path).Replace("\r\n", "\n"));
	}

	private static JsonObject Build()
	{
		var kinds = new JsonArray();
		foreach (var (text, format) in Kinds)
		{
			var found = QrReader.Kind(text, format);
			kinds.Add(new JsonObject
			{
				["text"] = text,
				["format"] = format.ToString(),
				["kind"] = found.Kind.ToString(),
				["label"] = found.Label,
				["formatName"] = found.Format,
				["network"] = found.Network,
				["password"] = found.Password,
				["brief"] = QrReader.Brief(text),
			});
		}
		var payments = new JsonArray();
		foreach (var (id, amount) in Payments)
		{
			var (text, error) = PromptPay.Make(id, amount);
			payments.Add(new JsonObject
			{
				["id"] = id,
				["amount"] = amount?.ToString(System.Globalization.CultureInfo.InvariantCulture),
				["text"] = text,
				["error"] = error,
			});
		}
		var codes = new JsonArray();
		foreach (var (text, level, mask, version) in Codes)
		{
			var made = QrCode.Make(text, new QrOptions(level, mask, QrOptions.StandardWeights, version));
			var item = new JsonObject
			{
				["text"] = text,
				["level"] = level?.ToString(),
				["mask"] = mask,
				["version"] = version,
				["error"] = made.Error,
			};
			if (made.Code is { } code)
			{
				item["madeLevel"] = code.Level.ToString();
				item["madeVersion"] = code.Version;
				item["madeMask"] = code.Mask;
				item["auto"] = made.AutoMask;
				var rows = new JsonArray();
				for (int y = code.QuietY; y < code.Height - code.QuietY; y++)
				{
					var row = new char[code.Width - 2 * code.QuietX];
					for (int x = 0; x < row.Length; x++)
					{
						row[x] = code.Modules[y, x + code.QuietX] ? '#' : '.';
					}
					rows.Add(new string(row));
				}
				item["rows"] = rows;
				var scores = new JsonArray();
				foreach (var s in made.Scores)
				{
					scores.Add(new JsonArray(s.N1, s.N2, s.N3, s.N4, Math.Round(s.Dark, 4), s.Total));
				}
				item["scores"] = scores;
			}
			codes.Add(item);
		}
		var barcodes = new JsonArray();
		foreach (var (text, format, bar, row, rect, turned) in Barcodes)
		{
			var made = Barcode.Make(text, QrOptions.Auto with { Format = format, BarHeight = bar, RowHeight = row, Rectangle = rect, Turned = turned });
			var item = new JsonObject
			{
				["text"] = text,
				["format"] = format,
				["bar"] = bar,
				["row"] = row,
				["turned"] = turned,
				["error"] = made.Error,
				["note"] = made.Note,
			};
			if (made.Code is { } code)
			{
				item["reads"] = code.Content ?? text;
				item["quietX"] = code.QuietX;
				item["quietY"] = code.QuietY;
				var rows = new JsonArray();
				for (int y = 0; y < code.Height; y++)
				{
					var line = new char[code.Width];
					for (int x = 0; x < code.Width; x++)
					{
						line[x] = code.Modules[y, x] ? '#' : '.';
					}
					rows.Add(new string(line));
				}
				item["rows"] = rows;
			}
			barcodes.Add(item);
		}
		var payloads = new JsonArray();
		foreach (var (kind, args) in Payloads)
		{
			var item = new JsonObject { ["kind"] = kind, ["args"] = JsonSerializer.SerializeToNode(args) };
			try
			{
				item["text"] = Payload(kind, args);
			}
			catch (QrFieldException wrong)
			{
				item["field"] = wrong.Field;
				item["error"] = wrong.Message;
			}
			payloads.Add(item);
		}
		var places = new JsonArray();
		foreach (string text in Places)
		{
			var found = QrMaps.Find(text);
			places.Add(new JsonObject
			{
				["text"] = text,
				["lat"] = found?.Lat,
				["lon"] = found?.Lon,
				["short"] = QrMaps.IsShortLink(text),
				["links"] = found is { } at ? new JsonArray(QrMaps.Sites.Select(site => (JsonNode?)JsonValue.Create(site.Link(at.Lat, at.Lon))).ToArray()) : null,
			});
		}
		var edits = new JsonArray();
		foreach (string text in Edits)
		{
			var item = new JsonObject { ["text"] = text };
			if (QrFields.Read(text) is { } found)
			{
				item["form"] = found.Form;
				var values = new JsonArray();
				foreach (object value in found.Values)
				{
					values.Add(value switch
					{
						DateTime time => JsonValue.Create(time.ToString("yyyy-MM-dd'T'HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture)),
						bool on => JsonValue.Create(on),
						int index => JsonValue.Create(index),
						_ => JsonValue.Create((string)value),
					});
				}
				item["values"] = values;
				item["keptOut"] = new JsonArray(found.KeptOut.Select(part => (JsonNode?)JsonValue.Create(part)).ToArray());
				item["noteField"] = found.NoteField;
				item["extra"] = found.Extra;
			}
			edits.Add(item);
		}
		return new JsonObject
		{
			["about"] = "The desktop's QR answers (ui/SoftCalc.Tests/QrCasesTests.cs writes them); the web checks itself against them",
			["kinds"] = kinds,
			["promptpay"] = payments,
			["codes"] = codes,
			["payloads"] = payloads,
			["edits"] = edits,
			["places"] = places,
			["barcodes"] = barcodes,
		};
	}

	private static string Root()
	{
		var folder = new DirectoryInfo(AppContext.BaseDirectory);
		while (folder != null && !Directory.Exists(Path.Combine(folder.FullName, "data")))
		{
			folder = folder.Parent;
		}
		return folder?.FullName ?? throw new DirectoryNotFoundException("data folder not found");
	}
}
