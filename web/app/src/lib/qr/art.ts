// art.ts - A code drawn with a style: dot and corner shapes, colours, a logo, a frame and a caption (a port of the desktop's QrArt.cs)
//
// W4a of the web QR plan (owner 2026-12-21). The desktop's round 5 style, the
// same names, colour sets and layout, so a code styled on either looks the
// same. Layout in modules: the code with its quiet zone; with a frame a
// border round it and Space modules outside (without a frame Space - 2 of
// ground); a caption takes a band under the code, one module of it in the
// quiet zone. One layout draws on a canvas (screen, PNG) or as SVG text.
// A code read from elsewhere (its modules as read) is styled the same way.
// The view reads each styled code back and warns when it does not read.
//
// W4b (owner 2026-12-21, the desktop's round 8): a text above and below (two
// lines each), a font, bold and italic, a size (Auto: the largest that
// fits), the kind's icon beside the text below, and decorations (Phosphor
// icons in a colour, or pictures) anywhere but on the code: two modules of
// its quiet zone stay clear.

import { frame, type QrCode } from "./code";
import { brief, type QrFound, type QrKind } from "./kind";
import * as promptpay from "./promptpay";

export const SHAPES = ["square", "rounded", "circle"] as const;
export const FRAMES = ["none", "line", "rounded", "thick"] as const;
export type Shape = (typeof SHAPES)[number];
export type FrameKind = (typeof FRAMES)[number];
export type Part = "dot" | "corner" | "background" | "frame" | "outside" | "text" | "sticker";
export const FONTS: [string, string][] = [["", "Auto"], ["sans", "Sans"], ["serif", "Serif"], ["mono", "Mono"], ["round", "Rounded"]];
export const MAX_STICKERS = 40;

// A decoration: a built-in icon ("fill/wifi") in a colour ("" the frame's), or a picture (a data URL); its centre
// as a share of the whole picture, its width as a share of the code's
export interface Sticker
{
	icon: string;
	image: string;
	color: string;
	x: number;
	y: number;
	size: number;
}

export interface QrStyle
{
	dots: Shape;
	corners: Shape;
	dotColor: string;    // #RRGGBB
	cornerColor: string;
	background: string;
	frameColor: string;
	outside: string;
	textColor: string;
	logo: string;    // a picture as a data URL; "" none
	logoPercent: number;    // of the code's width, 10-30
	frame: FrameKind;
	caption: string;    // the text below the code (two lines at most)
	captionFromCode: boolean;
	topCaption: string;    // the text above
	topFromCode: boolean;
	font: string;    // FONTS: "" Auto (the page's sans), sans, serif, mono, round
	bold: boolean;
	italic: boolean;
	textPercent: number;    // the letters' height, % of the code's width; 0 Auto
	kindIcon: boolean;    // the code's kind's icon beside the text below
	space: number;    // modules round the frame, 2-10
	stickers: Sticker[];
}

export const PLAIN: QrStyle = {
	dots: "square", corners: "square", dotColor: "#000000", cornerColor: "#000000", background: "#FFFFFF",
	frameColor: "#000000", outside: "#FFFFFF", textColor: "#000000", logo: "", logoPercent: 20, frame: "none",
	caption: "", captionFromCode: false, topCaption: "", topFromCode: false, font: "", bold: true, italic: false,
	textPercent: 0, kindIcon: false, space: 2, stickers: [],
};

// The six colours by part, in the order the view lists them
export const PARTS: [Part, keyof QrStyle, string][] = [
	["dot", "dotColor", "Dots"], ["corner", "cornerColor", "Corners"], ["background", "background", "Background"],
	["frame", "frameColor", "Frame"], ["outside", "outside", "Outside"], ["text", "textColor", "Text"],
];

// Ready sets of the six colours (the desktop's QrPalette.All): dots, corners, background, frame, outside, text
export const PALETTES: [string, string, string, string, string, string, string][] = [
	["Classic", "#000000", "#000000", "#FFFFFF", "#000000", "#FFFFFF", "#000000"],
	["Ink", "#1F2937", "#111827", "#FFFFFF", "#374151", "#F3F4F6", "#111827"],
	["Navy", "#1E3A8A", "#1D4ED8", "#FFFFFF", "#1E3A8A", "#DBEAFE", "#1E3A8A"],
	["Forest", "#14532D", "#15803D", "#FFFFFF", "#166534", "#DCFCE7", "#14532D"],
	["Berry", "#701A75", "#BE185D", "#FFFFFF", "#86198F", "#FCE7F3", "#701A75"],
	["Sunset", "#7C2D12", "#C2410C", "#FFFBEB", "#C2410C", "#FED7AA", "#7C2D12"],
	["Cocoa", "#3E2723", "#6D4C41", "#FFF8E1", "#5D4037", "#EFEBE9", "#3E2723"],
];

