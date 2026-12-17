// fields.ts - A code's text back in its form's fields, for Edit, as the desktop's QrFields.cs (owner 2026-12-17)
//
// Edit opens the form a text came from, filled in: a link, Wi-Fi,
// PromptPay, a phone number, a text message, an e-mail, a contact (vCard
// or MECARD) or an event (a Google or Outlook.com link, a VEVENT or a whole
// VCALENDAR), made here, read from a code or typed. Values are in the
// form's order (makers.ts); times are Dates (UTC ones in local time). What
// the form has no field for is named in keptOut; for a contact or an event
// it can go at the end of the note (extra). data/qr-cases.json holds the
// desktop's answers. A place (geo:) has no form on the web yet (round W2b).

import * as promptpay from "./promptpay";

export type EditValue = string | boolean | number | Date;

export interface QrEdit
{
	form: string;
	values: EditValue[];
	keptOut: string[];
	noteField: number;    // -1: no note
	extra: string;
}

const edit = (form: string, values: EditValue[], keptOut: string[] = [], noteField = -1, extra = ""): QrEdit =>
	({ form, values, keptOut, noteField, extra });

// The form and fields for a text, or null when it is none of the kinds
export function readFields(text: string): QrEdit | null
{
	const t = text.trim();
	if (t.length === 0)
		return null;
	if (/^WIFI:/i.test(t))
		return wifi(t);
	const pay = promptpay.read(t);
	if (pay)
		return payment(t, pay);
	if (/^geo:/i.test(t))
		return edit("place", [t]);
	if (/^tel:/i.test(t))
		return edit("phone", [unescapeData(t.slice(4))]);
	if (/^(sms|smsto):/i.test(t))
		return sms(t);
	if (/^mailto:/i.test(t))
		return mail(t);
	if (/^MATMSG:/i.test(t))
	{
		const parts = semicolons(t.slice(7));
		return edit("email", [parts.get("TO") ?? "", parts.get("SUB") ?? "", parts.get("BODY") ?? ""]);
	}
	if (/^BEGIN:VCARD/i.test(t))
		return card(t);
	if (/^MECARD:/i.test(t))
		return meCard(t);
	if (/^BEGIN:(VEVENT|VCALENDAR)/i.test(t))
		return calendar(t);
	if (/^https?:\/\/\S+$/i.test(t))
	{
		let uri: URL | null = null;
		try
		{
			uri = new URL(t);
		}
		catch
		{
			uri = null;
		}
		if (uri)
			return eventLink(uri) ?? edit("link", [t]);
	}
	return null;
}

//==================================================================
//  Wi-Fi and PromptPay
//==================================================================
function wifi(text: string): QrEdit
{
	const fields = new Map<string, string>();
	const kept: string[] = [];
	for (const part of splitEscaped(text.slice(5), ";"))
	{
		const colon = indexUnescaped(part, ":");
		if (colon <= 0)
			continue;
		const key = part.slice(0, colon);
		const value = unescape(part.slice(colon + 1));
		if (["T", "S", "P", "H"].includes(key.toUpperCase()))
			fields.set(key.toUpperCase(), value);
		else
			kept.push(`${key}: ${value}`);
	}
	const type = (fields.get("T") ?? "").toUpperCase();
	const security = type === "WEP" ? 1 : type === "NOPASS" || (type === "" && !fields.has("P")) ? 2 : 0;
	if (!["WPA", "WEP", "NOPASS", ""].includes(type))
		kept.push("security " + fields.get("T"));
	const hidden = (fields.get("H") ?? "").toLowerCase() === "true";
	return edit("wifi", [fields.get("S") ?? "", fields.get("P") ?? "", security, hidden], kept);
}

function payment(text: string, pay: promptpay.PromptPayCode): QrEdit
{
	const amount = pay.amount === null ? "" : String(Number(pay.amount.toFixed(2)));
	// a bill reference, a shop's name and the like: what the form would not write again
	const again = promptpay.make(pay.id, pay.amount === null ? null : String(pay.amount)).text;
	const kept = again !== null && again.slice(0, -4) === text.slice(0, -4) ? [] : ["other payment details (a bill reference, a shop's name)"];
	return edit("promptpay", [pay.id, amount], kept);
}

