// print.ts - Copies of a code on paper: how many fit, the pages as SVG in millimetres (web QR W5, owner 2026-12-21)
//
// The desktop's Print... (ui/SoftCalc/Logic/QrPrint.cs, UI/QrPrintDialog.cs)
// on the web: copies, the size of the code itself in centimetres (the dark
// square, not its quiet zone, frame or texts), each copy another mask, the
// gap, the margins, A4, A5 or Letter, portrait or landscape, the grid centred
// or from the top left, and cut lines or crop marks. A page is an SVG in
// millimetres, so it prints at its size: the browser's print (or Android's,
// in the APK) takes it with @page set to the paper and no margin of its own.

import { make, type QrCode, type QrMade, type QrOptions } from "./code";
import { layout, type QrStyle, type Words } from "./art";

export const PAPERS = { A4: [210, 297], A5: [148, 210], Letter: [215.9, 279.4] } as const;
export type Paper = keyof typeof PAPERS;
export type Cut = "none" | "lines" | "marks";

export interface PrintPrefs
{
	copies: number;
	codeCm: number;    // the code itself, its dark square
	differ: boolean;    // each copy another mask
	gapMm: number;
	margins: [number, number, number, number];    // mm: top, right, bottom, left
	paper: Paper;
	landscape: boolean;
	centre: boolean;
	cut: Cut;
}

export const PRINT_DEFAULTS: PrintPrefs = {
	copies: 12, codeCm: 3, differ: false, gapMm: 5, margins: [10, 10, 10, 10], paper: "A4", landscape: false, centre: true, cut: "none",
};

const KEY = "softcalc-qr-print";

const within = (value: unknown, low: number, high: number, fallback: number) =>
	typeof value === "number" && Number.isFinite(value) ? Math.min(high, Math.max(low, value)) : fallback;

// Prefs from storage or a hand-made object, each value in its range
export function checkedPrint(raw: unknown): PrintPrefs
{
	const r = (raw && typeof raw === "object" ? raw : {}) as Partial<Record<keyof PrintPrefs, unknown>>;
	const d = PRINT_DEFAULTS;
	const margins = Array.isArray(r.margins) && r.margins.length === 4
		? r.margins.map((m, i) => within(m, 0, 100, d.margins[i])) as [number, number, number, number] : [...d.margins] as [number, number, number, number];
	return {
		copies: Math.round(within(r.copies, 1, 500, d.copies)),
		codeCm: within(r.codeCm, 1, 25, d.codeCm),
		differ: typeof r.differ === "boolean" ? r.differ : d.differ,
		gapMm: within(r.gapMm, 0, 100, d.gapMm),
		margins,
		paper: typeof r.paper === "string" && r.paper in PAPERS ? r.paper as Paper : d.paper,
		landscape: typeof r.landscape === "boolean" ? r.landscape : d.landscape,
		centre: typeof r.centre === "boolean" ? r.centre : d.centre,
		cut: r.cut === "lines" || r.cut === "marks" ? r.cut : d.cut,
	};
}

export function loadPrint(): PrintPrefs
{
	try
	{
		return checkedPrint(JSON.parse(localStorage.getItem(KEY) ?? "null"));
	}
	catch
	{
		return checkedPrint(null);
	}
}

export function savePrint(prefs: PrintPrefs)
{
	try
	{
		localStorage.setItem(KEY, JSON.stringify(prefs));
	}
	catch
	{
		// storage full or refused: the choices last this visit only
	}
}

//==================================================================
//  The codes and how they sit on a page
//==================================================================
// Copies of the text: the code made, or each another mask (Auto's first, then from the lowest penalty up, round
// again past eight); a barcode has no masks
export async function codesFor(text: string, options: QrOptions, made: QrMade, copies: number, differ: boolean): Promise<QrCode[]>
{
	const first = made.code;
	if (!first || copies < 1)
		return [];
	if (!differ || first.format || made.scores.length === 0)
		return Array<QrCode>(copies).fill(first);
	const masks = [...made.scores].sort((a, b) => (a.mask === first.mask ? 0 : 1) - (b.mask === first.mask ? 0 : 1)
		|| a.total - b.total || a.mask - b.mask).map(s => s.mask);
	const byMask = new Map<number, QrCode>([[first.mask, first]]);
	const codes: QrCode[] = [];
	for (let i = 0; i < copies; i++)
	{
		const mask = masks[i % masks.length];
		let code = byMask.get(mask);
		if (!code)
		{
			code = (await make(text, { ...options, mask, version: first.version, level: first.level })).code ?? first;
			byMask.set(mask, code);
		}
		codes.push(code);
	}
	return codes;
}

