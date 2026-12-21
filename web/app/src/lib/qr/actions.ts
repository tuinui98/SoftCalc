// actions.ts - What can be done with a code's text: definitions to add, a link to open (web QR, round W1)
//
// As the desktop's QR window: a text of `name=...` and `f(x)=...` lines
// (a [Graph] line and equations after it), as `:qr defs` sends it, can be
// added to the definitions; a link, phone number, text message, e-mail or
// place opens in its own app, only when its button is pressed.

import { findPlace, isShortLink } from "./maps";
import { exportNames, splitGraph } from "../transfer";
import type { QrFound } from "./kind";

// How the QR view opens: a text, a History line (its input as typed and its result), a read to start, a note
export interface QrStart
{
	text?: string;
	line?: { input: string; result: string | null };
	read?: "camera" | "picture" | "clipboard";
	quick?: boolean;    // the Scan QR tile or shortcut: the folds closed, no timing (owner 2026-12-21)
	note?: string;
	make?: "wifi";    // a form opened at the start: `:qr wifi` alone (round W2)
	place?: string;    // the Place form with this link or text: a map's share (owner 2026-12-21, W6)
}

// Where a text shared to SoftCalc goes (owner 2026-12-21, W6): a map link or a place (Google Maps shares
// "name\nhttps://maps.app.goo.gl/...") to the Place form, any other text into a QR code
export function sharedStart(text: string): QrStart
{
	const link = /https?:\/\/\S+/.exec(text)?.[0];
	if (link && (isShortLink(link) || findPlace(link)))
		return { place: link };
	if (!link && findPlace(text.trim()) && text.trim().length < 80)
		return { place: text.trim() };
	return { text };
}

const DEFINITION_LINE = /^[A-Za-z_]\w*\s*(\([^()]*\))?\s*=(?!=)/;

// The text (CRLF) when it is definitions as `:qr defs` sends them; else null
export function definitions(text: string): string | null
{
	const crlf = text.replace(/\r?\n/g, "\r\n");
	const parts = splitGraph(crlf);
	const lines = parts.definitions.split("\n").map(line => line.trim()).filter(line => line.length > 0);
	return (lines.length > 0 || parts.graph.length > 0) && lines.every(line => DEFINITION_LINE.test(line)) ? crlf : null;
}

// The button that opens a code in its own app, with the address it opens; null for none
export function opener(found: QrFound): { label: string; href: string } | null
{
	const text = found.text.trim();
	switch (found.kind)
	{
		case "Link": return { label: "Open link", href: /^[a-z][a-z0-9+.\-]*:/i.test(text) ? text : "http://" + text };
		case "Phone": return { label: "Call", href: "tel:" + text.replace(/^tel:/i, "") };
		case "Sms": return { label: "Message", href: smsHref(text) };
		case "Email": return /^mailto:/i.test(text) ? { label: "E-mail", href: text } : null;
		case "Place": return { label: "Map", href: mapHref(text) };
		case "Event": return calendarHref(text);
		default: return null;
	}
}

// A web search for what a plain text or a barcode holds (owner 2026-12-21): a product's number, a book's ISBN,
// else the text itself (the first 200 letters); none for a code that holds a link, contact, network...
export function searchHref(found: QrFound): { label: string; href: string } | null
{
	const text = found.text.trim();
	if (found.kind !== "Text" || text.length === 0)
		return null;
	const google = (query: string) => "https://www.google.com/search?q=" + encodeURIComponent(query);
	const product = /^(EAN|UPC)/.test(found.formatName ?? "") && /^\d{8,14}$/.test(text);
	if (product && /^97[89]\d{10}$/.test(text))
		return { label: "Look up the book", href: google("ISBN " + text) };
	if (product)
		return { label: "Look up the product", href: google(text) };
	return { label: "Search the web", href: google(text.replace(/\s+/g, " ").slice(0, 200)) };
}

function smsHref(text: string): string
{
	const to = /^smsto:([^:]*)(?::([\s\S]*))?$/i.exec(text);
	return to ? `sms:${to[1]}${to[2] ? "?body=" + encodeURIComponent(to[2]) : ""}` : text;
}

// A geo: place in Google Maps (a phone opens its Maps app from the link)
function mapHref(text: string): string
{
	const match = /^geo:([\-0-9.]+),([\-0-9.]+)/i.exec(text);
	return match ? `https://www.google.com/maps/search/?api=1&query=${match[1]},${match[2]}` : text;
}

// An event in Google Calendar's "add an event" page, filled in; null without a start
function calendarHref(text: string): { label: string; href: string } | null
{
	const field = (name: string) => new RegExp(`^${name}(?:;[^:\\r\\n]*)?:(.*)$`, "im").exec(text)?.[1].trim() ?? "";
	const start = field("DTSTART");
	if (!start)
		return null;
	const query = new URLSearchParams({ action: "TEMPLATE", text: icalText(field("SUMMARY")), dates: `${start}/${field("DTEND") || start}` });
	const where = icalText(field("LOCATION"));
	const about = icalText(field("DESCRIPTION"));
	if (where)
		query.set("location", where);
	if (about)
		query.set("details", about);
	return { label: "Add to Google Calendar", href: "https://calendar.google.com/calendar/render?" + query.toString() };
}

// An iCalendar text value without its backslash escapes
function icalText(value: string): string
{
	return value.replace(/\\n/gi, "\n").replace(/\\([,;\\])/g, "$1");
}

// A file to save that a phone opens in its own app: a contact (.vcf), an event (.ics); null for none
export function fileOf(found: QrFound): { label: string; name: string; type: string; text: string } | null
{
	const text = found.text.trim().replace(/\r?\n/g, "\r\n");
	if (found.kind === "Contact")
	{
		const card = /^BEGIN:VCARD/i.test(text) ? text : meCard(text);
		return card ? { label: "Save contact", name: exportNames().contact, type: "text/vcard", text: card + "\r\n" } : null;
	}
	if (found.kind === "Event")
	{
		const calendar = /^BEGIN:VCALENDAR/i.test(text) ? text
			: `BEGIN:VCALENDAR\r\nVERSION:2.0\r\nPRODID:-//SoftCalc//QR//EN\r\n${text}\r\nEND:VCALENDAR`;
		return { label: "Save event", name: exportNames().event, type: "text/calendar", text: calendar + "\r\n" };
	}
	return null;
}

// A MECARD (or BIZCARD-like MECARD) as a vCard 3.0; null when it is not one
function meCard(text: string): string | null
{
	const body = /^MECARD:([\s\S]*)$/i.exec(text)?.[1];
	if (body === undefined)
		return null;
	const lines = ["BEGIN:VCARD", "VERSION:3.0"];
	// fields split at ; not after a backslash
	for (const part of body.split(/(?<!\\);/))
	{
		const at = part.indexOf(":");
		if (at < 1)
			continue;
		const key = part.slice(0, at).toUpperCase();
		const value = part.slice(at + 1).replace(/\\([\\;:,])/g, "$1").trim();
		if (!value)
			continue;
		if (key === "N")
		{
			const [last, first = ""] = value.split(",");
			lines.push(`N:${last.trim()};${first.trim()};;;`, `FN:${(first.trim() + " " + last.trim()).trim()}`);
		}
		else if (key === "TEL" || key === "EMAIL" || key === "URL" || key === "NOTE" || key === "BDAY")
			lines.push(`${key}:${value}`);
		else if (key === "ADR")
			lines.push(`ADR:;;${value};;;;`);
	}
	lines.push("END:VCARD");
	return lines.join("\r\n");
}