export function applyPalette(style: QrStyle, set: (typeof PALETTES)[number]): QrStyle
{
	const [, dotColor, cornerColor, background, frameColor, outside, textColor] = set;
	return { ...style, dotColor, cornerColor, background, frameColor, outside, textColor };
}

// A colour as #RRGGBB, or null
export function hex(text: unknown): string | null
{
	return typeof text === "string" && /^#[0-9a-fA-F]{6}$/.test(text) ? text.toUpperCase() : null;
}

// A style read back from storage, each value put in range
export function checked(raw: unknown): QrStyle
{
	const r = (raw && typeof raw === "object" ? raw : {}) as Partial<Record<keyof QrStyle, unknown>>;
	const pick = <T extends string>(value: unknown, all: readonly T[], plain: T): T => all.includes(value as T) ? value as T : plain;
	const num = (value: unknown, low: number, high: number, plain: number) =>
		typeof value === "number" && Number.isFinite(value) ? Math.min(high, Math.max(low, Math.round(value))) : plain;
	return {
		dots: pick(r.dots, SHAPES, PLAIN.dots), corners: pick(r.corners, SHAPES, PLAIN.corners),
		dotColor: hex(r.dotColor) ?? PLAIN.dotColor, cornerColor: hex(r.cornerColor) ?? PLAIN.cornerColor,
		background: hex(r.background) ?? PLAIN.background, frameColor: hex(r.frameColor) ?? PLAIN.frameColor,
		outside: hex(r.outside) ?? PLAIN.outside, textColor: hex(r.textColor) ?? PLAIN.textColor,
		logo: typeof r.logo === "string" && r.logo.startsWith("data:image/") ? r.logo : "",
		logoPercent: num(r.logoPercent, 10, 30, PLAIN.logoPercent), frame: pick(r.frame, FRAMES, PLAIN.frame),
		caption: typeof r.caption === "string" ? r.caption : "", captionFromCode: r.captionFromCode === true,
		topCaption: typeof r.topCaption === "string" ? r.topCaption : "", topFromCode: r.topFromCode === true,
		font: FONTS.some(([f]) => f === r.font) ? r.font as string : "", bold: r.bold !== false, italic: r.italic === true,
		textPercent: r.textPercent === 0 ? 0 : num(r.textPercent, 3, 20, 0), kindIcon: r.kindIcon === true,
		space: num(r.space, 2, 10, PLAIN.space),
		stickers: (Array.isArray(r.stickers) ? r.stickers : []).map(stickerOf).filter((x): x is Sticker => x !== null).slice(0, MAX_STICKERS),
	};
}

function stickerOf(raw: unknown): Sticker | null
{
	if (!raw || typeof raw !== "object")
		return null;
	const r = raw as Partial<Record<keyof Sticker, unknown>>;
	const icon = typeof r.icon === "string" && /^(fill|regular)\/[a-z-]+$/.test(r.icon) ? r.icon : "";
	const image = typeof r.image === "string" && r.image.startsWith("data:image/") ? r.image : "";
	if (!icon && !image)
		return null;
	const share = (value: unknown, low: number, high: number, plain: number) =>
		typeof value === "number" && Number.isFinite(value) ? Math.min(high, Math.max(low, value)) : plain;
	return { icon, image: icon ? "" : image, color: hex(r.color) ?? "", x: share(r.x, 0, 1, 0.5), y: share(r.y, 0, 1, 0.5), size: share(r.size, 0.04, 0.6, 0.15) };
}

// Whether the style draws the plain code (black on white, square, nothing round it)
export function isPlain(style: QrStyle): boolean
{
	return (Object.keys(PLAIN) as (keyof QrStyle)[]).every(key =>
		key === "stickers" ? style.stickers.length === 0 : style[key] === PLAIN[key]
			|| ["font", "bold", "italic", "textPercent", "kindIcon"].includes(key));    // these change only a text
}

export interface Box
{
	x: number;
	y: number;
	w: number;
	h: number;
}

// A filled shape: a box with each corner's radius (top left, top right, bottom right, bottom left), or an ellipse
export interface Blob
{
	box: Box;
	radii?: [number, number, number, number];
	ellipse?: boolean;
}

