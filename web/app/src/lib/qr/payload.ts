// payload.ts - The texts the Link, Wi-Fi and Make forms write, as the desktop's QrPayload.cs (web QR round W2)
//
// Wi-Fi: WIFI:T:..;S:..;P:..;H:true;; with \ before \ ; , : " in a value.
// A link gets https:// when it has no scheme; tel:, sms: (Android, iPhone)
// or SMSTO:, mailto: with subject and body, a vCard 3.0 contact, and an
// event as a Google Calendar or Outlook.com link, a VEVENT (local time) or
// a whole VCALENDAR. Each gives the text, or throws FieldError naming the
// field that is wrong. data/qr-cases.json holds the desktop's answers.

import { findPlace, isShortLink } from "./maps";

export enum WifiSecurity { Wpa, Wep, None }
export enum SmsForm { Android, Iphone, Smsto }
export enum EventForm { Google, Vevent, Icalendar, Outlook }

// A field of a form that is wrong: its place in the form and what to say
export class FieldError extends Error
{
	constructor(readonly field: number, message: string)
	{
		super(message);
	}
}

export function wifi(name: string, password: string, security: WifiSecurity, hidden: boolean): string
{
	let text = "WIFI:" + (security === WifiSecurity.Wpa ? "T:WPA;" : security === WifiSecurity.Wep ? "T:WEP;" : "T:nopass;");
	text += "S:" + escape(name) + ";";
	if (security !== WifiSecurity.None)
		text += "P:" + escape(password) + ";";
	if (hidden)
		text += "H:true;";
	return text + ";";
}

// A web link; https:// put before one with no scheme
export function url(link: string): string
{
	link = link.trim();
	if (link.length === 0)
		throw new FieldError(0, "Type the link");
	if (!/^[a-zA-Z][a-zA-Z0-9+.-]*:/.test(link))
		link = "https://" + link;
	let parsed: URL | null = null;
	try
	{
		parsed = new URL(link);
	}
	catch
	{
		parsed = null;
	}
	if (!parsed || (/^https?:$/.test(parsed.protocol) && !hostOf(link)) || /\s/.test(link))
		throw new FieldError(0, "Not a link");
	return link;
}

