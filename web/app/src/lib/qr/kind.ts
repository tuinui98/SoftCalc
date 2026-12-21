// kind.ts - What a QR code's or barcode's text holds (a port of the desktop's QrReader.Kind and Brief)
//
// The desktop asks ZXing.Net's result parsers; this follows the same rules
// for the kinds SoftCalc names: a link (http or https, or a bare web
// address), a Wi-Fi network, an e-mail, a phone number, a text message, a
// contact, an event, a place and a payment code (EMVCo, such as PromptPay);
// anything else is text. A product number (EAN, UPC) says the GS1 office
// that gave it out. Nothing is opened or joined by reading. Checked against
// data/qr-cases.json (the desktop's answers).

import * as gs1 from "./gs1";
import * as promptpay from "./promptpay";

export type QrKind = "Text" | "Link" | "Wifi" | "Email" | "Phone" | "Sms" | "Contact" | "Event" | "Place" | "Payment";

// A code's text and what it holds; network and password when it is a Wi-Fi network; formatName the
// barcode's kind ("EAN-13") or null for a QR code
export interface QrFound
{
	text: string;
	kind: QrKind;
	label: string;
	network: string | null;
	password: string | null;
	formatName: string | null;
	asRead?: AsRead;    // read from a picture: the code's own modules and settings (code.ts)
	version?: string;    // the version the APK's reader gave (the timing log)
}

// A code as read (owner 2026-12-20): its modules (rows of dark, no quiet zone) and, for QR, the
// version, level and mask it was made with; a reader gives no modules for PDF417 or a 1D barcode
export interface AsRead
{
	modules: boolean[][];
	version: number | null;
	level: string | null;
	mask: number | null;
}

// zxing-wasm's format names and the desktop's (ZXing.Net's) to the names people write
const NAMES: Record<string, string> = {
	QRCode: "QR", QR_CODE: "QR", MicroQRCode: "Micro QR", RMQRCode: "rMQR",
	EAN13: "EAN-13", EAN_13: "EAN-13", EAN8: "EAN-8", EAN_8: "EAN-8",
	UPCA: "UPC-A", UPC_A: "UPC-A", UPCE: "UPC-E", UPC_E: "UPC-E",
	Code128: "Code 128", CODE_128: "Code 128", Code39: "Code 39", CODE_39: "Code 39",
	Code93: "Code 93", CODE_93: "Code 93", ITF: "ITF", Codabar: "Codabar", CODABAR: "Codabar",
	DataBar: "GS1 DataBar", RSS_14: "GS1 DataBar", DataBarExpanded: "GS1 DataBar Expanded",
	RSS_EXPANDED: "GS1 DataBar Expanded", DataMatrix: "Data Matrix", DATA_MATRIX: "Data Matrix",
	PDF417: "PDF417", PDF_417: "PDF417", Aztec: "Aztec", AZTEC: "Aztec", MaxiCode: "MaxiCode", MAXICODE: "MaxiCode",
	// zxing-cpp's own (the APK's camera, scanner.ts)
	QR_CODE_MODEL_1: "QR", QR_CODE_MODEL_2: "QR", MICRO_QR_CODE: "Micro QR", RMQR_CODE: "rMQR",
	CODE_39_STD: "Code 39", CODE_39_EXT: "Code 39", ITF_14: "ITF", DATA_BAR: "GS1 DataBar", DATA_BAR_OMNI: "GS1 DataBar",
	DATA_BAR_EXP: "GS1 DataBar Expanded", AZTEC_CODE: "Aztec", MAXI_CODE: "MaxiCode", DX_FILM_EDGE: "DXFilmEdge",
};

// A barcode kind's name as people write it: "EAN-13", "Data Matrix"
export function formatName(format: string): string
{
	return NAMES[format] ?? format;
}

function found(text: string, kind: QrKind, label: string, network: string | null = null, password: string | null = null): QrFound
{
	return { text, kind, label, network, password, formatName: null };
}

