// saved.ts - QR codes kept in SoftCalc on the web and in the APK (IndexedDB), and the file they go out and come in as
//
// W4c of the web QR plan (owner 2026-12-21), as the desktop's Saved tab
// (QrStore.cs): each kept code has a name, its text, its level, version and
// mask, or a barcode's kind, heights and shape, and its whole style with
// its pictures (as data URLs). Kept in the browser's IndexedDB: a logo or a
// picture is too large for localStorage.
// Export writes one JSON file the desktop's Saved tab imports, and Import
// reads the desktop's export: the desktop's qr-codes.json fields (QrSaved,
// QrStyle, QrSticker), its pictures in the file as data URLs instead of
// paths ("Format": "softcalc-qr-codes"). The fonts map between the web's
// five and the desktop's families.

import { checked, FONTS, type QrStyle } from "./art";
import { kindOf as barcodeKind } from "./barcode";

export interface SavedCode
{
	id: string;
	name: string;
	text: string;
	level: "L" | "M" | "Q" | "H" | null;    // null: Auto
	version: number | null;
	mask: number | null;
	format: string | null;    // a barcode's kind (CODE_128); null a QR code
	barHeight: number;
	rowHeight: number;
	rectangle: boolean;    // a Data Matrix forced oblong
	turned: boolean;
	style: QrStyle;
	created: string;    // ISO time, UTC
	modified: string;
}

const DB = "softcalc-qr";
const STORE = "codes";

function open(): Promise<IDBDatabase>
{
	return new Promise((resolve, reject) =>
	{
		const request = indexedDB.open(DB, 1);
		request.onupgradeneeded = () => request.result.createObjectStore(STORE, { keyPath: "id" });
		request.onsuccess = () => resolve(request.result);
		request.onerror = () => reject(request.error);
	});
}

async function run<T>(mode: IDBTransactionMode, act: (store: IDBObjectStore) => IDBRequest<T>): Promise<T>
{
	const db = await open();
	try
	{
		return await new Promise<T>((resolve, reject) =>
		{
			const request = act(db.transaction(STORE, mode).objectStore(STORE));
			request.onsuccess = () => resolve(request.result);
			request.onerror = () => reject(request.error);
		});
	}
	finally
	{
		db.close();
	}
}

// Every kept code, the newest change first
export async function loadSaved(): Promise<SavedCode[]>
{
	const all = await run<SavedCode[]>("readonly", store => store.getAll() as IDBRequest<SavedCode[]>);
	return all.map(cleaned).filter((c): c is SavedCode => c !== null).sort((a, b) => b.modified.localeCompare(a.modified));
}

export function putSaved(code: SavedCode): Promise<IDBValidKey>
{
	return run("readwrite", store => store.put($snapshot(code)));
}

export function deleteSaved(id: string): Promise<undefined>
{
	return run("readwrite", store => store.delete(id));
}

// A plain copy (IndexedDB cannot store Svelte's state proxies)
function $snapshot<T>(value: T): T
{
	return JSON.parse(JSON.stringify(value)) as T;
}

export function newId(): string
{
	// crypto.randomUUID is for https only: a page on http (a LAN test server) could not save (owner 2026-12-21)
	return Array.from(crypto.getRandomValues(new Uint8Array(16)), b => b.toString(16).padStart(2, "0")).join("");
}

// A stored or imported code put in range; null when it is not one
function cleaned(raw: unknown): SavedCode | null
{
	if (!raw || typeof raw !== "object")
		return null;
	const r = raw as Partial<Record<keyof SavedCode, unknown>>;
	if (typeof r.id !== "string" || !r.id || typeof r.text !== "string")
		return null;
	const int = (value: unknown, low: number, high: number) => typeof value === "number" && Number.isInteger(value) && value >= low && value <= high ? value : null;
	const time = (value: unknown) => typeof value === "string" && !Number.isNaN(Date.parse(value)) ? new Date(value).toISOString() : new Date().toISOString();
	return {
		id: r.id, name: typeof r.name === "string" ? r.name : "", text: r.text,
		level: r.level === "L" || r.level === "M" || r.level === "Q" || r.level === "H" ? r.level : null,
		version: int(r.version, 1, 40), mask: int(r.mask, 0, 7),
		format: typeof r.format === "string" && barcodeKind(r.format) ? r.format : null,
		barHeight: int(r.barHeight, 10, 200) ?? 40, rowHeight: int(r.rowHeight, 1, 10) ?? 3,
		rectangle: r.rectangle === true, turned: r.turned === true,
		style: checked(r.style), created: time(r.created), modified: time(r.modified),
	};
}