// The parts of a styled code in pixels
export interface Layout
{
	scale: number;
	whole: Box;
	frame: Box;
	border: number;
	code: Box;    // the code with its quiet zone
	caption: Box | null;
	top: Box | null;
	logo: Box | null;
	logoModules: number;
	span: number;    // the code's own width in modules
	keep: Box;    // no decoration here: the code and two modules of its quiet zone
}

// The texts drawn with a code: above, below, and the kind's icon key beside the one below
export interface Words
{
	top: string | null;
	bottom: string | null;
	icon: string | null;
}

const CAPTION_BAND = 5;    // modules for a caption (one of them in the quiet zone)

// A QR code (not a barcode, not a Micro QR read): it has three finder squares and takes a logo
export function isQr(code: QrCode): boolean
{
	const side = code.modules.length;
	return !code.format && side >= 21 && (side - 17) % 4 === 0 && code.modules[0]?.length === side;
}

// A text's lines, two at most
export function lines(text: string): string[]
{
	return text.replace(/\r\n?/g, "\n").split("\n").slice(0, 2);
}

// A text's band in modules, one of them in the quiet zone: 5 a line at Auto (two lines 9), else from the letters' height
function band(text: string | null, style: QrStyle, span: number): number
{
	if (!text)
		return 0;
	const count = lines(text).length;
	if (style.textPercent === 0)
		return count === 1 ? CAPTION_BAND : 4 * count + 1;
	return Math.ceil(span * style.textPercent / 100 * 1.35 * count) + 2;
}

export function layout(code: QrCode, style: QrStyle, words: Words | null, scale: number): Layout
{
	const border = style.frame === "none" ? 0 : style.frame === "thick" ? 2 : 1;
	const margin = style.frame === "none" ? style.space - 2 : style.space;
	const { width: across, height: down } = frame(code);
	const span = code.modules[0]?.length ?? 0;
	const bottomBand = band(words?.bottom ?? null, style, span), topBand = band(words?.top ?? null, style, span);
	const below = Math.max(0, bottomBand - 1), above = Math.max(0, topBand - 1);
	const width = across + 2 * (border + margin), height = down + 2 * (border + margin) + below + above;
	const whole = { x: 0, y: 0, w: width * scale, h: height * scale };
	const frameBox = { x: margin * scale, y: margin * scale, w: (across + 2 * border) * scale, h: (down + 2 * border + below + above) * scale };
	const codeBox = { x: frameBox.x + border * scale, y: frameBox.y + (border + above) * scale, w: across * scale, h: down * scale };
	const captionBox = bottomBand === 0 ? null
		: { x: codeBox.x + scale, y: codeBox.y + codeBox.h - scale, w: codeBox.w - 2 * scale, h: bottomBand * scale };
	const topBox = topBand === 0 ? null
		: { x: codeBox.x + scale, y: codeBox.y - (topBand - 1) * scale, w: codeBox.w - 2 * scale, h: topBand * scale };
	const { qx, qy } = frame(code);
	const keepX = Math.max(0, qx - 2), keepY = Math.max(0, qy - 2);
	const keep = { x: codeBox.x + keepX * scale, y: codeBox.y + keepY * scale, w: codeBox.w - 2 * keepX * scale, h: codeBox.h - 2 * keepY * scale };
	//==================================================================
	//  The logo: a share of the code's width, odd so it sits on the middle module, one module clear round it
	//==================================================================
	let logo: Box | null = null, logoModules = 0;
	if (style.logo && isQr(code))
	{
		logoModules = Math.max(3, Math.round(span * style.logoPercent / 100));
		logoModules += logoModules % 2 === span % 2 ? 0 : 1;
		const first = (across - logoModules) / 2;
		logo = { x: codeBox.x + first * scale, y: codeBox.y + first * scale, w: logoModules * scale, h: logoModules * scale };
	}
	return { scale, whole, frame: frameBox, border: border * scale, code: codeBox, caption: captionBox, top: topBox, logo, logoModules, span, keep };
}

// Where a styled code is drawn
export interface Canvas
{
	fill(color: string, shape: Blob, hole?: Blob): void;
	picture(image: CanvasImageSource & { width: number; height: number }, url: string, box: Box): void;
	text(color: string, box: Box, text: string, font: string): void;
	measure(text: string, font: string): number;
	icon(key: string, color: string, box: Box): void;    // a one-colour icon (its text from the canvas's iconOf)
	image(url: string, box: Box): void;    // a decoration's picture, fitted in the box
}

// The top left module of each finder square, in the code's own modules
function corners(side: number): [number, number][]
{
	return [[0, 0], [side - 7, 0], [0, side - 7]];
}

function inCorner(side: number, x: number, y: number): boolean
{
	return corners(side).some(([cx, cy]) => x >= cx && x < cx + 7 && y >= cy && y < cy + 7);
}