// A styled code's whole picture in millimetres when the code itself is codeMm wide
export function pictureMm(code: QrCode, style: QrStyle, words: Words | null, codeMm: number): { w: number; h: number }
{
	const at = layout(code, style, words, 1);
	const module = codeMm / Math.max(1, at.span);
	return { w: at.whole.w * module, h: at.whole.h * module };
}

// The paper as it lies, in mm
export function paperMm(prefs: PrintPrefs): { w: number; h: number }
{
	const [w, h] = PAPERS[prefs.paper];
	return prefs.landscape ? { w: h, h: w } : { w, h };
}

// How many cells fit in rows and columns with a gap between them; a hair's tolerance for a grid that fits exactly
export function grid(area: { w: number; h: number }, cell: { w: number; h: number }, gap: number): { columns: number; rows: number }
{
	const hair = 0.01;
	const columns = cell.w <= 0 ? 0 : Math.floor((area.w + gap + hair) / (cell.w + gap));
	const rows = cell.h <= 0 ? 0 : Math.floor((area.h + gap + hair) / (cell.h + gap));
	return { columns: Math.max(0, columns), rows: Math.max(0, rows) };
}

export interface Plan
{
	paper: { w: number; h: number };
	area: { x: number; y: number; w: number; h: number };
	cell: { w: number; h: number };
	columns: number;
	rows: number;
	each: number;    // on a page
	pages: number;
}

export function plan(prefs: PrintPrefs, cell: { w: number; h: number }): Plan
{
	const paper = paperMm(prefs);
	const [top, right, bottom, left] = prefs.margins;
	const area = { x: left, y: top, w: Math.max(0, paper.w - left - right), h: Math.max(0, paper.h - top - bottom) };
	const { columns, rows } = grid(area, cell, prefs.gapMm);
	const each = columns * rows;
	return { paper, area, cell, columns, rows, each, pages: each === 0 ? 0 : Math.ceil(prefs.copies / each) };
}

// What the window says: the count, the pages, the picture's size and a cut piece's
export function planText(prefs: PrintPrefs, p: Plan): string
{
	const cm = (mm: number) => (mm / 10).toFixed(1);
	let size = `Each picture ${cm(p.cell.w)} x ${cm(p.cell.h)} cm (the code ${prefs.codeCm.toFixed(1)} cm, with its quiet zone, frame and texts).`;
	if (prefs.cut === "lines")
		size += ` Cut on the lines, each piece ${cm(p.cell.w + prefs.gapMm)} x ${cm(p.cell.h + prefs.gapMm)} cm (half the gap each side).`;
	else if (prefs.cut === "marks")
		size += ` Cut on the marks, each piece ${cm(p.cell.w)} x ${cm(p.cell.h)} cm.`;
	if (p.each === 0)
		return "Too large for the paper inside the margins. " + size;
	return `${p.each} on a page (${p.columns} x ${p.rows}), ${p.pages} page${p.pages === 1 ? "" : "s"} of ${prefs.paper}. ` + size;
}

//==================================================================
//  The pages as SVG
//==================================================================
const n = (v: number) => (Math.round(v * 1000) / 1000).toString();