//==================================================================
//  Text message and e-mail
//==================================================================
function sms(text: string): QrEdit
{
	if (/^smsto:/i.test(text))
	{
		const rest = text.slice(6);
		const colon = rest.indexOf(":");
		return edit("sms", [colon < 0 ? rest : rest.slice(0, colon), colon < 0 ? "" : rest.slice(colon + 1), 2]);
	}
	const body = text.slice(4);
	const question = body.indexOf("?");
	const amp = body.indexOf("&");
	let form = 0;
	let number = body;
	let query = "";
	if (question >= 0 && (amp < 0 || question < amp))
	{
		number = body.slice(0, question);
		query = body.slice(question + 1);
	}
	else if (amp >= 0)
	{
		number = body.slice(0, amp);
		query = body.slice(amp + 1);
		form = 1;
	}
	const fields = queryOf(query);
	return edit("sms", [unescapeData(number), fields.get("body") ?? "", form],
		[...fields.keys()].filter(key => key !== "body").map(key => `${key}: ${fields.get(key)}`));
}

function mail(text: string): QrEdit
{
	const rest = text.slice(7);
	const question = rest.indexOf("?");
	const to = unescapeData(question < 0 ? rest : rest.slice(0, question));
	const fields = queryOf(question < 0 ? "" : rest.slice(question + 1));
	const body = lines(fields.get("body") ?? "");
	const kept = [...fields.keys()].filter(key => key !== "subject" && key !== "body").map(key => `${key}: ${fields.get(key)}`);
	return edit("email", [to, fields.get("subject") ?? "", body], kept);
}

//==================================================================
//  Contact
//==================================================================
function card(text: string): QrEdit
{
	let given = "", family = "", full = "", phone = "", email = "", org = "", address = "", site = "", note = "";
	const kept: string[] = [];
	for (const { name, value } of linesOf(text))
	{
		if (name === "BEGIN" || name === "END" || name === "VERSION")
			continue;
		if (name === "N")
		{
			const parts = splitEscaped(value, ";").map(unescape);
			family = parts[0] ?? "";
			given = parts[1] ?? "";
			const more = parts.slice(2).filter(part => part.length > 0).join(" ");
			if (more.length > 0)
				kept.push("name parts: " + more);
		}
		else if (name === "FN")
			full = unescape(value);
		else if (name === "TEL" && phone.length === 0)
			phone = unescape(value);
		else if (name === "EMAIL" && email.length === 0)
			email = unescape(value);
		else if (name === "ORG" && org.length === 0)
			org = splitEscaped(value, ";").map(unescape).filter(part => part.length > 0).join(", ");
		else if (name === "ADR" && address.length === 0)
		{
			const parts = splitEscaped(value, ";").map(unescape);
			address = parts.length > 2 && parts.every((part, i) => i === 2 || part.length === 0)
				? parts[2] : parts.filter(part => part.length > 0).join(", ");
		}
		else if (name === "URL" && site.length === 0)
			site = unescape(value);
		else if (name === "NOTE" && note.length === 0)
			note = unescape(value);
		else
			kept.push(named(name) + ": " + unescape(value));
	}
	if (given.length === 0 && family.length === 0 && full.length > 0 && full !== org)
		given = full;
	return contact([given, family, phone, email, org, address, site, note], kept);
}

function meCard(text: string): QrEdit
{
	let given = "", family = "", phone = "", email = "", org = "", address = "", site = "", note = "";
	const kept: string[] = [];
	for (const part of splitEscaped(text.slice(7), ";"))
	{
		const colon = part.indexOf(":");
		if (colon <= 0)
			continue;
		const key = part.slice(0, colon).toUpperCase();
		const value = unescape(part.slice(colon + 1));
		if (key === "N")
		{
			const comma = value.indexOf(",");
			family = comma < 0 ? value : value.slice(0, comma);
			given = comma < 0 ? "" : value.slice(comma + 1);
		}
		else if (key === "TEL" && phone.length === 0)
			phone = value;
		else if (key === "EMAIL" && email.length === 0)
			email = value;
		else if (key === "ORG" && org.length === 0)
			org = value;
		else if (key === "ADR" && address.length === 0)
			address = value;
		else if (key === "URL" && site.length === 0)
			site = value;
		else if (key === "NOTE" && note.length === 0)
			note = value;
		else
			kept.push(named(key) + ": " + value);
	}
	return contact([given, family, phone, email, org, address, site, note], kept);
}

const contact = (values: string[], kept: string[]) => edit("contact", values, kept, 7, kept.join("\n"));

// A property's name as people read it
function named(name: string): string
{
	const names: Record<string, string> =
	{
		TEL: "another phone", EMAIL: "another e-mail", ORG: "another organisation", ADR: "another address",
		URL: "another website", NOTE: "another note", TITLE: "title", BDAY: "birthday", PHOTO: "photo",
		NICKNAME: "nickname", ROLE: "role",
	};
	return names[name] ?? name.toLowerCase();
}

