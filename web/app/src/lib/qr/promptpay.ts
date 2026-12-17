// promptpay.ts - PromptPay codes to be paid, made and read (a port of the desktop's PromptPay.cs)
//
// The Thai QR payment form (EMVCo): fields of a 2-digit tag, a 2-digit
// length and the value. 00 format 01; 01 11 (no amount, used again) or 12
// (an amount, one payment); 29 PromptPay: 00 its AID, then 01 a phone
// (0066 and the number without its 0, 13 digits), 02 a national or tax ID
// (13) or 03 an e-wallet ID (15); 58 TH; 53 764 (baht); 54 the amount;
// 63 the CRC-16/CCITT-FALSE of all before it, "6304" included.
// A code to receive money only: SoftCalc pays nothing. Checked against
// data/qr-cases.json (the desktop's answers).

const AID = "A000000677010111";    // PromptPay credit transfer
export const MAX_AMOUNT = 9_999_999_999.99;    // the amount field holds 13 characters

// A PromptPay code read: who is paid (as typed: a phone with its 0), the amount if fixed
export interface PromptPayCode
{
	id: string;
	idKind: string;
	amount: number | null;
	checksumGood: boolean;
}

function field(tag: string, value: string): string
{
	return tag + String(value.length).padStart(2, "0") + value;
}

// The code's text, or the reason there is none. id: digits, with or without - and spaces;
// amount: a decimal text ("12.5") or null
export function make(id: string, amount: string | null): { text: string | null; error: string | null }
{
	const digits = id.replace(/[^0-9]/g, "");
	const account = digits.length === 10 && digits[0] === "0" ? field("01", "0066" + digits.slice(1))
		: digits.length === 11 && digits.startsWith("66") ? field("01", "00" + digits)
		: digits.length === 13 ? field("02", digits)
		: digits.length === 15 ? field("03", digits)
		: null;
	if (account === null || /[^0-9\- +]/.test(id))
		return { text: null, error: "A PromptPay ID is a phone number (10 digits), a national or tax ID (13) or an e-wallet ID (15)" };
	let shown: string | null = null;
	if (amount !== null)
	{
		const value = Number(amount);
		if (!(value > 0))
			return { text: null, error: "The amount must be more than 0" };
		if (value > MAX_AMOUNT)
			return { text: null, error: "The amount is too large" };
		if (!/^\d*(\.\d{0,2})?$/.test(amount.trim().replace(/(\.\d*?)0+$/, "$1")))
			return { text: null, error: "The amount has at most 2 decimals (satang)" };
		shown = value.toFixed(2);
	}
	let text = field("00", "01") + field("01", shown === null ? "11" : "12") + field("29", field("00", AID) + account)
		+ field("58", "TH") + field("53", "764");
	if (shown !== null)
		text += field("54", shown);
	text += "6304";
	return { text: text + hex4(crc16(text)), error: null };
}

// A PromptPay code's payee and amount, or null when the text is not one
export function read(text: string): PromptPayCode | null
{
	const fields = split(text);
	const merchant = fields?.get("29");
	const inner = merchant === undefined ? null : split(merchant);
	if (!fields || !inner || inner.get("00") !== AID)
		return null;
	let id: string;
	let idKind: string;
	const phone = inner.get("01");
	if (phone !== undefined && phone.length === 13 && phone.startsWith("0066"))
	{
		id = "0" + phone.slice(4);
		idKind = "phone";
	}
	else if (inner.has("02"))
	{
		id = inner.get("02")!;
		idKind = "national or tax ID";
	}
	else if (inner.has("03"))
	{
		id = inner.get("03")!;
		idKind = "e-wallet";
	}
	else
	{
		return null;
	}
	const shown = fields.get("54");
	const amount = shown !== undefined && /^\d*\.?\d*$/.test(shown) && shown !== "" && shown !== "." ? Number(shown) : null;
	const checksumGood = text.length >= 8 && text.slice(-8, -4) === "6304"
		&& text.slice(-4).toUpperCase() === hex4(crc16(text.slice(0, -4)));
	return { id, idKind, amount, checksumGood };
}

// An ID as people write it: a phone 081-234-5678, others as they are
export function shown(code: PromptPayCode): string
{
	return code.idKind === "phone" && code.id.length === 10
		? `${code.id.slice(0, 3)}-${code.id.slice(3, 6)}-${code.id.slice(6)}` : code.id;
}

// The fields of a text, tag to value; null when it does not split into fields
function split(text: string): Map<string, string> | null
{
	const fields = new Map<string, string>();
	let at = 0;
	while (at < text.length)
	{
		const size = text.slice(at + 2, at + 4);
		if (at + 4 > text.length || !/^\d\d$/.test(size) || at + 4 + Number(size) > text.length)
			return null;
		fields.set(text.slice(at, at + 2), text.slice(at + 4, at + 4 + Number(size)));
		at += 4 + Number(size);
	}
	return fields;
}

// CRC-16/CCITT-FALSE (polynomial 1021, start FFFF) of a text's bytes (ASCII; others as ?)
export function crc16(text: string): number
{
	let crc = 0xFFFF;
	for (const ch of text)
	{
		const code = ch.charCodeAt(0);
		crc ^= (code < 128 ? code : 63) << 8;
		for (let i = 0; i < 8; i++)
			crc = (crc & 0x8000) !== 0 ? ((crc << 1) ^ 0x1021) & 0xFFFF : (crc << 1) & 0xFFFF;
	}
	return crc;
}

function hex4(value: number): string
{
	return value.toString(16).toUpperCase().padStart(4, "0");
}