function rounded(box: Box, r: number): Blob
{
	return { box, radii: [r, r, r, r] };
}

function inflate(box: Box, by: number): Box
{
	return { x: box.x - by, y: box.y - by, w: box.w + 2 * by, h: box.h + 2 * by };
}

export interface Logo
{
	image: CanvasImageSource & { width: number; height: number };
	url: string;
}

export function draw(canvas: Canvas, code: QrCode, style: QrStyle, logo: Logo | null, words: Words | null, at: Layout)
{
	const s = at.scale;
	const qr = isQr(code);
	const { qx, qy } = frame(code);
	//==================================================================
	//  BLOCK 1 — Ground : outside, the frame and its border
	//==================================================================
	if (style.frame === "none")
		canvas.fill(style.background, { box: at.whole });
	else
	{
		canvas.fill(style.outside, { box: at.whole });
		const radius = style.frame === "line" ? 0 : 3 * s;
		const outer = rounded(at.frame, radius);
		canvas.fill(style.background, outer);
		canvas.fill(style.frameColor, outer, rounded(inflate(at.frame, -at.border), Math.max(0, radius - at.border)));
	}
	// end BLOCK 1

	//==================================================================
	//  BLOCK 2 — Dots : every dark module but the corners' and the logo's
	//==================================================================
	const rows = code.modules.length, side = code.modules[0]?.length ?? 0;
	const clearFrom = (side - at.logoModules) / 2 - 1, clearTo = clearFrom + at.logoModules + 2;
	const dark = (x: number, y: number) => x >= 0 && y >= 0 && x < side && y < rows && code.modules[y][x]
		&& !(qr && inCorner(side, x, y))
		&& !(at.logoModules > 0 && x >= clearFrom && x < clearTo && y >= clearFrom && y < clearTo);
	const shape = qr ? style.dots : "square";    // a barcode's bars stay square
	for (let y = 0; y < rows; y++)
	{
		for (let x = 0; x < side; x++)
		{
			if (!dark(x, y))
				continue;
			const box = { x: at.code.x + (x + qx) * s, y: at.code.y + (y + qy) * s, w: s, h: s };
			if (shape === "circle")
				canvas.fill(style.dotColor, { box: inflate(box, -s * 0.05), ellipse: true });
			else if (shape === "rounded")
			{
				const r = s / 2;
				const up = dark(x, y - 1), down = dark(x, y + 1), left = dark(x - 1, y), right = dark(x + 1, y);
				canvas.fill(style.dotColor, { box, radii: [up || left ? 0 : r, up || right ? 0 : r, down || right ? 0 : r, down || left ? 0 : r] });
			}
			else
			{
				let run = 1;    // a row's dark run in one rectangle
				while (dark(x + run, y))
					run++;
				canvas.fill(style.dotColor, { box: { ...box, w: run * s } });
				x += run - 1;
			}
		}
	}
	// end BLOCK 2

	//==================================================================
	//  BLOCK 3 — Corners : the three finder squares, a ring and its centre
	//==================================================================
	for (const [mx, my] of qr ? corners(side) : [])
	{
		const ring = { x: at.code.x + (mx + qx) * s, y: at.code.y + (my + qy) * s, w: 7 * s, h: 7 * s };
		const hole = inflate(ring, -s), middle = inflate(ring, -2 * s);
		if (style.corners === "circle")
		{
			canvas.fill(style.cornerColor, { box: ring, ellipse: true }, { box: hole, ellipse: true });
			canvas.fill(style.cornerColor, { box: middle, ellipse: true });
		}
		else if (style.corners === "rounded")
		{
			canvas.fill(style.cornerColor, rounded(ring, 2.2 * s), rounded(hole, 1.4 * s));
			canvas.fill(style.cornerColor, rounded(middle, s));
		}
		else
		{
			canvas.fill(style.cornerColor, { box: ring }, { box: hole });
			canvas.fill(style.cornerColor, { box: middle });
		}
	}
	// end BLOCK 3

	//==================================================================
	//  BLOCK 4 — Logo and caption
	//==================================================================
	if (logo && at.logo)
	{
		canvas.fill(style.background, rounded(inflate(at.logo, s * 0.5), s));
		const ratio = Math.min(at.logo.w / logo.image.width, at.logo.h / logo.image.height);
		const w = logo.image.width * ratio, h = logo.image.height * ratio;
		canvas.picture(logo.image, logo.url, { x: at.logo.x + (at.logo.w - w) / 2, y: at.logo.y + (at.logo.h - h) / 2, w, h });
	}
	if (words?.top && at.top)
		writeWords(canvas, style, words.top, at.top, at.span * s, null);
	if (words?.bottom && at.caption)
		writeWords(canvas, style, words.bottom, at.caption, at.span * s, style.kindIcon ? words.icon : null);
	// end BLOCK 4

	//==================================================================
	//  BLOCK 5 — Decorations : icons and pictures, the last on top
	//==================================================================
	for (const sticker of style.stickers)
	{
		const box = stickerBox(sticker, at);
		if (sticker.icon)
			canvas.icon(sticker.icon, sticker.color || style.frameColor, box);
		else if (sticker.image)
			canvas.image(sticker.image, box);
	}
	// end BLOCK 5
}