//==================================================================
//  Event
//==================================================================
function calendar(text: string): QrEdit
{
	const whole = /^BEGIN:VCALENDAR/i.test(text);
	let title = "", place = "", notes = "";
	let start: Date | null = null, end: Date | null = null;
	let allDay = false;
	const kept: string[] = [];
	let depth = 0;
	for (const { name, value, parameters } of linesOf(text))
	{
		if (name === "BEGIN")
		{
			const what = value.toUpperCase();
			depth += what === "VEVENT" ? 1 : 0;
			if (what !== "VEVENT" && what !== "VCALENDAR")
				kept.push(value.toLowerCase());
			continue;
		}
		if (["END", "VERSION", "PRODID", "UID", "DTSTAMP", "CALSCALE", "METHOD"].includes(name))
			continue;
		if (name === "SUMMARY")
			title = unescape(value);
		else if (name === "DTSTART")
		{
			const found = when(value, parameters);
			start = found.time;
			allDay = found.date;
		}
		else if (name === "DTEND")
			end = when(value, parameters).time;
		else if (name === "LOCATION")
			place = unescape(value);
		else if (name === "DESCRIPTION")
			notes = unescape(value);
		else if (depth > 0)
			kept.push(name.toLowerCase() + ": " + unescape(value));
	}
	const from = start ?? today();
	// a whole-day end is the day after the last; no end: an hour on, or the same day
	let to = end ? (allDay ? addDays(end, -1) : end) : (allDay ? from : addHours(from, 1));
	if (allDay && to < from)
		to = from;
	return edit("event", [title, from, to, allDay, place, notes, whole ? 2 : 1], kept, 5, kept.join("\n"));
}

// An iCalendar time: a date (whole day), UTC (Z) in local time, else local time as written
function when(value: string, parameters: Map<string, string> = new Map()): { time: Date | null; date: boolean }
{
	const date = value.length === 8 || (parameters.get("VALUE") ?? "").toUpperCase() === "DATE";
	let m = /^(\d{4})(\d{2})(\d{2})/.exec(value);
	if (date && m)
		return { time: new Date(+m[1], +m[2] - 1, +m[3]), date };
	m = /^(\d{4})(\d{2})(\d{2})T(\d{2})(\d{2})(\d{2})(Z?)$/.exec(value);
	if (!m)
		return { time: null, date };
	const time = m[7] ? new Date(Date.UTC(+m[1], +m[2] - 1, +m[3], +m[4], +m[5], +m[6]))
		: new Date(+m[1], +m[2] - 1, +m[3], +m[4], +m[5], +m[6]);
	return { time, date };
}

// Google Calendar's and Outlook.com's new-event links
function eventLink(uri: URL): QrEdit | null
{
	const fields = queryOf(uri.search.replace(/^\?/, ""));
	const keptFrom = (known: string[]) => [...fields.keys()].filter(key => !known.includes(key)).map(key => `${key}: ${fields.get(key)}`);
	if (uri.hostname.toLowerCase() === "calendar.google.com" && fields.get("action") === "TEMPLATE")
	{
		const dates = (fields.get("dates") ?? "").split("/");
		const allDay = dates.length === 2 && dates[0].length === 8;
		const from = when(dates[0]).time ?? today();
		const to = dates.length > 1 ? when(dates[1]).time : null;
		const end = to ? (allDay ? addDays(to, -1) : to) : (allDay ? from : addHours(from, 1));
		const kept = keptFrom(["action", "text", "dates", "location", "details"]);
		return edit("event", [fields.get("text") ?? "", from, end, allDay, fields.get("location") ?? "", fields.get("details") ?? "", 0],
			kept, 5, kept.join("\n"));
	}
	if (uri.hostname.toLowerCase() === "outlook.live.com" && uri.pathname.includes("/action/compose"))
	{
		const allDay = fields.get("allday") === "true";
		const read = (key: string, fallback: Date): Date =>
		{
			const value = fields.get(key) ?? "";
			const day = /^(\d{4})-(\d{2})-(\d{2})$/.exec(value);
			if (allDay && day)
				return new Date(+day[1], +day[2] - 1, +day[3]);
			// no zone written: UTC, as the desktop reads it
			const time = new Date(/[zZ]|[+-]\d{2}:?\d{2}$/.test(value) || !/T/.test(value) ? value : value + "Z");
			return isNaN(time.getTime()) || value.length === 0 ? fallback : time;
		};
		const from = read("startdt", today());
		let end = read("enddt", allDay ? addDays(from, 1) : addHours(from, 1));
		if (allDay)
			end = addDays(end, -1) < from ? from : addDays(end, -1);
		const kept = keptFrom(["subject", "startdt", "enddt", "allday", "location", "body"]);
		return edit("event", [fields.get("subject") ?? "", from, end, allDay, fields.get("location") ?? "", fields.get("body") ?? "", 3],
			kept, 5, kept.join("\n"));
	}
	return null;
}

