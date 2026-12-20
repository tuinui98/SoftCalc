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

import { frame, type QrCode } from "./code";
import { brief, type QrFound } from "./kind";
import * as promptpay from "./promptpay";

export const SHAPES = ["square", "rounded", "circle"] as const;
export const FRAMES = ["none", "line", "rounded", "thick"] as const;
export type Shape = (typeof SHAPES)[number];
export type FrameKind = (typeof FRAMES)[number];
export type Part = "dot" | "corner" | "background" | "frame" | "outside" | "text";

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
	caption: string;    // the text below the code
	captionFromCode: boolean;
	space: number;    // modules round the frame, 2-10
}

export const PLAIN: QrStyle = {
	dots: "square", corners: "square", dotColor: "#000000", cornerColor: "#000000", background: "#FFFFFF",
	frameColor: "#000000", outside: "#FFFFFF", textColor: "#000000", logo: "", logoPercent: 20, frame: "none",
	caption: "", captionFromCode: false, space: 2,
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
		space: num(r.space, 2, 10, PLAIN.space),
	};
}

// Whether the style draws the plain code (black on white, square, nothing round it)
export function isPlain(style: QrStyle): boolean
{
	return (Object.keys(PLAIN) as (keyof QrStyle)[]).every(key => style[key] === PLAIN[key]);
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
	logo: Box | null;
	logoModules: number;
	span: number;    // the code's own width in modules
}

const CAPTION_BAND = 5;    // modules for a caption (one of them in the quiet zone)

// A QR code (not a barcode, not a Micro QR read): it has three finder squares and takes a logo
export function isQr(code: QrCode): boolean
{
	const side = code.modules.length;
	return !code.format && side >= 21 && (side - 17) % 4 === 0 && code.modules[0]?.length === side;
}

export function layout(code: QrCode, style: QrStyle, caption: string | null, scale: number): Layout
{
	const border = style.frame === "none" ? 0 : style.frame === "thick" ? 2 : 1;
	const margin = style.frame === "none" ? style.space - 2 : style.space;
	const { width: across, height: down } = frame(code);
	const span = code.modules[0]?.length ?? 0;
	const bottomBand = caption ? CAPTION_BAND : 0;
	const band = Math.max(0, bottomBand - 1);
	const width = across + 2 * (border + margin), height = down + 2 * (border + margin) + band;
	const whole = { x: 0, y: 0, w: width * scale, h: height * scale };
	const frameBox = { x: margin * scale, y: margin * scale, w: (across + 2 * border) * scale, h: (down + 2 * border + band) * scale };
	const codeBox = { x: frameBox.x + border * scale, y: frameBox.y + border * scale, w: across * scale, h: down * scale };
	const captionBox = bottomBand === 0 ? null
		: { x: codeBox.x + scale, y: codeBox.y + codeBox.h - scale, w: codeBox.w - 2 * scale, h: bottomBand * scale };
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
	return { scale, whole, frame: frameBox, border: border * scale, code: codeBox, caption: captionBox, logo, logoModules, span };
}

// Where a styled code is drawn
export interface Canvas
{
	fill(color: string, shape: Blob, hole?: Blob): void;
	picture(image: CanvasImageSource & { width: number; height: number }, url: string, box: Box): void;
	text(color: string, box: Box, text: string, font: string): void;
	measure(text: string, font: string): number;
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

export function draw(canvas: Canvas, code: QrCode, style: QrStyle, logo: Logo | null, caption: string | null, at: Layout)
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
	if (caption && at.caption)
	{
		const font = fontFor(canvas, caption, at.caption);
		canvas.text(style.textColor, at.caption, caption, font);
	}
	// end BLOCK 4
}

const FAMILY = `system-ui, "Segoe UI", "Leelawadee UI", "Noto Sans Thai", sans-serif`;

// Bold, the largest up to 60% of the band's height that fits the band's width
function fontFor(canvas: Canvas, text: string, band: Box): string
{
	let size = Math.max(4, band.h * 0.6);
	for (;;)
	{
		const font = `bold ${size.toFixed(1)}px ${FAMILY}`;
		if (canvas.measure(text, font) <= band.w || size <= 4)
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

export function canvas2d(g: CanvasRenderingContext2D): Canvas
{
	return {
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

// SVG text, one path a run of fills in one colour so the layers keep their order; measure: a 2D context's
export function svgCanvas(measure: (text: string, font: string) => number): Canvas & { document(at: Layout): string }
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
			body += `<text x="${n(box.x + box.w / 2)}" y="${n(box.y + box.h / 2)}" text-anchor="middle" dominant-baseline="central" `
				+ `font-family="${escape(FAMILY)}" font-weight="bold" font-size="${size}" fill="${fill}">${escape(text)}</text>\n`;
		},
		measure,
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