// A text in its band, a line at a time; the kind's icon before the first line
function writeWords(canvas: Canvas, style: QrStyle, text: string, box: Box, codeWidth: number, icon: string | null)
{
	const all = lines(text);
	const lineHeight = box.h / all.length;
	const font = fontFor(canvas, style, all, box.w, lineHeight, codeWidth, icon !== null);
	const size = Number(/([\d.]+)px/.exec(font)?.[1] ?? 10);
	all.forEach((line, i) =>
	{
		let row = { x: box.x, y: box.y + i * lineHeight, w: box.w, h: lineHeight };
		if (i === 0 && icon)
		{
			const side = size * 1.1, width = canvas.measure(line, font);
			const left = row.x + (row.w - (side * 1.3 + width)) / 2;
			canvas.icon("fill/" + icon, style.textColor, { x: left, y: row.y + (row.h - side) / 2, w: side, h: side });
			row = { x: left + side * 1.3, y: row.y, w: width, h: row.h };
		}
		if (line)
			canvas.text(style.textColor, row, line, font);
	});
}

// A decoration's box in pixels
export function stickerBox(sticker: Sticker, at: Layout): Box
{
	const size = sticker.size * at.span * at.scale;
	return { x: at.whole.x + sticker.x * at.whole.w - size / 2, y: at.whole.y + sticker.y * at.whole.h - size / 2, w: size, h: size };
}

// The topmost decoration at a point, or -1
export function stickerAt(style: QrStyle, at: Layout, px: number, py: number): number
{
	for (let i = style.stickers.length - 1; i >= 0; i--)
	{
		const b = stickerBox(style.stickers[i], at);
		if (px >= b.x && py >= b.y && px < b.x + b.w && py < b.y + b.h)
			return i;
	}
	return -1;
}

// A decoration moved to centre on a point: inside the picture and off the code (out past its nearest side)
export function place(sticker: Sticker, at: Layout, cx: number, cy: number): Sticker
{
	const whole = at.whole, size = sticker.size * at.span * at.scale, half = size / 2;
	let x = Math.min(Math.max(cx, whole.x + half), Math.max(whole.x + half, whole.x + whole.w - half));
	let y = Math.min(Math.max(cy, whole.y + half), Math.max(whole.y + half, whole.y + whole.h - half));
	const k = at.keep;
	if (x + half > k.x && x - half < k.x + k.w && y + half > k.y && y - half < k.y + k.h)
	{
		const ways: [number, number][] = [[k.x - half, y], [k.x + k.w + half, y], [x, k.y - half], [x, k.y + k.h + half]];
		const fits = ways.filter(([wx, wy]) => wx - half >= whole.x - 0.5 && wx + half <= whole.x + whole.w + 0.5
			&& wy - half >= whole.y - 0.5 && wy + half <= whole.y + whole.h + 0.5)
			.sort((a, b) => Math.abs(a[0] - x) + Math.abs(a[1] - y) - (Math.abs(b[0] - x) + Math.abs(b[1] - y)));
		if (fits.length > 0)
			[x, y] = fits[0];
	}
	return { ...sticker, x: (x - whole.x) / whole.w, y: (y - whole.y) / whole.h };
}

const THAI = `"Leelawadee UI", "Noto Sans Thai", "Sarabun", "Thonburi"`;
const FAMILIES: Record<string, string> = {
	"": `system-ui, "Segoe UI", ${THAI}, sans-serif`,
	sans: `"Segoe UI", Roboto, Arial, ${THAI}, sans-serif`,
	serif: `Georgia, "Times New Roman", "Noto Serif Thai", ${THAI}, serif`,
	mono: `Consolas, "Roboto Mono", Menlo, ${THAI}, monospace`,
	round: `"Arial Rounded MT Bold", "Nunito", "Varela Round", ${THAI}, sans-serif`,
};

