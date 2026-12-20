// barcode.ts - A text as a 1D barcode or a 2D code other than QR, as the desktop's Barcode.cs (web QR W3)
//
// zxing-wasm encodes, as for QR; the bars or modules come out as a QrCode
// (dark modules without the quiet zone, and that zone's width each way) so
// the view draws and saves them the same way. Each kind's text is checked
// first, with the desktop's words: EAN and UPC take digits and add their
// check digit (or check the one typed), Code 39 and 93 their own letters,
// ITF an even count of digits, Codabar digits and - $ : / . + (A-D at the
// ends; A added at both when none); 1D codes take no Thai (2D ones do, as
// UTF-8).
//
// Height (owner 2026-12-16): a 1D code's bars a share of its width; a PDF417
// row a number of modules high. Data Matrix: Square, or Auto, the library's
// smallest, which may be a rectangle (zxing-wasm cannot force a rectangle;
// owner 2026-12-20 OK). Turned: a quarter turn clockwise, quiet zone and all.
// Code 128, Codabar, PDF417, Data Matrix and Aztec may differ from the
// desktop's modules (each library packs the text its own way); both read
// back the same text (tests/qr.test.ts against data/qr-cases.json).

import { load, type QrCode } from "./code";

export interface BarcodeKind
{
	format: string;    // the desktop's (ZXing.Net's) name, kept in settings
	writes: string;    // zxing-wasm's
	name: string;
	is2D: boolean;
}

export const KINDS: BarcodeKind[] =
[
	{ format: "EAN_13", writes: "EAN13", name: "EAN-13", is2D: false },
	{ format: "EAN_8", writes: "EAN8", name: "EAN-8", is2D: false },
	{ format: "UPC_A", writes: "UPCA", name: "UPC-A", is2D: false },
	{ format: "UPC_E", writes: "UPCE", name: "UPC-E", is2D: false },
	{ format: "CODE_128", writes: "Code128", name: "Code 128", is2D: false },
	{ format: "CODE_39", writes: "Code39", name: "Code 39", is2D: false },
	{ format: "CODE_93", writes: "Code93", name: "Code 93", is2D: false },
	{ format: "ITF", writes: "ITF", name: "ITF (Interleaved 2 of 5)", is2D: false },
	{ format: "CODABAR", writes: "Codabar", name: "Codabar", is2D: false },
	{ format: "DATA_MATRIX", writes: "DataMatrix", name: "Data Matrix", is2D: true },
	{ format: "PDF_417", writes: "PDF417", name: "PDF417", is2D: true },
	{ format: "AZTEC", writes: "Aztec", name: "Aztec", is2D: true },
];

export const QUIET_BARS = 10;    // modules of white each side of a 1D code
const QUIET_BARS_Y = 2;
const QUIET_2D = 2;

export interface BarcodeOptions
{
	format: string;
	barHeight: number;    // a 1D code's bars, percent of its width (5-300)
	rowHeight: number;    // a PDF417 row, modules (1-10)
	square: boolean;    // a Data Matrix square, else the library's smallest
	turned: boolean;
}

export interface BarcodeMade
{
	code: QrCode | null;
	error: string | null;
	note: string | null;    // "check digit 7 added"
}

export function kindOf(format: string): BarcodeKind | undefined
{
	return KINDS.find(kind => kind.format === format);
}

// The kind a reader names ("EAN-13", "ITF"), or undefined (QR, or a kind not made here)
export function fromName(name: string | null | undefined): BarcodeKind | undefined
{
	return name ? KINDS.find(kind => kind.name === name || kind.name.startsWith(name + " ")) : undefined;
}

