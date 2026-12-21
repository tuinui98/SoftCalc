// sheet.ts - Several saved codes on one sheet: each made as kept, with its own style (owner 2026-12-21)
//
// Print several... in the Saved list: each code its number of copies, the code itself the same size for all
// (so they scan alike), a cell the size of the largest picture, a smaller picture centred in its cell, in the
// list's order. The paper, margins, gap, cut guides and centring are the one-code print's (print.ts).

import { make, type QrCode, type QrMade } from "./code";
import { makeBarcode } from "./barcode";
import { captionOf, draw, kindIcon, layout, svgCanvas, type Logo, type Words } from "./art";
import { kind, kindOf } from "./kind";
import { codesFor, pictureMm } from "./print";
import type { SavedCode } from "./saved";

// A saved code made again as kept: its level, version and mask, or its barcode's kind and heights
export async function madeOf(saved: SavedCode, weights: number[]): Promise<QrMade>
{
	if (!saved.format)
		return make(saved.text, { level: saved.level ?? (saved.style.logo ? "H" : null), mask: saved.mask, version: saved.version, weights });
	const bar = await makeBarcode(saved.text, { format: saved.format, barHeight: saved.barHeight, rowHeight: saved.rowHeight,
		square: !saved.rectangle, turned: saved.turned });
	return { code: bar.code, error: bar.error, scores: [], auto: -1 };
}

// Its captions as the QR page writes them: typed, or from what the code holds
export function wordsOf(saved: SavedCode, code: QrCode): Words | null
{
	const style = saved.style;
	const what = code.format ? kindOf(code.reads ?? saved.text, code.format) : kind(saved.text);
	const fromCode = () => captionOf(saved.text, what, code.reads ?? null);
	const top = style.topFromCode ? fromCode() : style.topCaption.trim() || null;
	const bottom = style.captionFromCode ? fromCode() : style.caption.trim() || null;
	if (!top && !bottom)
		return null;
	return { top, bottom, icon: kindIcon(what.kind) };
}

// Whether its style draws an icon (the icon list then loads first)
export function wantsIcons(saved: SavedCode): boolean
{
	const s = saved.style;
	return s.stickers.some(t => t.icon) || s.kindIcon && (s.caption.trim() !== "" || s.captionFromCode);
}

export interface SheetItem
{
	saved: SavedCode;
	codes: QrCode[];    // its copies (another mask each when asked)
	picture: (code: QrCode) => string;    // a copy's styled SVG, its viewBox the layout at scale 1
	size: { w: number; h: number };    // its picture in mm
}

async function decoded(url: string): Promise<HTMLImageElement | null>
{
	const image = new Image();
	image.src = url;
	try
	{
		await image.decode();
		return image;
	}
	catch
	{
		return null;
	}
}

// Each saved code with copies, made and drawn; one that does not make is left out and named in skipped
export async function sheetItems(chosen: { saved: SavedCode; copies: number }[], weights: number[], codeMm: number, differ: boolean,
	iconOf: (key: string) => string | null): Promise<{ items: SheetItem[]; skipped: string[] }>
{
	const g = document.createElement("canvas").getContext("2d")!;
	const measure = (words: string, font: string) =>
	{
		g.font = font;
		return g.measureText(words).width;
	};
	const items: SheetItem[] = [];
	const skipped: string[] = [];
	for (const { saved, copies } of chosen)
	{
		if (copies < 1)
			continue;
		const made = await madeOf(saved, weights);
		const first = made.code;
		if (!first)
		{
			skipped.push(saved.name || saved.text.slice(0, 20));
			continue;
		}
		const style = saved.style;
		const options = { level: first.level, mask: null, version: first.version, weights };
		const codes = await codesFor(saved.text, options, made, copies, differ && !saved.format);
		// its pictures' own sizes, to fit them as on screen
		const sizes = new Map<string, [number, number]>();
		for (const url of style.stickers.map(t => t.image).filter(u => u))
		{
			const image = await decoded(url!);
			if (image)
				sizes.set(url!, [image.naturalWidth, image.naturalHeight]);
		}
		const logoImage = style.logo ? await decoded(style.logo) : null;
		const logo: Logo | null = logoImage ? { image: logoImage, url: style.logo } : null;
		const picture = (code: QrCode) =>
		{
			const words = wordsOf(saved, code);
			const at = layout(code, style, words, 1);
			const svg = svgCanvas(measure, iconOf, url => sizes.get(url) ?? null);
			draw(svg, code, style, logo, words, at);
			return svg.document(at);
		};
		items.push({ saved, codes, picture, size: pictureMm(first, style, wordsOf(saved, first), codeMm) });
	}
	return { items, skipped };
}

// The cell: as large as the largest picture
export function sheetCell(items: SheetItem[]): { w: number; h: number }
{
	return { w: Math.max(0, ...items.map(i => i.size.w)), h: Math.max(0, ...items.map(i => i.size.h)) };
}