// The font for a text: the style's family, bold and italic; at Auto the largest, up to 60% of a line's
// height, that fits every line in the width; a set size shrinks only when a line would not fit
function fontFor(canvas: Canvas, style: QrStyle, all: string[], width: number, lineHeight: number, codeWidth: number, icon: boolean): string
{
	const family = FAMILIES[style.font] ?? FAMILIES[""];
	let size = Math.max(4, style.textPercent === 0 ? lineHeight * 0.6 : codeWidth * style.textPercent / 100);
	for (;;)
	{
		const font = `${style.italic ? "italic " : ""}${style.bold ? "bold " : ""}${size.toFixed(1)}px ${family}`;
		const extra = icon ? size * 1.4 : 0;
		if (all.every(line => canvas.measure(line, font) + extra <= width) || size <= 4)
			return font;
		size = Math.max(4, size * 0.9);
	}
}

// What part of the picture a point (in its pixels) is on, for a tap that picks the part to colour
export function partAt(code: QrCode, style: QrStyle, at: Layout, px: number, py: number): Part | null
{
	const inside = (b: Box | null) => b !== null && px >= b.x && py >= b.y && px < b.x + b.w && py < b.y + b.h;
	if (!inside(at.whole))
		return null;
	if (stickerAt(style, at, px, py) >= 0)
		return "sticker";
	if (inside(at.top))
		return "text";
	if (style.frame !== "none" && !inside(at.frame))
		return "outside";
	if (inside(at.caption))
		return "text";
	if (style.frame !== "none" && !inside(inflate(at.frame, -at.border)))
		return "frame";
	if (!inside(at.code))
		return "background";
	const { qx, qy } = frame(code);
	const x = Math.floor((px - at.code.x) / at.scale) - qx, y = Math.floor((py - at.code.y) / at.scale) - qy;
	const side = code.modules[0]?.length ?? 0;
	if (y < 0 || x < 0 || y >= code.modules.length || x >= side)
		return "background";
	if (isQr(code) && inCorner(side, x, y))
		return "corner";
	return code.modules[y][x] ? "dot" : "background";
}

// A word on colours a scanner may not read: light dots on a darker ground, or too little contrast
export function colourWarning(style: QrStyle): string | null
{
	const dot = luminance(style.dotColor), ground = luminance(style.background), corner = luminance(style.cornerColor);
	if (dot > ground || corner > ground)
		return "light dots on a darker ground: some scanners cannot read it";
	const ratio = (ground + 0.05) / (Math.max(dot, corner) + 0.05);
	return ratio < 3 ? `low contrast (${ratio.toFixed(1)}:1): some scanners cannot read it` : null;
}

function luminance(color: string): number
{
	const channel = (at: number) =>
	{
		const c = parseInt(color.slice(at, at + 2), 16) / 255;
		return c <= 0.03928 ? c / 12.92 : Math.pow((c + 0.055) / 1.055, 2.4);
	};
	return 0.2126 * channel(1) + 0.7152 * channel(3) + 0.0722 * channel(5);
}

//==================================================================
//  Canvases: the screen and PNG (2D context), SVG text
//==================================================================
function trace(g: CanvasRenderingContext2D, shape: Blob)
{
	const { x, y, w, h } = shape.box;
	if (shape.ellipse)
	{
		g.moveTo(x + w, y + h / 2);
		g.ellipse(x + w / 2, y + h / 2, w / 2, h / 2, 0, 0, Math.PI * 2);
		return;
	}
	const [tl, tr, br, bl] = shape.radii ?? [0, 0, 0, 0];
	g.moveTo(x + tl, y);
	g.lineTo(x + w - tr, y);
	if (tr > 0)
		g.arcTo(x + w, y, x + w, y + tr, tr);
	g.lineTo(x + w, y + h - br);
	if (br > 0)
		g.arcTo(x + w, y + h, x + w - br, y + h, br);
	g.lineTo(x + bl, y + h);
	if (bl > 0)
		g.arcTo(x, y + h, x, y + h - bl, bl);
	g.lineTo(x, y + tl);
	if (tl > 0)
		g.arcTo(x, y, x + tl, y, tl);
	g.closePath();
}

// Decoded pictures for a 2D canvas, by "colour|icon key" or a data URL; made by pictures() before drawing
export type Pictures = Map<string, HTMLImageElement>;