//==================================================================
//  The file shared with the desktop
//==================================================================
export const FILE_FORMAT = "softcalc-qr-codes";

// the web's fonts as the desktop's families, and back (a family the web does not have: Auto)
const DESKTOP_FONTS: Record<string, string> = { "": "", sans: "Segoe UI", serif: "Georgia", mono: "Consolas", round: "Arial Rounded MT Bold" };

function webFont(family: unknown): string
{
	if (typeof family !== "string")
		return "";
	const found = Object.entries(DESKTOP_FONTS).find(([, name]) => name.toLowerCase() === family.toLowerCase());
	if (found)
		return found[0];
	return FONTS.some(([key]) => key === family) ? family : "";
}

function desktopStyle(style: QrStyle, turned: boolean)
{
	return {
		Dots: style.dots, Corners: style.corners, DotColor: style.dotColor, CornerColor: style.cornerColor,
		Background: style.background, FrameColor: style.frameColor, Outside: style.outside, TextColor: style.textColor,
		Logo: style.logo, LogoPercent: style.logoPercent, Frame: style.frame, Caption: style.caption,
		CaptionFromCode: style.captionFromCode, TopCaption: style.topCaption, TopFromCode: style.topFromCode,
		Font: DESKTOP_FONTS[style.font] ?? "", Bold: style.bold, Italic: style.italic, TextPercent: style.textPercent,
		Space: style.space, KindIcon: style.kindIcon, Turned: turned,
		Stickers: style.stickers.map(s => ({ Icon: s.icon, Image: s.image, Color: s.color, X: s.x, Y: s.y, Size: s.size })),
	};
}

// The codes as the shared file's text
export function exportText(codes: SavedCode[]): string
{
	return JSON.stringify({
		Format: FILE_FORMAT, Version: 1,
		Codes: codes.map(c => ({
			Id: c.id, Name: c.name, Text: c.text, Level: c.level, Version: c.version, Mask: c.mask,
			Style: desktopStyle(c.style, c.turned), Format: c.format, BarHeight: c.format ? c.barHeight : null,
			RowHeight: c.format ? c.rowHeight : null, Rectangle: c.rectangle, Created: c.created, Modified: c.modified,
		})),
	}, null, 2);
}

// The codes in a shared file (the desktop's export or the web's); an error for a file that is not one
export function importText(text: string): { codes: SavedCode[]; error: string | null }
{
	let file: unknown;
	try
	{
		file = JSON.parse(text);
	}
	catch
	{
		return { codes: [], error: "not a SoftCalc QR codes file (not JSON)" };
	}
	const f = file as { Format?: unknown; Codes?: unknown };
	if (!f || f.Format !== FILE_FORMAT || !Array.isArray(f.Codes))
		return { codes: [], error: "not a SoftCalc QR codes file (Export from Saved makes one)" };
	const codes: SavedCode[] = [];
	for (const raw of f.Codes as Record<string, unknown>[])
	{
		const s = (raw?.Style ?? {}) as Record<string, unknown>;
		const stickers = Array.isArray(s.Stickers) ? (s.Stickers as Record<string, unknown>[]).map(k =>
			({ icon: k?.Icon, image: k?.Image, color: k?.Color, x: k?.X, y: k?.Y, size: k?.Size })) : [];
		const style = checked({
			dots: s.Dots, corners: s.Corners, dotColor: s.DotColor, cornerColor: s.CornerColor, background: s.Background,
			frameColor: s.FrameColor, outside: s.Outside, textColor: s.TextColor, logo: s.Logo, logoPercent: s.LogoPercent,
			frame: s.Frame, caption: s.Caption, captionFromCode: s.CaptionFromCode, topCaption: s.TopCaption,
			topFromCode: s.TopFromCode, font: webFont(s.Font), bold: s.Bold, italic: s.Italic, textPercent: s.TextPercent,
			space: s.Space, kindIcon: s.KindIcon, stickers,
		});
		const code = cleaned({
			id: raw?.Id, name: raw?.Name, text: raw?.Text, level: raw?.Level, version: raw?.Version, mask: raw?.Mask,
			format: raw?.Format, barHeight: raw?.BarHeight, rowHeight: raw?.RowHeight, rectangle: raw?.Rectangle,
			turned: s.Turned, style, created: raw?.Created, modified: raw?.Modified,
		});
		if (code)
			codes.push(code);
	}
	return { codes, error: null };
}