// What a code of a kind holds: a QR code as kind(text); a product number with its GS1 office; other
// barcodes their kind and what their text holds
export function kindOf(text: string, format: string = "QRCode"): QrFound
{
	const name = formatName(format);
	if (name === "QR" || name === "Micro QR" || name === "rMQR")
		return kind(text);
	if (name === "EAN-13" || name === "EAN-8" || name === "UPC-A" || name === "UPC-E")
		return { ...found(text, "Text", gs1.product(text, name)), formatName: name };
	const inner = kind(text);
	const article = "AEI".includes(name[0]) ? "an" : "a";    // an Aztec, an ITF; a Code 128
	return { ...inner, label: `${article} ${name} code, ${inner.label}`, formatName: name };
}

// What a code's text holds
export function kind(text: string): QrFound
{
	// EMVCo payment codes (PromptPay and others) start with the format version 01
	if (text.startsWith("000201"))
	{
		const pay = promptpay.read(text);
		if (pay === null)
			return found(text, "Payment", "a payment code (EMVCo)");
		const amount = pay.amount !== null ? `, ${baht(pay.amount)} baht` : ", any amount";
		const check = pay.checksumGood ? "" : " (its checksum is wrong: do not pay with it)";
		return found(text, "Payment", `a PromptPay code to ${promptpay.shown(pay)} (${pay.idKind})${amount}${check}`);
	}
	if (smsUri(text) !== null)
		return found(text, "Sms", "a text message");
	const parsed = parse(text);
	switch (parsed?.type)
	{
		case "uri": return /^http/i.test(parsed.uri) ? found(text, "Link", "a link") : found(text, "Text", "text");
		case "wifi": return found(text, "Wifi", `a Wi-Fi network, ${parsed.ssid}`, parsed.ssid, parsed.password || null);
		case "email": return found(text, "Email", "an e-mail");
		case "tel": return found(text, "Phone", "a phone number");
		case "sms": return found(text, "Sms", "a text message");
		case "contact": return found(text, "Contact", "a contact");
		case "event": return found(text, "Event", "an event");
		case "geo": return found(text, "Place", "a place");
		default: return found(text, "Text", "text");
	}
}

// A short line for a phone, text message, e-mail, contact, event or place code: whom or where; null for
// other texts
export function brief(text: string): string | null
{
	const number = smsUri(text);
	if (number !== null)
		return "SMS " + number;
	const parsed = parse(text);
	let line: string | null = null;
	switch (parsed?.type)
	{
		case "tel": line = parsed.number; break;
		case "sms": line = parsed.number ? "SMS " + parsed.number : null; break;
		case "email": line = parsed.to; break;
		case "contact": line = parsed.name; break;
		case "event": line = parsed.summary; break;
		case "geo": line = `${parsed.latitude}, ${parsed.longitude}`; break;
	}
	return line === null || line.trim() === "" ? null : line;
}

function baht(amount: number): string
{
	return amount.toLocaleString("en-US", { minimumFractionDigits: 2, maximumFractionDigits: 2 });
}