// The host written after http(s)://, as .NET's Uri sees it (the URL class fills one in for "http://")
function hostOf(link: string): string
{
	const match = /^[a-zA-Z][a-zA-Z0-9+.-]*:\/\/(?:[^@/?#]*@)?([^:/?#]*)/.exec(link);
	return match ? match[1] : "";
}

// A phone number for tel: and sms:, spaces, dashes, dots and brackets taken out
export function phoneNumber(number: string, field: number): string
{
	const kept = number.trim().replace(/[\s\-.()]/g, "");
	if (!/^\+?[0-9*#]{3,}$/.test(kept))
		throw new FieldError(field, kept.length === 0 ? "Type the phone number" : "Not a phone number: digits, and + at the start");
	return kept;
}

export function phone(number: string): string
{
	return "tel:" + phoneNumber(number, 0);
}

// A text message ready to send, in the form picked
export function sms(number: string, message: string, form: SmsForm = SmsForm.Android): string
{
	const to = phoneNumber(number, 0);
	if (form === SmsForm.Android)
		return `sms:${to}` + (message.length > 0 ? "?body=" + escapeData(message) : "");
	if (form === SmsForm.Iphone)
		return `sms:${to}` + (message.length > 0 ? "&body=" + escapeData(message) : "");
	return `SMSTO:${to}:${message}`;
}

// An e-mail ready to send: mailto: with its subject and body
export function email(to: string, subject: string, body: string): string
{
	to = to.trim();
	if (!/^[^@\s,;?]+@[^@\s,;?]+$/.test(to))
		throw new FieldError(0, to.length === 0 ? "Type the address" : "Not an e-mail address");
	const query: string[] = [];
	if (subject.length > 0)
		query.push("subject=" + escapeData(subject));
	if (body.length > 0)
		query.push("body=" + escapeData(lines(body, "\r\n")));
	return "mailto:" + to + (query.length > 0 ? "?" + query.join("&") : "");
}

// A contact as a vCard 3.0
export function contact(given: string, family: string, phoneText: string, emailText: string, organisation: string,
	address: string, website: string, note: string): string
{
	given = given.trim();
	family = family.trim();
	const org = organisation.trim();
	if (given.length === 0 && family.length === 0 && org.length === 0)
		throw new FieldError(0, "Type a name, or the organisation");
	const full = [given, family].filter(part => part.length > 0).join(" ");
	let text = "BEGIN:VCARD\nVERSION:3.0\n";
	text += "N:" + card(family) + ";" + card(given) + ";;;\n";
	text += "FN:" + card(full.length > 0 ? full : org) + "\n";
	if (org.length > 0)
		text += "ORG:" + card(org) + "\n";
	if (phoneText.trim().length > 0)
		text += "TEL:" + phoneNumber(phoneText, 2) + "\n";
	if (emailText.trim().length > 0)
	{
		if (!/^[^@\s]+@[^@\s]+$/.test(emailText.trim()))
			throw new FieldError(3, "Not an e-mail address");
		text += "EMAIL:" + card(emailText.trim()) + "\n";
	}
	if (address.trim().length > 0)
		text += "ADR:;;" + card(address.trim()) + ";;;;\n";
	if (website.trim().length > 0)
	{
		let link: string;
		try
		{
			link = url(website);
		}
		catch (wrong)
		{
			throw new FieldError(6, (wrong as Error).message);
		}
		text += "URL:" + card(link) + "\n";
	}
	if (note.trim().length > 0)
		text += "NOTE:" + card(note.trim()) + "\n";
	return text + "END:VCARD";
}

// An event: title, start and end in local time (or whole days), place and notes, in the form picked;
// stamp and uid for a VCALENDAR (now and a new one when not given)
export function event(title: string, start: Date, end: Date, allDay: boolean, place: string, notes: string,
	form: EventForm = EventForm.Google, stamp?: Date, uid?: string): string
{
	title = title.trim();
	if (title.length === 0)
		throw new FieldError(0, "Type the event's title");
	if (allDay ? dayOf(end) < dayOf(start) : end.getTime() < start.getTime())
		throw new FieldError(2, "It ends before it starts");
	if (form === EventForm.Google || form === EventForm.Outlook)
		return eventLink(title, start, end, allDay, place.trim(), notes.trim(), form);
	const whole = form === EventForm.Icalendar;
	let text = whole ? "BEGIN:VCALENDAR\nVERSION:2.0\nPRODID:-//SoftCalc//QR Code//EN\nBEGIN:VEVENT\n" : "BEGIN:VEVENT\n";
	if (whole)
	{
		text += "UID:" + (uid ?? newUid() + "@softcalc") + "\n";
		text += "DTSTAMP:" + utc(stamp ?? new Date()) + "\n";
	}
	text += "SUMMARY:" + card(title) + "\n";
	if (allDay)
	{
		// the end day is the day after the last (RFC 5545)
		text += "DTSTART;VALUE=DATE:" + ymd(start) + "\n";
		text += "DTEND;VALUE=DATE:" + ymd(nextDay(end)) + "\n";
	}
	else if (whole)
	{
		text += "DTSTART:" + utc(start) + "\n";
		text += "DTEND:" + utc(end) + "\n";
	}
	else
	{
		text += "DTSTART:" + local(start) + "\n";
		text += "DTEND:" + local(end) + "\n";
	}
	if (place.trim().length > 0)
		text += "LOCATION:" + card(place.trim()) + "\n";
	if (notes.trim().length > 0)
		text += "DESCRIPTION:" + card(notes.trim()) + "\n";
	text += "END:VEVENT";
	if (whole)
		return (text + "\nEND:VCALENDAR").replace(/\n/g, "\r\n");    // RFC 5545 lines end in CRLF
	return text;
}

// Google Calendar's and Outlook.com's new-event pages, times in UTC
function eventLink(title: string, start: Date, end: Date, allDay: boolean, place: string, notes: string, form: EventForm): string
{
	const query: string[] = [];
	const add = (key: string, value: string) =>
	{
		if (value.length > 0)
			query.push(key + "=" + escapeData(value));
	};
	if (form === EventForm.Google)
	{
		add("text", title);
		query.push("dates=" + (allDay ? ymd(start) + "/" + ymd(nextDay(end)) : utc(start) + "/" + utc(end)));
		add("location", place);
		add("details", notes);
		return "https://calendar.google.com/calendar/render?action=TEMPLATE&" + query.join("&");
	}
	add("subject", title);
	if (allDay)
	{
		query.push("startdt=" + dashed(start));
		query.push("enddt=" + dashed(nextDay(end)));
		query.push("allday=true");
	}
	else
	{
		const iso = (time: Date) => time.toISOString().replace(/\.\d{3}Z$/, "Z");
		query.push("startdt=" + escapeData(iso(start)));
		query.push("enddt=" + escapeData(iso(end)));
	}
	add("location", place);
	add("body", notes);
	return "https://outlook.live.com/calendar/0/action/compose?" + query.join("&");
}

// A place, geo:latitude,longitude, from "13.7563, 100.5018" as a map copies it, geo:, or a map link;
// short: what to say of a short link (the desktop looks it up; a browser opens it)
export function place(where: string, short = "A short link holds no place: press Look up"): string
{
	where = where.trim();
	const found = findPlace(where);
	if (found)
		return `geo:${found.lat},${found.lon}`;
	throw new FieldError(0, where.length === 0 ? "Type the latitude and longitude, or paste a map link"
		: isShortLink(where) ? short
		: "No place in it: type the latitude and longitude (-90 to 90, -180 to 180), as 13.7563, 100.5018, or paste a map link");
}

//==================================================================
//  Helpers
//==================================================================
const two = (n: number) => String(n).padStart(2, "0");
const ymd = (d: Date) => `${d.getFullYear()}${two(d.getMonth() + 1)}${two(d.getDate())}`;
const dashed = (d: Date) => `${d.getFullYear()}-${two(d.getMonth() + 1)}-${two(d.getDate())}`;
const local = (d: Date) => `${ymd(d)}T${two(d.getHours())}${two(d.getMinutes())}${two(d.getSeconds())}`;
const utc = (d: Date) => d.toISOString().replace(/[-:]/g, "").replace(/\.\d{3}Z$/, "Z");
const dayOf = (d: Date) => new Date(d.getFullYear(), d.getMonth(), d.getDate()).getTime();
const nextDay = (d: Date) => new Date(d.getFullYear(), d.getMonth(), d.getDate() + 1);

function newUid(): string
{
	// crypto.randomUUID is for https only: a page on http (a LAN test server) could not save (owner 2026-12-21)
	return Array.from(crypto.getRandomValues(new Uint8Array(16)), b => b.toString(16).padStart(2, "0")).join("");
}

// .NET's Uri.EscapeDataString: only A-Z a-z 0-9 - _ . ~ are left as they are
export function escapeData(value: string): string
{
	return encodeURIComponent(value).replace(/[!'()*]/g, c => "%" + c.charCodeAt(0).toString(16).toUpperCase());
}

// Every line ending as the one given
function lines(value: string, ending: string): string
{
	return value.replace(/\r\n|\r|\n|\f|\u0085|\u2028|\u2029/g, ending);
}

// A vCard or iCalendar text value: \ , ; with a \ before, a new line as \n
function card(value: string): string
{
	return lines(value, "\n").replace(/[\\,;]/g, c => "\\" + c).replace(/\n/g, "\\n");
}

function escape(value: string): string
{
	return value.replace(/[\\;,:"]/g, c => "\\" + c);
}
