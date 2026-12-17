// makers.ts - The QR view's forms: Link, Wi-Fi, PromptPay and the kinds under Make (web QR round W2)
//
// Each form is a title, its fields and how their values make the text, as
// the desktop's QrMakeDialog.cs and Wi-Fi dialog; payload.ts writes the
// texts. A form's choice (the SMS and event forms) is kept as picked last
// until the app closes, as the desktop. Place (W2b) has Here, the map sites
// and a short link's Open in its sheet (QrMakeSheet.svelte).
// The forms for other programs (Convert to, History's Copy as and QR code
// as) are the engine's (export_forms.py); FORMS lists them as the desktop.

import { EventForm, FieldError, SmsForm, WifiSecurity, contact, email, event, phone, place, sms, url, wifi } from "./payload";
import * as promptpay from "./promptpay";
import type { QrEdit } from "./fields";

export type FieldKind = "text" | "lines" | "when" | "check" | "choice" | "secret";
export type FieldValue = string | boolean | number;

export interface MakerField
{
	label: string;
	kind?: FieldKind;
	tip?: string;
	choices?: string[];
	keys?: "tel" | "email" | "url" | "decimal";    // the phone keyboard for the field
}

export interface Maker
{
	key: string;
	menu: string;
	title: string;
	fields: MakerField[];
	make: (values: FieldValue[]) => string;
	place?: boolean;    // the Place form: Here, Map, a short link's Open (W2b)
}

// A browser cannot follow a short link to the place (owner 2026-12-17: open it in a new tab)
export const SHORT_LINK = "A short link holds no place: open it, then copy the full link from the address bar";

const SCANNERS = "Scanners differ: try each with your phones";

export const LINK: Maker =
{
	key: "link", menu: "Link", title: "Link QR code",
	fields: [{ label: "Link", tip: "A web address; https:// is put before one without it", keys: "url" }],
	make: v => url(v[0] as string),
};

export const WIFI: Maker =
{
	key: "wifi", menu: "Wi-Fi", title: "Wi-Fi QR code",
	fields:
	[
		{ label: "Network name" },
		{ label: "Password", kind: "secret", tip: "Not kept: not in History" },
		{ label: "Security", kind: "choice", choices: ["WPA / WPA2 / WPA3", "WEP", "None (open)"] },
		{ label: "Hidden network", kind: "check" },
	],
	make: v =>
	{
		const name = v[0] as string;
		if (name.length === 0)
			throw new FieldError(0, "Type the network's name");
		const security = v[2] as WifiSecurity;
		if (security !== WifiSecurity.None && (v[1] as string).length === 0)
			throw new FieldError(1, "Type the password, or pick None for an open network");
		return wifi(name, v[1] as string, security, v[3] as boolean);
	},
};

export const PROMPTPAY: Maker =
{
	key: "promptpay", menu: "PromptPay", title: "PromptPay QR code",
	fields:
	[
		{ label: "PromptPay ID", tip: "Phone number (10 digits), national or tax ID (13) or e-wallet ID (15)", keys: "tel" },
		{ label: "Amount (baht)", tip: "Empty: the payer types the amount", keys: "decimal" },
	],
	make: v =>
	{
		const amount = (v[1] as string).trim();
		const made = promptpay.make(v[0] as string, amount.length > 0 ? amount : null);
		if (made.text === null)
			throw new FieldError(made.error?.startsWith("A PromptPay ID") ? 0 : 1, made.error ?? "Cannot make it");
		return made.text;
	},
};

