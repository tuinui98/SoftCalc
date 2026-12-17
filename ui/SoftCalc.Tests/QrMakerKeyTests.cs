// QrMakerKeyTests.cs - Every form under Make has the key QrFields gives its texts (Edit, owner 2026-12-17)

using SoftCalc.Logic;
using SoftCalc.UI;

namespace SoftCalc.Tests;

public class QrMakerKeyTests
{
	[Theory]
	[InlineData("tel:0812345678", "phone")]
	[InlineData("sms:0812345678?body=Hi", "sms")]
	[InlineData("mailto:a@example.com?subject=Hi", "email")]
	[InlineData("BEGIN:VCARD\nVERSION:3.0\nN:Doe;Jane;;;\nEND:VCARD", "contact")]
	[InlineData("BEGIN:VEVENT\nSUMMARY:A\nDTSTART:20261220T090000\nEND:VEVENT", "event")]
	[InlineData("geo:13.7563,100.5018", "place")]
	public void EachTextFindsItsForm(string text, string key)
	{
		var found = QrFields.Read(text);
		Assert.NotNull(found);
		Assert.Equal(key, found.Form);
		Assert.Contains(QrMakeDialog.Makers, maker => maker.Key == found.Form);
	}

	[Fact]
	public void TheLinkFormIsLink() => Assert.Equal("link", QrMakeDialog.Link.Key);
}
