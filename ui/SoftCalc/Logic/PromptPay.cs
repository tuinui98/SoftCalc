// PromptPay.cs - PromptPay codes to be paid, made and read (owner 2026-12-08, QR window round 3)
//
// The Thai QR payment form (EMVCo): fields of a 2-digit tag, a 2-digit
// length and the value. 00 format 01; 01 11 (no amount, used again) or 12
// (an amount, one payment); 29 PromptPay: 00 its AID, then 01 a phone
// (0066 and the number without its 0, 13 digits), 02 a national or tax ID
// (13) or 03 an e-wallet ID (15); 58 TH; 53 764 (baht); 54 the amount;
// 63 the CRC-16/CCITT-FALSE of all before it, "6304" included.
// A code to receive money only: SoftCalc pays nothing.

using System.Globalization;
using System.Text;

namespace SoftCalc.Logic;

/// <summary>A PromptPay code read: who is paid (as typed: a phone with its 0), the amount if fixed.</summary>
internal sealed record PromptPayCode(string Id, string IdKind, decimal? Amount, bool ChecksumGood);

internal static class PromptPay
{
	private const string Aid = "A000000677010111";    // PromptPay credit transfer
	public const decimal MaxAmount = 9_999_999_999.99m;    // the amount field holds 13 characters

	/// <summary>The code's text, or the reason there is none. id: digits, with or without - and spaces.</summary>
	public static (string? Text, string? Error) Make(string id, decimal? amount)
	{
		string digits = new(id.Where(char.IsAsciiDigit).ToArray());
		string? account = digits.Length switch
		{
			10 when digits[0] == '0' => Field("01", "0066" + digits[1..]),
			11 when digits.StartsWith("66", StringComparison.Ordinal) => Field("01", "00" + digits),
			13 => Field("02", digits),
			15 => Field("03", digits),
			_ => null,
		};
		if (account == null || id.Any(c => !char.IsAsciiDigit(c) && c is not ('-' or ' ' or '+')))
		{
			return (null, "A PromptPay ID is a phone number (10 digits), a national or tax ID (13) or an e-wallet ID (15)");
		}
		if (amount is { } a && (a <= 0 || a > MaxAmount || decimal.Round(a, 2) != a))
		{
			return (null, a <= 0 ? "The amount must be more than 0" : a > MaxAmount ? "The amount is too large"
				: "The amount has at most 2 decimals (satang)");
		}
		var text = new StringBuilder();
		text.Append(Field("00", "01"));
		text.Append(Field("01", amount == null ? "11" : "12"));
		text.Append(Field("29", Field("00", Aid) + account));
		text.Append(Field("58", "TH"));
		text.Append(Field("53", "764"));
		if (amount is { } fixedAmount)
		{
			text.Append(Field("54", fixedAmount.ToString("0.00", CultureInfo.InvariantCulture)));
		}
		text.Append("6304");
		text.Append(Crc16(text.ToString()).ToString("X4"));
		return (text.ToString(), null);
	}

	/// <summary>A PromptPay code's payee and amount, or null when the text is not one.</summary>
	public static PromptPayCode? Read(string text)
	{
		var fields = Fields(text);
		if (fields == null || !fields.TryGetValue("29", out string? merchant) || Fields(merchant) is not { } inner
			|| !inner.TryGetValue("00", out string? aid) || aid != Aid)
		{
			return null;
		}
		string id;
		string kind;
		if (inner.TryGetValue("01", out string? phone) && phone.Length == 13 && phone.StartsWith("0066", StringComparison.Ordinal))
		{
			id = "0" + phone[4..];
			kind = "phone";
		}
		else if (inner.TryGetValue("02", out string? national))
		{
			id = national;
			kind = "national or tax ID";
		}
		else if (inner.TryGetValue("03", out string? wallet))
		{
			id = wallet;
			kind = "e-wallet";
		}
		else
		{
			return null;
		}
		decimal? amount = fields.TryGetValue("54", out string? shown)
			&& decimal.TryParse(shown, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal value) ? value : null;
		bool good = text.Length >= 8 && text[^8..^4] == "6304"
			&& string.Equals(text[^4..], Crc16(text[..^4]).ToString("X4"), StringComparison.OrdinalIgnoreCase);
		return new PromptPayCode(id, kind, amount, good);
	}

	/// <summary>An ID as people write it: a phone 081-234-5678, others as they are.</summary>
	public static string Shown(PromptPayCode code) =>
		code.IdKind == "phone" && code.Id.Length == 10 ? $"{code.Id[..3]}-{code.Id[3..6]}-{code.Id[6..]}" : code.Id;

	private static string Field(string tag, string value) => tag + value.Length.ToString("00") + value;

	// The fields of a text, tag to value; null when it does not split into fields
	private static Dictionary<string, string>? Fields(string text)
	{
		var fields = new Dictionary<string, string>();
		int at = 0;
		while (at < text.Length)
		{
			if (at + 4 > text.Length || !int.TryParse(text.AsSpan(at + 2, 2), NumberStyles.None, CultureInfo.InvariantCulture, out int length)
				|| at + 4 + length > text.Length)
			{
				return null;
			}
			fields[text.Substring(at, 2)] = text.Substring(at + 4, length);
			at += 4 + length;
		}
		return fields;
	}

	/// <summary>CRC-16/CCITT-FALSE (polynomial 1021, start FFFF) of a text's bytes.</summary>
	public static int Crc16(string text)
	{
		int crc = 0xFFFF;
		foreach (byte b in Encoding.ASCII.GetBytes(text))
		{
			crc ^= b << 8;
			for (int i = 0; i < 8; i++)
			{
				crc = (crc & 0x8000) != 0 ? ((crc << 1) ^ 0x1021) & 0xFFFF : (crc << 1) & 0xFFFF;
			}
		}
		return crc;
	}
}