// The kinds under Make, in its menu's order
export const MAKERS: Maker[] =
[
	{
		key: "phone", menu: "Phone number", title: "Phone number QR code",
		fields: [{ label: "Number", tip: "The phone calls it; + and the country code to call from abroad", keys: "tel" }],
		make: v => phone(v[0] as string),
	},
	{
		key: "sms", menu: "Text message (SMS)", title: "Text message QR code",
		fields:
		[
			{ label: "Number", keys: "tel" },
			{ label: "Message", kind: "lines" },
			{ label: "Form", kind: "choice", tip: SCANNERS,
				choices: ["sms:number?body= (Android)", "sms:number&body= (iPhone)", "SMSTO:number:message (older scanners)"] },
		],
		make: v => sms(v[0] as string, v[1] as string, v[2] as SmsForm),
	},
	{
		key: "email", menu: "E-mail", title: "E-mail QR code",
		fields: [{ label: "To", keys: "email" }, { label: "Subject" }, { label: "Body", kind: "lines" }],
		make: v => email(v[0] as string, v[1] as string, v[2] as string),
	},
	{
		key: "contact", menu: "Contact (vCard)", title: "Contact QR code",
		fields:
		[
			{ label: "Given name" }, { label: "Family name" }, { label: "Phone", keys: "tel" }, { label: "E-mail", keys: "email" },
			{ label: "Organisation" }, { label: "Address", kind: "lines" }, { label: "Website", keys: "url" },
			{ label: "Note", kind: "lines" },
		],
		make: v => contact(...(v as string[]).slice(0, 8) as [string, string, string, string, string, string, string, string]),
	},
	{
		key: "event", menu: "Event", title: "Event QR code",
		fields:
		[
			{ label: "Title" }, { label: "Starts", kind: "when" }, { label: "Ends", kind: "when" },
			{ label: "All day", kind: "check", tip: "Whole days: the times are left out" }, { label: "Place" },
			{ label: "Notes", kind: "lines" },
			{ label: "Form", kind: "choice", tip: SCANNERS,
				choices: ["Google Calendar link", "VEVENT (as ZXing writes it)", "iCalendar, whole (RFC 5545)", "Outlook.com link"] },
		],
		make: v =>
		{
			const start = whenOf(v[1] as string, 1);
			const end = whenOf(v[2] as string, 2);
			return event(v[0] as string, start, end, v[3] as boolean, v[4] as string, v[5] as string, v[6] as EventForm);
		},
	},
	{
		key: "place", menu: "Place (map)", title: "Place QR code", place: true,
		fields: [{ label: "Place", tip: "Latitude and longitude as a map copies them (13.7563, 100.5018), geo:, or a link"
			+ " from Google Maps, OpenStreetMap, Bing, Apple or Longdo" }],
		make: v => place(v[0] as string, SHORT_LINK),
	},
];

// A datetime-local value ("2026-12-20T09:00") as local time
function whenOf(value: string, field: number): Date
{
	const m = /^(\d{4})-(\d{2})-(\d{2})T(\d{2}):(\d{2})/.exec(value);
	if (!m)
		throw new FieldError(field, "Pick the date and time");
	return new Date(+m[1], +m[2] - 1, +m[3], +m[4], +m[5]);
}

// A datetime-local value for a date
export function whenText(time: Date): string
{
	const two = (n: number) => String(n).padStart(2, "0");
	return `${time.getFullYear()}-${two(time.getMonth() + 1)}-${two(time.getDate())}T${two(time.getHours())}:${two(time.getMinutes())}`;
}

// The fields' first values: empty, unticked, the choice picked last; the start the next whole hour, the end an hour on
const picked = new Map<string, number>();
export function firstValues(maker: Maker): FieldValue[]
{
	const hour = new Date();
	hour.setMinutes(0, 0, 0);
	hour.setHours(hour.getHours() + 1);
	let whens = 0;
	return maker.fields.map((field, i) =>
	{
		if (field.kind === "check")
			return false;
		if (field.kind === "choice")
			return picked.get(maker.key + i) ?? 0;
		if (field.kind === "when")
			return whenText(new Date(hour.getTime() + 3_600_000 * whens++));
		return "";
	});
}

// The form for an Edit (fields.ts), with the text's values as the form takes them; null for a kind with no form here
export function makerFor(found: QrEdit): { maker: Maker; values: FieldValue[] } | null
{
	const maker = [LINK, WIFI, PROMPTPAY, ...MAKERS].find(item => item.key === found.form);
	if (!maker)
		return null;
	return { maker, values: found.values.map(value => value instanceof Date ? whenText(value) : value) };
}

export function keepPicked(maker: Maker, values: FieldValue[])
{
	maker.fields.forEach((field, i) =>
	{
		if (field.kind === "choice")
			picked.set(maker.key + i, values[i] as number);
	});
}

// Other programs' forms (the engine's export_forms.py): its key and the menu text, as the desktop
export const FORMS: [string, string][] =
[
	["wolfram", "Wolfram Language"], ["wa", "Wolfram|Alpha link"], ["matlab", "MATLAB / Octave"],
	["python", "Python (NumPy)"], ["latex", "LaTeX"],
	["excel", "Excel / Sheets (cells A1, B1...)"], ["lambda", "Excel / Sheets (LAMBDA)"],
	["geogebra", "GeoGebra"], ["desmos", "Desmos"], ["google", "Google link (a graph)"],
	["unicode", "Unicode text (x² + sin(x))"], ["word", "Word equation (UnicodeMath)"],
	["js", "JavaScript"],
];
