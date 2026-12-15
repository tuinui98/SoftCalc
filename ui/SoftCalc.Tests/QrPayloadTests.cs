// QrPayloadTests.cs - Codes phones act on: link, phone, SMS, e-mail, contact, event, place (owner 2026-12-15)

using SoftCalc.Logic;
using Xunit;

namespace SoftCalc.Tests;

public class QrPayloadTests
{
	[Theory]
	[InlineData("example.com/a?b=1", "https://example.com/a?b=1")]
	[InlineData("  http://x.org  ", "http://x.org")]
	[InlineData("ftp://files.x.org/a", "ftp://files.x.org/a")]
	public void ALinkGetsItsScheme(string typed, string expected) => Assert.Equal(expected, QrPayload.Url(typed));

	[Theory]
	[InlineData("")]
	[InlineData("two words")]
	public void NotALinkIsSaid(string typed) => Assert.Throws<QrFieldException>(() => QrPayload.Url(typed));

	[Fact]
	public void PhoneAndTextMessage()
	{
		Assert.Equal("tel:+66812345678", QrPayload.Phone("+66 81-234 5678"));
		Assert.Equal("tel:0812345678", QrPayload.Phone("(081) 234.5678"));
		Assert.Equal("SMSTO:1234:Hi there", QrPayload.Sms("1234", "Hi there", SmsForm.Smsto));
		var wrong = Assert.Throws<QrFieldException>(() => QrPayload.Phone("12a4"));
		Assert.Equal(0, wrong.Field);
		Assert.Throws<QrFieldException>(() => QrPayload.Sms("", "x"));
	}

	[Fact]
	public void EmailWithSubjectAndBody()
	{
		Assert.Equal("mailto:a@b.co", QrPayload.Email("a@b.co", "", ""));
		Assert.Equal("mailto:a@b.co?subject=Price%20%26%20tax&body=1%0D%0A2", QrPayload.Email(" a@b.co ", "Price & tax", "1\n2"));
		Assert.Throws<QrFieldException>(() => QrPayload.Email("ab.co", "", ""));
	}

	[Fact]
	public void AContactIsAVCard()
	{
		string card = QrPayload.Contact("สมชาย", "Doe", "081 234 5678", "s@x.th", "A, B; C", "1 Road\nBangkok", "x.th", "");
		Assert.Equal("BEGIN:VCARD\nVERSION:3.0\nN:Doe;สมชาย;;;\nFN:สมชาย Doe\nORG:A\\, B\\; C\nTEL:0812345678\nEMAIL:s@x.th\n"
			+ "ADR:;;1 Road\\nBangkok;;;;\nURL:https://x.th\nEND:VCARD", card);
		Assert.Equal(0, Assert.Throws<QrFieldException>(() => QrPayload.Contact("", "", "1234", "", "", "", "", "")).Field);
		Assert.Equal(3, Assert.Throws<QrFieldException>(() => QrPayload.Contact("A", "", "", "nope", "", "", "", "")).Field);
		Assert.Equal(6, Assert.Throws<QrFieldException>(() => QrPayload.Contact("A", "", "", "", "", "", "a b", "")).Field);
	}

	[Fact]
	public void AnEventAtTimesOrWholeDays()
	{
		var start = new DateTime(2026, 12, 31, 19, 30, 0);
		Assert.Equal("BEGIN:VEVENT\nSUMMARY:Party\\, home\nDTSTART:20261231T193000\nDTEND:20261231T233000\nLOCATION:Bangkok\nEND:VEVENT",
			QrPayload.Event("Party, home", start, start.AddHours(4), false, "Bangkok", "", EventForm.Vevent));
		Assert.Equal("BEGIN:VEVENT\nSUMMARY:Trip\nDTSTART;VALUE=DATE:20261231\nDTEND;VALUE=DATE:20270103\nEND:VEVENT",
			QrPayload.Event("Trip", start, start.AddDays(2), true, "", "", EventForm.Vevent));
		Assert.Equal(2, Assert.Throws<QrFieldException>(() => QrPayload.Event("x", start, start.AddMinutes(-1), false, "", "")).Field);
		Assert.Equal(0, Assert.Throws<QrFieldException>(() => QrPayload.Event(" ", start, start, false, "", "")).Field);
	}

