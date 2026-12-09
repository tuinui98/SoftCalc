// PromptPayTests.cs - PromptPay codes made and read (owner 2026-12-08; Logic/PromptPay.cs)

using SoftCalc.Logic;

namespace SoftCalc.Tests;

public class PromptPayTests
{
	[Fact]
	public void Crc16CheckValue()
	{
		Assert.Equal(0x29B1, PromptPay.Crc16("123456789"));    // CRC-16/CCITT-FALSE's published check value
	}

	[Theory]
	[InlineData("081-234-5678", null, "00020101021129370016A000000677010111011300668123456785802TH53037646304")]
	[InlineData("+66 81 234 5678", null, "00020101021129370016A000000677010111011300668123456785802TH53037646304")]
	[InlineData("1234567890123", "150", "00020101021229370016A000000677010111021312345678901235802TH5303764540615" + "0.006304")]
	[InlineData("123456789012345", "1234.5", "00020101021229390016A000000677010111031512345678901234" + "55802TH530376454071234.506304")]
	public void Text(string id, string? amount, string expected)
	{
		var (text, error) = PromptPay.Make(id, amount == null ? null : decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture));
		Assert.Null(error);
		Assert.Equal(expected, text![..^4]);
		Assert.Equal(PromptPay.Crc16(text[..^4]).ToString("X4"), text[^4..]);
	}

	[Theory]
	[InlineData("081234567")]
	[InlineData("12345")]
	[InlineData("0812345678x")]
	public void BadIds(string id)
	{
		Assert.StartsWith("A PromptPay ID", PromptPay.Make(id, null).Error);
	}

	[Theory]
	[InlineData("0", "The amount must be more than 0")]
	[InlineData("1.234", "The amount has at most 2 decimals (satang)")]
	[InlineData("10000000000", "The amount is too large")]
	public void BadAmounts(string amount, string error)
	{
		Assert.Equal(error, PromptPay.Make("0812345678", decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture)).Error);
	}

	[Fact]
	public void ReadBack()
	{
		string text = PromptPay.Make("0812345678", 99.5m).Text!;
		var code = PromptPay.Read(text)!;
		Assert.Equal("0812345678", code.Id);
		Assert.Equal("phone", code.IdKind);
		Assert.Equal(99.5m, code.Amount);
		Assert.True(code.ChecksumGood);
		Assert.Equal("081-234-5678", PromptPay.Shown(code));
		Assert.Null(PromptPay.Read(PromptPay.Make("1234567890123", null).Text!)!.Amount);
	}

	[Fact]
	public void AWrongChecksumIsSaid()
	{
		string text = PromptPay.Make("0812345678", 100m).Text!;
		string broken = text[..^4] + (text[^4..] == "0000" ? "0001" : "0000");
		Assert.False(PromptPay.Read(broken)!.ChecksumGood);
		Assert.Contains("checksum is wrong", QrReader.Kind(broken).Label);
	}

	[Fact]
	public void KindNamesPayeeAndAmount()
	{
		var found = QrReader.Kind(PromptPay.Make("0812345678", 1234.5m).Text!);
		Assert.Equal(QrKind.Payment, found.Kind);
		Assert.StartsWith("a PromptPay code to 081-234-5678 (phone), ", found.Label);
		Assert.EndsWith(" baht", found.Label);
		Assert.Equal("a payment code (EMVCo)", QrReader.Kind("000201010211").Label);
	}

	[Fact]
	public void ReadFromAPicture()
	{
		string text = PromptPay.Make("0812345678", 50m).Text!;
		using var picture = QrCode.Make(text).Code!.Picture(4);
		Assert.Equal(text, Assert.Single(QrReader.Read(picture)).Text);
	}
}