// Each page an SVG document in mm; picture(code) gives a code's styled SVG (its viewBox the layout at scale 1).
// A code drawn once a page (a symbol) and placed with <use>; idPrefix keeps the ids apart when pages share a document.
// sizeOf: a code's own picture in mm when the codes differ (several saved codes), centred in its cell; else the cell.
export function pageSvgs(codes: QrCode[], picture: (code: QrCode) => string, prefs: PrintPrefs, p: Plan, idPrefix = "qrp",
	sizeOf?: (code: QrCode) => { w: number; h: number }): string[]
{
	if (p.each === 0 || codes.length === 0)
		return [];
	const pages: string[] = [];
	const { columns, cell } = p;
	const gap = prefs.gapMm;
	const cache = new Map<QrCode, { view: string; inner: string }>();
	const parts = (code: QrCode) =>
	{
		let got = cache.get(code);
		if (!got)
		{
			const svg = picture(code);
			const view = /viewBox="([^"]+)"/.exec(svg)?.[1] ?? "0 0 1 1";
			const inner = svg.replace(/^[\s\S]*?<svg[^>]*>/, "").replace(/<\/svg>\s*$/, "");
			got = { view, inner };
			cache.set(code, got);
		}
		return got;
	};
	for (let page = 0, next = 0; next < codes.length; page++)
	{
		const on = Math.min(p.each, codes.length - next);
		const usedColumns = Math.min(columns, on), usedRows = Math.ceil(on / columns);
		let x0 = p.area.x, y0 = p.area.y;
		if (prefs.centre)
		{
			x0 += (p.area.w - (usedColumns * cell.w + (usedColumns - 1) * gap)) / 2;
			y0 += (p.area.h - (usedRows * cell.h + (usedRows - 1) * gap)) / 2;
		}
		const ids = new Map<QrCode, string>();
		let defs = "", body = "";
		for (let i = 0; i < on; i++)
		{
			const code = codes[next + i];
			let id = ids.get(code);
			if (!id)
			{
				id = `${idPrefix}${page}-${ids.size}`;
				ids.set(code, id);
				const { view, inner } = parts(code);
				defs += `<symbol id="${id}" viewBox="${view}">${inner}</symbol>\n`;
			}
			const own = sizeOf?.(code) ?? cell;
			const x = x0 + (i % columns) * (cell.w + gap) + (cell.w - own.w) / 2, y = y0 + Math.floor(i / columns) * (cell.h + gap) + (cell.h - own.h) / 2;
			body += `<use href="#${id}" x="${n(x)}" y="${n(y)}" width="${n(own.w)}" height="${n(own.h)}"/>\n`;
		}
		const guides = cutGuides(prefs.cut, x0, y0, cell, gap, usedColumns, usedRows, on, columns);
		pages.push(`<svg xmlns="http://www.w3.org/2000/svg" width="${n(p.paper.w)}mm" height="${n(p.paper.h)}mm" `
			+ `viewBox="0 0 ${n(p.paper.w)} ${n(p.paper.h)}">\n<defs>\n${defs}</defs>\n`
			+ `<rect width="${n(p.paper.w)}" height="${n(p.paper.h)}" fill="#FFFFFF"/>\n${body}${guides}</svg>\n`);
		next += on;
	}
	return pages;
}

// Cut guides (owner 2026-12-15), drawn over the pictures (2026-12-21): dashed lines through the middle of the gaps and round the grid, or marks at each
// picture's corners pointing out from it
function cutGuides(cut: Cut, x0: number, y0: number, cell: { w: number; h: number }, gap: number, usedColumns: number,
	usedRows: number, count: number, columns: number): string
{
	if (cut === "none")
		return "";
	let d = "";
	if (cut === "lines")
	{
		const left = x0 - gap / 2, top = y0 - gap / 2;
		const right = x0 + usedColumns * (cell.w + gap) - gap / 2, bottom = y0 + usedRows * (cell.h + gap) - gap / 2;
		for (let c = 0; c <= usedColumns; c++)
		{
			const x = left + c * (cell.w + gap);
			d += `M${n(x)} ${n(top)}V${n(bottom)}`;
		}
		for (let r = 0; r <= usedRows; r++)
		{
			const y = top + r * (cell.h + gap);
			d += `M${n(left)} ${n(y)}H${n(right)}`;
		}
		return `<path d="${d}" fill="none" stroke="#808080" stroke-width="0.25" stroke-dasharray="1.5 1"/>\n`;
	}
	const length = 3, away = 1;
	for (let i = 0; i < count; i++)
	{
		const xa = x0 + (i % columns) * (cell.w + gap), ya = y0 + Math.floor(i / columns) * (cell.h + gap);
		for (const [x, y, dx, dy] of [[xa, ya, -1, -1], [xa + cell.w, ya, 1, -1], [xa, ya + cell.h, -1, 1], [xa + cell.w, ya + cell.h, 1, 1]])
			d += `M${n(x + dx * away)} ${n(y)}H${n(x + dx * (away + length))}M${n(x)} ${n(y + dy * away)}V${n(y + dy * (away + length))}`;
	}
	return `<path d="${d}" fill="none" stroke="#808080" stroke-width="0.25"/>\n`;
}