	[Fact]
	public void TextMessageForms()
	{
		Assert.Equal("sms:1234?body=Hi%20there", QrPayload.Sms("1234", "Hi there", SmsForm.Android));
		Assert.Equal("sms:1234&body=Hi%20there", QrPayload.Sms("1234", "Hi there", SmsForm.Iphone));
		Assert.Equal("sms:1234", QrPayload.Sms("1234", "", SmsForm.Iphone));
		Assert.Equal("SMS 1234", QrReader.Brief(QrPayload.Sms("1234", "x", SmsForm.Iphone)));
		Assert.Equal(QrKind.Sms, QrReader.Kind(QrPayload.Sms("1234", "x", SmsForm.Android)).Kind);
	}

	[Fact]
	public void EventForms()
	{
		var start = new DateTime(2026, 12, 31, 19, 30, 0, DateTimeKind.Utc);
		var stamp = new DateTime(2026, 12, 15, 1, 2, 3, DateTimeKind.Utc);
		Assert.Equal("BEGIN:VCALENDAR\r\nVERSION:2.0\r\nPRODID:-//SoftCalc//QR Code//EN\r\nBEGIN:VEVENT\r\nUID:u1\r\n"
			+ "DTSTAMP:20261215T010203Z\r\nSUMMARY:Party\r\nDTSTART:20261231T193000Z\r\nDTEND:20261231T203000Z\r\n"
			+ "END:VEVENT\r\nEND:VCALENDAR",
			QrPayload.Event("Party", start, start.AddHours(1), false, "", "", EventForm.Icalendar, stamp, "u1"));
		Assert.Equal("https://calendar.google.com/calendar/render?action=TEMPLATE&text=Party%20%26%20cake"
			+ "&dates=20261231T193000Z/20261231T203000Z&location=Bangkok",
			QrPayload.Event("Party & cake", start, start.AddHours(1), false, "Bangkok", "", EventForm.Google));
		Assert.Equal("https://calendar.google.com/calendar/render?action=TEMPLATE&text=Trip&dates=20261231/20270102",
			QrPayload.Event("Trip", start, start.AddDays(1), true, "", "", EventForm.Google));
		Assert.Equal("https://outlook.live.com/calendar/0/action/compose?subject=Party"
			+ "&startdt=2026-12-31T19%3A30%3A00Z&enddt=2026-12-31T20%3A30%3A00Z&body=bring%20food",
			QrPayload.Event("Party", start, start.AddHours(1), false, "", "bring food", EventForm.Outlook));
		Assert.Equal("https://outlook.live.com/calendar/0/action/compose?subject=Trip&startdt=2026-12-31&enddt=2027-01-01&allday=true",
			QrPayload.Event("Trip", start, start, true, "", "", EventForm.Outlook));
		string whole = QrPayload.Event("Party", start, start.AddHours(1), false, "", "", EventForm.Icalendar);
		using var picture = QrCode.Make(whole).Code!.Picture(4);
		var found = Assert.Single(QrReader.Read(picture));
		Assert.Equal(QrKind.Event, found.Kind);
		Assert.Equal("Party", QrReader.Brief(whole));
	}