//==================================================================
//  Helpers
//==================================================================
const today = () => { const now = new Date(); return new Date(now.getFullYear(), now.getMonth(), now.getDate()); };
const addDays = (d: Date, n: number) => new Date(d.getFullYear(), d.getMonth(), d.getDate() + n, d.getHours(), d.getMinutes(), d.getSeconds());
const addHours = (d: Date, n: number) => new Date(d.getTime() + n * 3_600_000);

// %xx decoded as .NET's Uri.UnescapeDataString: a bad escape is left as it is
function unescapeData(value: string): string
{
	try
	{
		return decodeURIComponent(value);
	}
	catch
	{
		return value.replace(/(%[0-9a-fA-F]{2})+/g, run =>
		{
			try
			{
				return decodeURIComponent(run);
			}
			catch
			{
				return run;
			}
		});
	}
}

// key=value pairs of a query, decoded (+ stays a plus, as the forms write %20); the first of each key
function queryOf(query: string): Map<string, string>
{
	const fields = new Map<string, string>();
	for (const pair of query.split("&").filter(p => p.length > 0))
	{
		const equals = pair.indexOf("=");
		const key = unescapeData(equals < 0 ? pair : pair.slice(0, equals)).toLowerCase();
		if (!fields.has(key))
			fields.set(key, equals < 0 ? "" : unescapeData(pair.slice(equals + 1)));
	}
	return fields;
}

// MATMSG-style KEY:value; parts
function semicolons(text: string): Map<string, string>
{
	const fields = new Map<string, string>();
	for (const part of splitEscaped(text, ";"))
	{
		const colon = part.indexOf(":");
		if (colon > 0 && !fields.has(part.slice(0, colon).toUpperCase()))
			fields.set(part.slice(0, colon).toUpperCase(), unescape(part.slice(colon + 1)));
	}
	return fields;
}

// vCard and iCalendar lines, folded lines joined: name (upper case, item1. dropped), value, parameters
function linesOf(text: string): { name: string; value: string; parameters: Map<string, string> }[]
{
	const unfolded = lines(text).replace(/\n[ \t]/g, "");
	const out: { name: string; value: string; parameters: Map<string, string> }[] = [];
	for (const line of unfolded.split("\n"))
	{
		const colon = line.indexOf(":");
		if (colon <= 0)
			continue;
		const head = line.slice(0, colon).split(";");
		const parameters = new Map<string, string>();
		for (const parameter of head.slice(1))
		{
			const equals = parameter.indexOf("=");
			parameters.set(equals < 0 ? "TYPE" : parameter.slice(0, equals).toUpperCase(), equals < 0 ? parameter : parameter.slice(equals + 1));
		}
		const name = head[0].toUpperCase();
		const dot = name.indexOf(".");
		out.push({ name: dot >= 0 ? name.slice(dot + 1) : name, value: line.slice(colon + 1), parameters });
	}
	return out;
}

// Every line ending as \n (.NET's ReplaceLineEndings)
function lines(value: string): string
{
	return value.replace(/\r\n|\r|\n|\f|\u0085|\u2028|\u2029/g, "\n");
}

// Parts split at a separator that has no \ before it
function splitEscaped(text: string, separator: string): string[]
{
	const parts: string[] = [];
	let part = "";
	for (let i = 0; i < text.length; i++)
	{
		if (text[i] === "\\" && i + 1 < text.length)
		{
			part += text[i] + text[i + 1];
			i++;
		}
		else if (text[i] === separator)
		{
			parts.push(part);
			part = "";
		}
		else
			part += text[i];
	}
	if (part.length > 0)
		parts.push(part);
	return parts;
}

function indexUnescaped(text: string, wanted: string): number
{
	for (let i = 0; i < text.length; i++)
	{
		if (text[i] === "\\")
			i++;
		else if (text[i] === wanted)
			return i;
	}
	return -1;
}

// \n as a new line, \x as x
function unescape(value: string): string
{
	let text = "";
	for (let i = 0; i < value.length; i++)
	{
		if (value[i] === "\\" && i + 1 < value.length)
		{
			i++;
			text += value[i] === "n" || value[i] === "N" ? "\n" : value[i];
		}
		else
			text += value[i];
	}
	return text;
}
