// actions.ts - What can be done with a code's text: definitions to add, a link to open (web QR, round W1)
//
// As the desktop's QR window: a text of `name=...` and `f(x)=...` lines
// (a [Graph] line and equations after it), as `:qr defs` sends it, can be
// added to the definitions; a link, phone number, text message, e-mail or
// place opens in its own app, only when its button is pressed.

import { splitGraph } from "../transfer";
import type { QrFound } from "./kind";

// How the QR view opens: a text, a History line (its input as typed and its result), a read to start, a note
export interface QrStart
{
	text?: string;
	line?: { input: string; result: string | null };
	read?: "camera" | "picture" | "clipboard";
	note?: string;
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
		default: return null;
	}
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