// The pictures a styled code needs (its icons in their colours, its decorations' pictures), decoded
export async function pictures(style: QrStyle, words: Words | null, iconOf: (key: string) => string | null, have: Pictures): Promise<Pictures>
{
	const wants: [string, string][] = [];    // [cache key, SVG text or data URL]
	const icon = (key: string, color: string) =>
	{
		const svg = iconOf(key);
		if (svg)
			wants.push([`${color}|${key}`, "data:image/svg+xml;charset=utf-8," + encodeURIComponent(tinted(svg, color))]);
	};
	if (style.kindIcon && words?.bottom && words.icon)
		icon("fill/" + words.icon, style.textColor);
	for (const sticker of style.stickers)
	{
		if (sticker.icon)
			icon(sticker.icon, sticker.color || style.frameColor);
		else if (sticker.image)
			wants.push([sticker.image, sticker.image]);
	}
	const next: Pictures = new Map();
	await Promise.all(wants.map(async ([key, url]) =>
	{
		const known = have.get(key);
		if (known)
		{
			next.set(key, known);
			return;
		}
		const image = new Image();
		image.src = url;
		try
		{
			await image.decode();
			next.set(key, image);
		}
		catch
		{
			// a picture that cannot be decoded is left out
		}
	}));
	return next;
}

// An icon's SVG text in one colour (Phosphor draws in currentColor)
export function tinted(svg: string, color: string): string
{
	return svg.replace(/currentColor/g, color);
}

function fitted(width: number, height: number, box: Box): Box
{
	const ratio = Math.min(box.w / width, box.h / height);
	const w = width * ratio, h = height * ratio;
	return { x: box.x + (box.w - w) / 2, y: box.y + (box.h - h) / 2, w, h };
}

export function canvas2d(g: CanvasRenderingContext2D, ready: Pictures = new Map()): Canvas
{
	return {
		icon(key, color, box)
		{
			const image = ready.get(`${color}|${key}`);
			if (image)
				g.drawImage(image, box.x, box.y, box.w, box.h);
		},
		image(url, box)
		{
			const image = ready.get(url);
			if (!image)
				return;
			const f = fitted(image.naturalWidth || image.width, image.naturalHeight || image.height, box);
			g.drawImage(image, f.x, f.y, f.w, f.h);
		},
		fill(color, shape, hole)
		{
			g.fillStyle = color;
			g.beginPath();
			trace(g, shape);
			if (hole)
				trace(g, hole);
			g.fill("evenodd");
		},
		picture(image, _url, box)
		{
			g.imageSmoothingQuality = "high";
			g.drawImage(image, box.x, box.y, box.w, box.h);
		},
		text(color, box, text, font)
		{
			g.fillStyle = color;
			g.font = font;
			g.textAlign = "center";
			g.textBaseline = "middle";
			g.fillText(text, box.x + box.w / 2, box.y + box.h / 2);
		},
		measure(text, font)
		{
			g.font = font;
			return g.measureText(text).width;
		},
	};
}

const n = (value: number) => String(Math.round(value * 100) / 100);

function pathOf(shape: Blob): string
{
	const { x, y, w, h } = shape.box;
	if (shape.ellipse)
	{
		const rx = w / 2, ry = h / 2;
		return `M${n(x)} ${n(y + ry)}a${n(rx)} ${n(ry)} 0 1 0 ${n(w)} 0a${n(rx)} ${n(ry)} 0 1 0 ${n(-w)} 0z`;
	}
	const [tl, tr, br, bl] = shape.radii ?? [0, 0, 0, 0];
	let d = `M${n(x + tl)} ${n(y)}H${n(x + w - tr)}`;
	if (tr > 0)
		d += `A${n(tr)} ${n(tr)} 0 0 1 ${n(x + w)} ${n(y + tr)}`;
	d += `V${n(y + h - br)}`;
	if (br > 0)
		d += `A${n(br)} ${n(br)} 0 0 1 ${n(x + w - br)} ${n(y + h)}`;
	d += `H${n(x + bl)}`;
	if (bl > 0)
		d += `A${n(bl)} ${n(bl)} 0 0 1 ${n(x)} ${n(y + h - bl)}`;
	d += `V${n(y + tl)}`;
	if (tl > 0)
		d += `A${n(tl)} ${n(tl)} 0 0 1 ${n(x + tl)} ${n(y)}`;
	return d + "z";
}

const escape = (text: string) => text.replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;").replace(/"/g, "&quot;");