//==================================================================
//  Making
//==================================================================
export async function makeBarcode(text: string, options: BarcodeOptions): Promise<BarcodeMade>
{
	const kind = kindOf(options.format);
	if (!kind)
		return { code: null, error: "Not a barcode kind: " + options.format, note: null };
	if (text.length === 0)
		return { code: null, error: `Nothing to put in ${article(kind.name)} ${kind.name}`, note: null };
	const checked = check(kind, text);
	if (checked.error)
		return { code: null, error: checked.error, note: null };
	const lib = await load();
	const flags = [...(kind.is2D && !/^[\x00-\x7f]*$/.test(checked.content) ? ["eci=UTF8"] : []),
		...(kind.format === "DATA_MATRIX" && options.square ? ["forceSquare"] : [])].join(",");
	const made = await lib.writeBarcode(checked.content, { format: kind.writes as "QRCode", scale: 1, addQuietZones: false, addHRT: false, options: flags });
	const symbol = made.symbol;
	if (made.error || !symbol?.data || symbol.width === 0)
		return { code: null, error: `Cannot make ${article(kind.name)} ${kind.name}: ${(made.error || "not made").replace(/^Error \d+: /, "").replace(/ \(retval: \d+\)$/, "").replace(/\.$/, "")}`, note: null };
	const dark = (x: number, y: number) => symbol.data[y * symbol.width + x] === 0;
	let rows: boolean[][];
	if (!kind.is2D)
	{
		// one row of bars, as high as the share of its width
		const bar = Array.from({ length: symbol.width }, (_, x) => dark(x, 0));
		const height = Math.max(8, Math.round(symbol.width * clamp(options.barHeight, 5, 300) / 100));
		rows = Array.from({ length: height }, () => [...bar]);
	}
	else
	{
		// zxing-wasm draws each PDF417 row 3 modules high: one in three, then the user's row height
		const step = kind.format === "PDF_417" ? 3 : 1;
		const repeat = kind.format === "PDF_417" ? clamp(options.rowHeight, 1, 10) : 1;
		rows = [];
		for (let r = 0; r < Math.floor(symbol.height / step); r++)
		{
			const row = Array.from({ length: symbol.width }, (_, x) => dark(x, r * step));
			for (let k = 0; k < repeat; k++)
				rows.push([...row]);
		}
	}
	let quietX = kind.is2D ? QUIET_2D : QUIET_BARS, quietY = kind.is2D ? QUIET_2D : QUIET_BARS_Y;
	if (options.turned)
	{
		rows = turn(rows);
		[quietX, quietY] = [quietY, quietX];
	}
	const code: QrCode = {
		modules: rows, level: "-", version: 0, mask: -1, bytes: new TextEncoder().encode(checked.content).length,
		format: kind.format, quietX, quietY, reads: checked.reads,
	};
	return { code, error: null, note: checked.note };
}

// Modules a quarter turn clockwise
export function turn(rows: boolean[][]): boolean[][]
{
	const height = rows.length, width = rows[0]?.length ?? 0;
	return Array.from({ length: width }, (_, x) => Array.from({ length: height }, (_, y) => rows[height - 1 - y][x]));
}

//==================================================================
//  The text each kind takes: what goes in, what a reader gives back, a note, or why not
//==================================================================
interface Checked
{
	content: string;
	reads: string;
	note: string | null;
	error: string | null;
}

const ok = (content: string, reads = content, note: string | null = null): Checked => ({ content, reads, note, error: null });
const wrong = (text: string, error: string): Checked => ({ content: text, reads: text, note: null, error });

