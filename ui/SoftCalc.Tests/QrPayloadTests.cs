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
		Assert.Equal("SMSTO:1234:Hi there", QrPayload.Sms("1234", "Hi there"));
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
			QrPayload.Event("Party, home", start, start.AddHours(4), false, "Bangkok", ""));
		Assert.Equal("BEGIN:VEVENT\nSUMMARY:Trip\nDTSTART;VALUE=DATE:20261231\nDTEND;VALUE=DATE:20270103\nEND:VEVENT",
			QrPayload.Event("Trip", start, start.AddDays(2), true, "", ""));
		Assert.Equal(2, Assert.Throws<QrFieldException>(() => QrPayload.Event("x", start, start.AddMinutes(-1), false, "", "")).Field);
		Assert.Equal(0, Assert.Throws<QrFieldException>(() => QrPayload.Event(" ", start, start, false, "", "")).Field);
	}

	[Theory]
	[InlineData("13.7563, 100.5018", "geo:13.7563,100.5018")]
	[InlineData("-33.86 151.21", "geo:-33.86,151.21")]
	public void APlace(string typed, string expected) => Assert.Equal(expected, QrPayload.Place(typed));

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
			(QrPayload.Email("a@b.co", "s", "b"), QrKind.Email, "a@b.co"),
			(QrPayload.Contact("สมชาย", "Doe", "", "", "", "", "", ""), QrKind.Contact, "สมชาย Doe"),
			(QrPayload.Event("Party", start, start.AddHours(1), false, "", ""), QrKind.Event, "Party"),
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