	[Theory]
	[InlineData("13.7563, 100.5018", "geo:13.7563,100.5018")]
	[InlineData("-33.86 151.21", "geo:-33.86,151.21")]
	[InlineData("geo:13.75,100.5?q=x", "geo:13.75,100.5")]
	[InlineData("https://www.google.com/maps/place/Wat+Pho/@13.7465,100.4927,17z/data=!3m1!4b1!4m6!3m5!3d13.7463!4d100.4934", "geo:13.7463,100.4934")]
	[InlineData("https://www.google.com/maps/@13.7465,100.4927,15z", "geo:13.7465,100.4927")]
	[InlineData("https://maps.google.com/?q=13.7465,100.4927", "geo:13.7465,100.4927")]
	[InlineData("https://www.google.com/maps/search/?api=1&query=13.7%2C100.5", "geo:13.7,100.5")]
	[InlineData("https://www.openstreetmap.org/?mlat=13.75&mlon=100.49#map=17/13.75/100.49", "geo:13.75,100.49")]
	[InlineData("https://www.openstreetmap.org/#map=16/13.7563/100.5018", "geo:13.7563,100.5018")]
	[InlineData("https://www.bing.com/maps?cp=13.75~100.49&lvl=17", "geo:13.75,100.49")]
	[InlineData("https://maps.apple.com/?ll=13.75,100.49&q=Pin", "geo:13.75,100.49")]
	[InlineData("https://map.longdo.com/?lat=13.75&long=100.49&zoom=17", "geo:13.75,100.49")]
	[InlineData("https://www.google.com/maps/search/13.765456,+100.538201?entry=tts&g_ep=Eg", "geo:13.765456,100.538201")]
	public void APlace(string typed, string expected) => Assert.Equal(expected, QrPayload.Place(typed));

	[Fact]
	public void MapLinksAndShortLinks()
	{
		foreach (var site in QrMaps.Sites)
		{
			Assert.Equal(("13.75", "100.49"), QrMaps.Find(site.Link("13.75", "100.49")));
		}
		Assert.True(QrMaps.IsShortLink("https://maps.app.goo.gl/AbC123"));
		Assert.True(QrMaps.IsShortLink("https://goo.gl/maps/AbC123"));
		Assert.False(QrMaps.IsShortLink("https://goo.gl/other"));
		Assert.Contains("Look up", Assert.Throws<QrFieldException>(() => QrPayload.Place("https://maps.app.goo.gl/AbC123")).Message);
	}

	[Theory]
	[InlineData("")]
	[InlineData("91, 0")]
	[InlineData("0, 181")]
	[InlineData("Bangkok")]
	public void NotAPlaceIsSaid(string typed) => Assert.Throws<QrFieldException>(() => QrPayload.Place(typed));

	// each read back as its kind, with its short line for the caption
	[Fact]
	public void EachReadsAsItsKind()
	{
		var start = new DateTime(2026, 12, 31, 19, 30, 0);
		(string Text, QrKind Kind, string Brief)[] cases =
		{
			(QrPayload.Url("example.com"), QrKind.Link, ""),
			(QrPayload.Phone("+66 81 234 5678"), QrKind.Phone, "+66812345678"),
			(QrPayload.Sms("1234", "hi"), QrKind.Sms, "SMS 1234"),
			(QrPayload.Sms("1234", "hi", SmsForm.Smsto), QrKind.Sms, "SMS 1234"),
			(QrPayload.Email("a@b.co", "s", "b"), QrKind.Email, "a@b.co"),
			(QrPayload.Contact("สมชาย", "Doe", "", "", "", "", "", ""), QrKind.Contact, "สมชาย Doe"),
			(QrPayload.Event("Party", start, start.AddHours(1), false, "", "", EventForm.Vevent), QrKind.Event, "Party"),
			(QrPayload.Place("13.75, 100.5"), QrKind.Place, "13.75, 100.5"),
		};
		foreach (var (text, kind, brief) in cases)
		{
			using var picture = QrCode.Make(text).Code!.Picture(4);
			var found = Assert.Single(QrReader.Read(picture));
			Assert.Equal(text, found.Text);
			Assert.Equal(kind, found.Kind);
			Assert.Equal(brief.Length > 0 ? brief : null, QrReader.Brief(text));
		}
	}
}