// SVG text, one path a run of fills in one colour so the layers keep their order; measure: a 2D context's;
// sizes: a decoration picture's own size by its data URL (to fit it as on screen)
export function svgCanvas(measure: (text: string, font: string) => number, iconOf: (key: string) => string | null = () => null,
	sizes: (url: string) => [number, number] | null = () => null): Canvas & { document(at: Layout): string }
{
	let body = "", path = "", color = "";
	const flush = () =>
	{
		if (path)
			body += `<path fill="${color}" fill-rule="evenodd" d="${path}"/>\n`;
		path = "";
		color = "";
	};
	return {
		fill(fill, shape, hole)
		{
			if (fill !== color)
			{
				flush();
				color = fill;
			}
			path += pathOf(shape) + (hole ? pathOf(hole) : "");
		},
		picture(_image, url, box)
		{
			flush();
			body += `<image x="${n(box.x)}" y="${n(box.y)}" width="${n(box.w)}" height="${n(box.h)}" href="${url}"/>\n`;
		},
		text(fill, box, text, font)
		{
			flush();
			const size = /([\d.]+)px/.exec(font)?.[1] ?? "10";
			const family = font.slice(font.indexOf("px ") + 3);
			body += `<text x="${n(box.x + box.w / 2)}" y="${n(box.y + box.h / 2)}" text-anchor="middle" dominant-baseline="central" `
				+ `font-family="${escape(family)}"${font.includes("bold ") ? ` font-weight="bold"` : ""}${font.startsWith("italic ") ? ` font-style="italic"` : ""} `
				+ `font-size="${size}" fill="${fill}">${escape(text)}</text>\n`;
		},
		measure,
		icon(key, fill, box)
		{
			const svg = iconOf(key);
			if (!svg)
				return;
			flush();
			const view = /viewBox="([^"]+)"/.exec(svg)?.[1] ?? "0 0 256 256";
			const inner = tinted(svg, fill).replace(/^[\s\S]*?<svg[^>]*>/, "").replace(/<\/svg>\s*$/, "");
			body += `<svg x="${n(box.x)}" y="${n(box.y)}" width="${n(box.w)}" height="${n(box.h)}" viewBox="${view}" fill="${fill}">${inner}</svg>\n`;
		},
		image(url, box)
		{
			flush();
			const size = sizes(url);
			const f = size ? fitted(size[0], size[1], box) : box;
			body += `<image x="${n(f.x)}" y="${n(f.y)}" width="${n(f.w)}" height="${n(f.h)}" href="${url}"/>\n`;
		},
		document(at)
		{
			flush();
			const { w, h } = at.whole;
			return `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ${n(w)} ${n(h)}" width="${n(w)}" height="${n(h)}">\n${body}</svg>\n`;
		},
	};
}

//==================================================================
//  Kept between visits; the caption from what the code holds
//==================================================================
const KEY = "softcalc-qr-style";

export function loadStyle(): QrStyle
{
	try
	{
		return checked(JSON.parse(localStorage.getItem(KEY) ?? "{}"));
	}
	catch
	{
		return { ...PLAIN };
	}
}

// false when storage refused it (full: a large logo); the style lasts until the view closes
export function saveStyle(style: QrStyle): boolean
{
	try
	{
		localStorage.setItem(KEY, JSON.stringify(style));
		return true;
	}
	catch
	{
		return false;
	}
}

// The caption from what a code holds (the desktop's FromCode): a Wi-Fi network's name, PromptPay's
// payee and amount, a link's host, a short form of the rest; a barcode's text as a reader gives it
export function captionOf(text: string, found: QrFound, reads: string | null): string | null
{
	if (!text)
		return null;
	let caption: string;
	if (found.formatName && found.formatName !== "QR")
		caption = reads ?? text;
	else if (found.kind === "Wifi" && found.network)
		caption = "Wi-Fi: " + found.network;
	else if (found.kind === "Payment" && promptpay.read(text))
	{
		const pay = promptpay.read(text)!;
		caption = "PromptPay " + promptpay.shown(pay)
			+ (pay.amount !== null ? `  ${pay.amount.toLocaleString("en-US", { minimumFractionDigits: 2, maximumFractionDigits: 2 })} THB` : "");
	}
	else if (found.kind === "Link" && URL.canParse(text))
		caption = new URL(text).host;
	else if (["Phone", "Email", "Sms", "Contact", "Event", "Place"].includes(found.kind))
		caption = brief(text) ?? text.replace(/\r?\n/g, " ");
	else
		caption = text.replace(/\r?\n/g, " ");
	return caption.length > 48 ? caption.slice(0, 47) + "…" : caption;
}

// The icon for a code's kind (the desktop's QrIconSet.ForKind), or null
export function kindIcon(kind: QrKind): string | null
{
	const names: Partial<Record<QrKind, string>> = {
		Link: "web", Wifi: "wifi", Email: "mail", Phone: "phone", Sms: "sms", Contact: "contact", Event: "calendar",
		Place: "place", Payment: "card",
	};
	return names[kind] ?? null;
}