// sms:n?body= (and &body=, as an iPhone writes it) read here, as the desktop does
function smsUri(text: string): string | null
{
	const match = /^sms:([+0-9*#]+)(?:[?&][\s\S]*)?$/i.exec(text);
	return match ? match[1] : null;
}

//==================================================================
//  The parsers : ZXing's result parsers, in its order, for these kinds
//==================================================================
type Parsed =
	| { type: "uri"; uri: string }
	| { type: "wifi"; ssid: string; password: string | null }
	| { type: "email"; to: string | null }
	| { type: "tel"; number: string }
	| { type: "sms"; number: string | null }
	| { type: "contact"; name: string | null }
	| { type: "event"; summary: string | null }
	| { type: "geo"; latitude: number; longitude: number };

function parse(raw: string): Parsed | null
{
	return bookmark(raw) ?? mecard(raw) ?? matmsg(raw) ?? memory(raw) ?? vcard(raw) ?? bizcard(raw)
		?? vevent(raw) ?? email(raw) ?? smtp(raw) ?? tel(raw) ?? sms(raw) ?? smsto(raw) ?? geo(raw) ?? wifi(raw)
		?? urlto(raw) ?? uri(raw);
}

// The values of a DoCoMo-style field (PREFIX:value;) in a text, backslash escapes undone
function fields(prefix: string, raw: string, end: string, trim: boolean): string[]
{
	const values: string[] = [];
	let at = 0;
	while (true)
	{
		const start = raw.indexOf(prefix, at);
		if (start < 0)
			break;
		let i = start + prefix.length;
		let value = "";
		while (i < raw.length && raw[i] !== end)
		{
			if (raw[i] === "\\" && i + 1 < raw.length)
				i++;
			value += raw[i];
			i++;
		}
		if (i >= raw.length)
			break;    // no end: not a field
		values.push(trim ? value.trim() : value);
		at = i + 1;
	}
	return values;
}

function first(prefix: string, raw: string, end = ";", trim = true): string | null
{
	const values = fields(prefix, raw, end, trim);
	return values.length > 0 ? values[0] : null;
}

function bookmark(raw: string): Parsed | null
{
	if (!raw.startsWith("MEBKM:"))
		return null;
	const url = first("URL:", raw.slice(6));
	return url !== null && isUri(url) ? { type: "uri", uri: withScheme(url) } : null;
}

function mecard(raw: string): Parsed | null
{
	if (!raw.startsWith("MECARD:"))
		return null;
	const names = fields("N:", raw, ";", true);
	if (names.length === 0)
		return null;
	const name = names[0];
	const comma = name.indexOf(",");
	return { type: "contact", name: comma >= 0 ? name.slice(comma + 1) + " " + name.slice(0, comma) : name };
}

function matmsg(raw: string): Parsed | null
{
	if (!raw.startsWith("MATMSG:"))
		return null;
	const to = fields("TO:", raw, ";", true);
	return to.length === 0 ? null : { type: "email", to: to[0] };
}

function memory(raw: string): Parsed | null
{
	if (!raw.includes("MEMORY") || !raw.includes("\r\n"))
		return null;
	const name = /NAME1:([^\r\n]*)/.exec(raw);
	return { type: "contact", name: name ? name[1].trim() : null };
}

// A vCard or vCalendar property's value: NAME;params:value on a line (folded lines joined)
function property(name: string, raw: string): string | null
{
	const unfolded = raw.replace(/\r?\n[ \t]/g, "");
	const match = new RegExp(`(?:^|\\n)${name}(?:;[^:\\n]*)?:([^\\r\\n]*)`, "i").exec(unfolded);
	return match ? match[1].replace(/\\([,;\\])/g, "$1").replace(/\\n/gi, "\n").trim() : null;
}

function vcard(raw: string): Parsed | null
{
	if (!/^BEGIN:VCARD/i.test(raw))
		return null;
	let name = property("FN", raw);
	if (!name)
	{
		const n = property("N", raw);
		if (n)
		{
			const parts = n.split(";");    // family; given; additional; prefix; suffix
			name = [parts[3], parts[1], parts[2], parts[0], parts[4]].filter(p => p && p.trim() !== "").join(" ");
		}
	}
	return { type: "contact", name: name || property("ORG", raw) };
}

function bizcard(raw: string): Parsed | null
{
	if (!raw.startsWith("BIZCARD:"))
		return null;
	const given = first("N:", raw), family = first("X:", raw);
	const name = [given, family].filter(p => p).join(" ");
	return { type: "contact", name: name || first("C:", raw) };
}

function vevent(raw: string): Parsed | null
{
	if (raw.indexOf("BEGIN:VEVENT") < 0 || property("DTSTART", raw) === null)
		return null;
	return { type: "event", summary: property("SUMMARY", raw) };
}

const EMAIL = /^[a-zA-Z0-9@.!#$%&'*+\-/=?^_`{|}~]+@[a-zA-Z0-9.-]+$/;

function email(raw: string): Parsed | null
{
	if (/^mailto:/i.test(raw))
	{
		const rest = raw.slice(7);
		const query = rest.indexOf("?");
		let to = decodeURIComponentSafe(query >= 0 ? rest.slice(0, query) : rest);
		if (to === "" && query >= 0)
			to = new URLSearchParams(rest.slice(query + 1)).get("to") ?? "";
		return { type: "email", to: to.split(",")[0] || null };
	}
	const list = raw.split(",");
	if (list.every(address => EMAIL.test(address)))
		return { type: "email", to: list[0] };
	return null;
}

function smtp(raw: string): Parsed | null
{
	if (!/^smtp:/i.test(raw))
		return null;
	const rest = raw.slice(5);
	const colon = rest.indexOf(":");
	return { type: "email", to: colon >= 0 ? rest.slice(0, colon) : rest };
}

function tel(raw: string): Parsed | null
{
	if (!/^tel:/i.test(raw))
		return null;
	const query = raw.indexOf("?", 4);
	return { type: "tel", number: query < 0 ? raw.slice(4) : raw.slice(4, query) };
}

function sms(raw: string): Parsed | null
{
	if (!/^(sms|mms):/i.test(raw))
		return null;
	let rest = raw.slice(4);
	const query = rest.indexOf("?");
	if (query >= 0)
		rest = rest.slice(0, query);
	const number = rest.split(",")[0].split(";")[0];
	return { type: "sms", number: number || null };
}

function smsto(raw: string): Parsed | null
{
	if (!/^(smsto|mmsto):/i.test(raw))
		return null;
	const rest = raw.slice(6);
	const colon = rest.indexOf(":");
	return { type: "sms", number: (colon >= 0 ? rest.slice(0, colon) : rest) || null };
}

function geo(raw: string): Parsed | null
{
	const match = /^geo:([\-0-9.]+),([\-0-9.]+)(?:,[\-0-9.]+)?(?:\?[\s\S]*)?$/i.exec(raw);
	if (!match)
		return null;
	const latitude = Number(match[1]), longitude = Number(match[2]);
	if (!Number.isFinite(latitude) || !Number.isFinite(longitude) || Math.abs(latitude) > 90 || Math.abs(longitude) > 180)
		return null;
	return { type: "geo", latitude, longitude };
}

function wifi(raw: string): Parsed | null
{
	if (!raw.startsWith("WIFI:"))
		return null;
	const body = raw.slice(5);
	const ssid = first("S:", body, ";", false);
	if (!ssid)
		return null;
	return { type: "wifi", ssid, password: first("P:", body, ";", false) };
}

function urlto(raw: string): Parsed | null
{
	if (!/^urlto:/i.test(raw))
		return null;
	const colon = raw.indexOf(":", 6);
	const url = colon >= 0 ? raw.slice(colon + 1) : "";
	return isUri(url) ? { type: "uri", uri: withScheme(url) } : null;
}

function uri(raw: string): Parsed | null
{
	let text = raw.trim();
	if (text.startsWith("URL:") || text.startsWith("URI:"))
		text = text.slice(4).trim();
	return isUri(text) && !malicious(text) ? { type: "uri", uri: withScheme(text) } : null;
}

const WITH_SCHEME = /^[a-zA-Z][a-zA-Z0-9+\-.]+:/;
const WITHOUT_SCHEME = /^([a-zA-Z0-9\-]+\.){1,6}[a-zA-Z]{2,}(:\d{1,5})?(\/|\?|$)/;

function isUri(text: string): boolean
{
	if (text.includes(" "))
		return false;
	const scheme = WITH_SCHEME.exec(text);
	if (scheme)
		return !/^[0-9]+$/.test(text.slice(scheme[0].length).split(/[/?#]/)[0]);    // not a time like 10:30
	return WITHOUT_SCHEME.test(text);
}

function withScheme(text: string): string
{
	return WITH_SCHEME.test(text) ? text : "http://" + text;
}

function malicious(text: string): boolean
{
	return !/^[-._~:/?#\[\]@!$&'()*+,;=%A-Za-z0-9]+$/.test(text) || /:\/*([^/@]+)@[^/]+/.test(text);
}

function decodeURIComponentSafe(text: string): string
{
	try
	{
		return decodeURIComponent(text);
	}
	catch
	{
		return text;
	}
}