export function check(kind: BarcodeKind, text: string): Checked
{
	if (!kind.is2D && /[^\x00-\x7f]/.test(text))
		return wrong(text, `${capital(article(kind.name))} ${kind.name} takes no Thai or other letters past ASCII: choose 2D for them`);
	switch (kind.format)
	{
		case "EAN_13":
			return digits(kind, text, 12);
		case "EAN_8":
			return digits(kind, text, 7);
		case "UPC_A":
			return digits(kind, text, 11);
		case "UPC_E":
		{
			if ((text.length === 7 || text.length === 8) && text[0] !== "0" && text[0] !== "1")
				return wrong(text, "A UPC-E number starts with 0 or 1");
			const checkedDigits = digits(kind, text, 7);
			if (checkedDigits.error)
				return checkedDigits;
			// a UPC-E's check digit is the one of its UPC-A form
			const digit = checkDigit(upcEToA(text.slice(0, 7)));
			if (text.length === 8 && text[7] !== digit)
				return wrong(text, `The check digit should be ${digit}, not ${text[7]}`);
			const whole = text.slice(0, 7) + digit;
			return ok(whole, whole, text.length === 7 ? `check digit ${digit} added` : null);
		}
		case "CODE_39":
		case "CODE_93":
		{
			const bad = badAt(text, "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ-. $/+%");
			return bad < 0 ? ok(text)
				: wrong(text, `${kind.name} takes A-Z, 0-9 and - . space $ / + %, not '${text[bad]}' (Code 128 takes small letters)`);
		}
		case "ITF":
			if (!/^\d*$/.test(text))
				return wrong(text, "ITF takes digits only");
			return text.length % 2 === 0 ? ok(text) : wrong(text, `ITF takes an even count of digits, not ${text.length} (ITF-14: 14)`);
		case "CODABAR":
		{
			const ends = text.length >= 2 && "ABCD".includes(text[0].toUpperCase()) && "ABCD".includes(text[text.length - 1].toUpperCase());
			const inner = ends ? text.slice(1, -1) : text;
			const bad = badAt(inner, "0123456789-$:/.+");
			if (bad >= 0)
				return wrong(text, `Codabar takes 0-9 and - $ : / . +, not '${inner[bad]}' (A-D only at the ends)`);
			// zxing-wasm wants the start and stop letters; the desktop's library adds A at both
			return ok(ends ? text.toUpperCase() : `A${text}A`, inner);
		}
		default:
			return ok(text);
	}
}

// EAN or UPC: the digits without their check digit, or with it checked
function digits(kind: BarcodeKind, text: string, count: number): Checked
{
	const name = `${capital(article(kind.name))} ${kind.name}`;
	if (!/^\d*$/.test(text))
		return wrong(text, `${name} takes digits only`);
	if (text.length !== count && text.length !== count + 1)
		return wrong(text, `${name} takes ${count} digits, or ${count + 1} with the check digit; not ${text.length}`);
	if (kind.format === "UPC_E")
		return ok(text);    // its check digit comes from the UPC-A form
	const digit = checkDigit(text.slice(0, count));
	if (text.length === count + 1 && text[count] !== digit)
		return wrong(text, `The check digit should be ${digit}, not ${text[count]}`);
	const whole = text.slice(0, count) + digit;
	return ok(whole, whole, text.length === count ? `check digit ${digit} added` : null);
}

// The GS1 check digit of digits (EAN, UPC, ITF-14): weights 3 and 1 from the right
export function checkDigit(digitsText: string): string
{
	let sum = 0;
	for (let i = 0; i < digitsText.length; i++)
		sum += Number(digitsText[i]) * ((digitsText.length - i) % 2 === 1 ? 3 : 1);
	return String((10 - sum % 10) % 10);
}

// A UPC-E number (system digit and six) as its UPC-A form, without the check digit
function upcEToA(e: string): string
{
	const d = e.slice(1, 7);
	const body = "012".includes(d[5]) ? d.slice(0, 2) + d[5] + "0000" + d.slice(2, 5)
		: d[5] === "3" ? d.slice(0, 3) + "00000" + d.slice(3, 5)
		: d[5] === "4" ? d.slice(0, 4) + "00000" + d[4]
		: d.slice(0, 5) + "0000" + d[5];
	return e[0] + body;
}

function badAt(text: string, letters: string): number
{
	for (let i = 0; i < text.length; i++)
	{
		if (!letters.includes(text[i]))
			return i;
	}
	return -1;
}

const clamp = (value: number, low: number, high: number) => Math.min(high, Math.max(low, Math.round(value) || low));
const article = (name: string) => "AEIOU".includes(name[0]) ? "an" : "a";
const capital = (word: string) => word[0].toUpperCase() + word.slice(1);
