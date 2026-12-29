// code.ts - QR codes made and codes read with zxing-wasm (owner 2026-12-16: web QR plan, zxing-wasm)
//
// zxing-wasm (MIT; zxing-cpp built to WebAssembly) makes and reads every
// kind the desktop does, as the desktop's ZXing.Net. Its .wasm comes with
// the app (no CDN) and loads the first time a code is made or read. As on
// the desktop (QrCode.cs): level Auto is M, else L; every mask is made at
// the same version and level and scored by the four penalty rules (ZXing's
// MaskUtil: N1 runs of 5+, N2 2x2 blocks, N3 finder-like runs, N4 dark away
// from 50%), each scaled by the user's weight over the standard's (3, 3,
// 40, 10); Auto takes the lowest total, the lowest mask on a tie.
// One difference: zxing-wasm cannot write UTF-8 without an ECI mark, so a
// text past ASCII (Thai) carries one (readers take it); the desktop writes
// none. zxing-wasm may also mix modes (letters and digits apart from
// bytes) where ZXing.Net writes all as bytes: then a code can be a version
// smaller. Otherwise ASCII texts give the desktop's very modules
// (data/qr-cases.json).

import type { ReadResult } from "zxing-wasm/full";
import wasmUrl from "zxing-wasm/full/zxing_full.wasm?url";
import { gridPart, readGrid } from "./grid";
import { kindOf, type AsRead, type QrFound } from "./kind";

export const QUIET = 4;    // white modules around a QR code
export const MAX_BYTES = 2953;    // version 40, level L, byte mode
export const STANDARD_WEIGHTS = [3, 3, 40, 10];

export interface QrOptions
{
	level: string | null;    // L, M, Q, H; null for Auto (M, else L)
	mask: number | null;    // 0-7; null for Auto
	version: number | null;    // 1-40; null for the smallest that holds the text
	weights: number[];
}

export const AUTO: QrOptions = { level: null, mask: null, version: null, weights: STANDARD_WEIGHTS };

export interface MaskScore
{
	mask: number;
	n1: number;
	n2: number;
	n3: number;
	n4: number;
	dark: number;    // percent
	total: number;
}

// A code made: its modules without the quiet zone (true dark, rows of columns), level, version, mask
// and bytes; a barcode (barcode.ts) also its kind, its quiet zone each way and what a reader gives back
export interface QrCode
{
	modules: boolean[][];
	level: string;
	version: number;
	mask: number;
	bytes: number;
	format?: string;    // a barcode's kind (EAN_13); none for QR
	quietX?: number;    // white modules left and right; QUIET when none
	quietY?: number;    // above and below
	reads?: string;    // what a reader gives back (a check digit added)
}

// The picture's size in modules, quiet zone included, and where the code starts
export function frame(code: QrCode): { width: number; height: number; qx: number; qy: number }
{
	const qx = code.quietX ?? QUIET, qy = code.quietY ?? QUIET;
	return { width: (code.modules[0]?.length ?? 0) + 2 * qx, height: code.modules.length + 2 * qy, qx, qy };
}

export interface QrMade
{
	code: QrCode | null;
	error: string | null;
	scores: MaskScore[];
	auto: number;
}

type Zxing = typeof import("zxing-wasm/full");
let zxing: Promise<Zxing> | null = null;

// The library, loaded once; wasmBinary for tests in node (no fetch of a file URL there)
export function load(wasmBinary?: ArrayBuffer): Promise<Zxing>
{
	zxing ??= import("zxing-wasm/full").then(module =>
	{
		module.prepareZXingModule({
			overrides: wasmBinary ? { wasmBinary } : { locateFile: (path: string, prefix: string) => path.endsWith(".wasm") ? wasmUrl : prefix + path },
		});
		return module;
	});
	return zxing;
}

//==================================================================
//  Making a QR code
//==================================================================
// The modules zxing-wasm makes for a text at a level, and a version and mask if given; an error when it cannot
async function modules(lib: Zxing, text: string, level: string, version: number | null, mask: number | null)
	: Promise<{ rows: boolean[][] | null; error: string | null }>
{
	const options = [`ecLevel=${level}`, ...(version !== null ? [`version=${version}`] : []), ...(mask !== null ? [`dataMask=${mask}`] : []),
		...(/^[\x00-\x7f]*$/.test(text) ? [] : ["eci=UTF8"])].join(",");
	const made = await lib.writeBarcode(text, { format: "QRCode", scale: 1, addQuietZones: false, options });
	const symbol = made.symbol;
	if (made.error || !symbol || symbol.width === 0)
		return { rows: null, error: made.error || "not made" };
	const rows: boolean[][] = [];
	for (let y = 0; y < symbol.height; y++)
	{
		const row: boolean[] = [];
		for (let x = 0; x < symbol.width; x++)
			row.push(symbol.data[y * symbol.width + x] === 0);    // 0 is black
		rows.push(row);
	}
	return { rows, error: null };
}

// The code for a text with a level, a mask and penalty weights, and every mask's score
export async function make(text: string, options: QrOptions = AUTO): Promise<QrMade>
{
	const bytes = new TextEncoder().encode(text).length;
	if (text.length === 0)
		return { code: null, error: "Nothing to put in a QR code", scores: [], auto: -1 };
	const lib = await load();
	for (const level of options.level !== null ? [options.level] : ["M", "L"])
	{
		const firstTry = await modules(lib, text, level, options.version, null);
		if (!firstTry.rows)
			continue;    // level L next, or too long
		const version = (firstTry.rows.length - 17) / 4;
		const matrices: boolean[][][] = [];
		const scores: MaskScore[] = [];
		for (let mask = 0; mask < 8; mask++)
		{
			const masked = await modules(lib, text, level, version, mask);
			if (!masked.rows)
				return { code: null, error: masked.error, scores: [], auto: -1 };
			matrices.push(masked.rows);
			scores.push(score(mask, masked.rows, options.weights));
		}
		const auto = [...scores].sort((a, b) => a.total - b.total || a.mask - b.mask)[0].mask;
		const used = options.mask !== null && options.mask >= 0 && options.mask < 8 ? options.mask : auto;
		return { code: { modules: matrices[used], level, version, mask: used, bytes }, error: null, scores, auto };
	}
	if (options.version !== null)
	{
		const smallest = await make(text, { ...options, version: null });
		if (smallest.code)
		{
			return { code: null, error: `Too long for version ${options.version} (${bytes} bytes; version ${smallest.code.version} `
				+ `or larger at level ${smallest.code.level})`, scores: [], auto: -1 };
		}
	}
	const error = options.level !== null && options.level !== "L"
		? `Too long for a QR code at level ${options.level} (${bytes} bytes; a lower level holds more)`
		: `Too long for a QR code (${bytes} of ${MAX_BYTES} bytes)`;
	return { code: null, error, scores: [], auto: -1 };
}

//==================================================================
//  Mask scores : ZXing's MaskUtil, rule for rule
//==================================================================
function score(mask: number, rows: boolean[][], weights: number[]): MaskScore
{
	const n1 = rule1(rows, true) + rule1(rows, false), n2 = rule2(rows), n3 = rule3(rows), n4 = rule4(rows);
	const cells = rows.length * rows[0].length;
	const dark = rows.reduce((sum, row) => sum + row.filter(Boolean).length, 0);
	const std = STANDARD_WEIGHTS;
	const total = n1 * weights[0] / std[0] + n2 * weights[1] / std[1] + n3 * weights[2] / std[2] + n4 * weights[3] / std[3];
	return { mask, n1, n2, n3, n4, dark: 100 * dark / cells, total: Math.round(total * 100) / 100 };
}

function rule1(rows: boolean[][], across: boolean): number
{
	let penalty = 0;
	const size = rows.length;
	for (let i = 0; i < size; i++)
	{
		let same = 0;
		let previous: boolean | null = null;
		for (let j = 0; j < size; j++)
		{
			const bit = across ? rows[i][j] : rows[j][i];
			if (bit === previous)
			{
				same++;
			}
			else
			{
				if (same >= 5)
					penalty += 3 + (same - 5);
				same = 1;
				previous = bit;
			}
		}
		if (same >= 5)
			penalty += 3 + (same - 5);
	}
	return penalty;
}

function rule2(rows: boolean[][]): number
{
	let blocks = 0;
	for (let y = 0; y < rows.length - 1; y++)
	{
		for (let x = 0; x < rows[y].length - 1; x++)
		{
			const value = rows[y][x];
			if (value === rows[y][x + 1] && value === rows[y + 1][x] && value === rows[y + 1][x + 1])
				blocks++;
		}
	}
	return 3 * blocks;
}

function rule3(rows: boolean[][]): number
{
	const size = rows.length;
	const at = (x: number, y: number) => rows[y][x];
	const whiteAcross = (y: number, from: number, to: number) =>
	{
		if (from < 0 || size < to)
			return false;
		for (let i = from; i < to; i++)
		{
			if (at(i, y))
				return false;
		}
		return true;
	};
	const whiteDown = (x: number, from: number, to: number) =>
	{
		if (from < 0 || size < to)
			return false;
		for (let i = from; i < to; i++)
		{
			if (at(x, i))
				return false;
		}
		return true;
	};
	const finder = [true, false, true, true, true, false, true];
	let count = 0;
	for (let y = 0; y < size; y++)
	{
		for (let x = 0; x < size; x++)
		{
			if (x + 6 < size && finder.every((bit, i) => at(x + i, y) === bit)
				&& (whiteAcross(y, x - 4, x) || whiteAcross(y, x + 7, x + 11)))
				count++;
			if (y + 6 < size && finder.every((bit, i) => at(x, y + i) === bit)
				&& (whiteDown(x, y - 4, y) || whiteDown(x, y + 7, y + 11)))
				count++;
		}
	}
	return 40 * count;
}

function rule4(rows: boolean[][]): number
{
	const cells = rows.length * rows[0].length;
	const dark = rows.reduce((sum, row) => sum + row.filter(Boolean).length, 0);
	return Math.floor(Math.abs(dark * 2 - cells) * 10 / cells) * 10;
}

//==================================================================
//  Reading codes
//==================================================================
// The codes in a picture (a file, a camera frame), top to bottom, left to right; light-on-dark ones too
// unless invert is false (the camera turns every other frame over: a frame with nothing costs half).
// With nothing found, a second look for a small code of thin strokes, as a handwritten one (grid.ts,
// owner 2026-12-29), unless thin is false: whether a code made here scans is asked of zxing alone
export async function read(picture: Blob | ImageData, invert = true, thin = true): Promise<QrFound[]>
{
	const lib = await load();
	const options = { tryHarder: true, tryInvert: true, tryRotate: true, maxNumberOfSymbols: 32 };
	let results = (await lib.readBarcodes(picture, options)).filter((r: ReadResult) => r.isValid && r.text !== "");
	// tryInvert misses light-on-dark barcodes (an EAN-13, white on black: owner 2026-12-17);
	// with nothing found, the pixels turned over once more
	if (results.length === 0 && invert)
	{
		const turned = await inverted(picture);
		if (turned)
			results = (await lib.readBarcodes(turned, options)).filter((r: ReadResult) => r.isValid && r.text !== "");
	}
	if (results.length === 0 && thin)
	{
		const pixels = await pixelsOf(picture);
		const part = pixels ? gridPart(pixels) : 1;
		let modules = pixels && readGrid(pixels, part);
		// a file may hold the code small in a large photo
		if (pixels && !modules && picture instanceof Blob && part > 1)
			modules = readGrid(pixels, part >> 1);
		if (modules)
			results = (await lib.readBarcodes(drawn(modules), options)).filter((r: ReadResult) => r.isValid && r.text !== "");
	}
	return results
		.sort(readingOrder)
		.map((r: ReadResult) => ({ ...kindOf(r.text, r.format), ...asRead(r) }))
		.filter((f: QrFound, i: number, all: QrFound[]) => all.findIndex(g => g.text === f.text && g.formatName === f.formatName) === i);
}

// The code's own modules and settings as zxing read them (its symbol, 0 dark, and extra:
// {"DataMask":2,"Version":"3","ECLevel":"Q"}); nothing where it gives no symbol (PDF417, 1D)
function asRead(r: ReadResult): { asRead?: AsRead }
{
	const symbol = r.symbol;
	if (!symbol || symbol.width === 0 || symbol.height === 0)
		return {};
	const modules: boolean[][] = [];
	for (let y = 0; y < symbol.height; y++)
	{
		const row: boolean[] = [];
		for (let x = 0; x < symbol.width; x++)
			row.push(symbol.data[y * symbol.width + x] === 0);
		modules.push(row);
	}
	let extra: { DataMask?: number; Version?: string; ECLevel?: string } = {};
	try
	{
		extra = r.extra ? JSON.parse(r.extra) : {};
	}
	catch
	{
		extra = {};
	}
	const version = Number(extra.Version);
	return { asRead: {
		modules,
		version: Number.isInteger(version) && version > 0 ? version : null,
		level: extra.ECLevel && /^[LMQH]$/.test(extra.ECLevel) ? extra.ECLevel : null,
		mask: typeof extra.DataMask === "number" ? extra.DataMask : null,
	} };
}

// The picture's pixels; null where pictures cannot be drawn (tests in node)
async function pixelsOf(picture: Blob | ImageData): Promise<ImageData | null>
{
	if (!(picture instanceof Blob))
		return picture;
	if (typeof createImageBitmap !== "function" || typeof OffscreenCanvas !== "function")
		return null;
	const bitmap = await createImageBitmap(picture);
	const { width, height } = bitmap;    // a closed bitmap is 0 x 0
	const g = new OffscreenCanvas(width, height).getContext("2d");
	if (!g)
		return null;
	g.drawImage(bitmap, 0, 0);
	bitmap.close();
	return g.getImageData(0, 0, width, height);
}

// Modules as a clean picture for zxing
function drawn(modules: boolean[][]): ImageData
{
	const scale = 8, edge = 4, side = (modules.length + 2 * edge) * scale;
	const data = new Uint8ClampedArray(side * side * 4).fill(255);
	for (let y = 0; y < side; y++)
		for (let x = 0; x < side; x++)
			if (modules[Math.floor(y / scale) - edge]?.[Math.floor(x / scale) - edge])
				data.fill(0, (y * side + x) * 4, (y * side + x) * 4 + 3);
	return { data, width: side, height: side, colorSpace: "srgb" } as ImageData;
}

// The picture with light and dark swapped; null as pixelsOf
async function inverted(picture: Blob | ImageData): Promise<ImageData | null>
{
	const found = await pixelsOf(picture);
	if (!found)
		return null;
	const pixels = picture instanceof Blob ? found : new ImageData(new Uint8ClampedArray(found.data), found.width, found.height);
	const d = pixels.data;
	for (let i = 0; i < d.length; i += 4)
	{
		d[i] = 255 - d[i];
		d[i + 1] = 255 - d[i + 1];
		d[i + 2] = 255 - d[i + 2];
	}
	return pixels;
}

// Top to bottom, left to right: codes whose tops are within half a code's height of each other
// are one row (a reader puts the same row's tops a few pixels apart: owner 2026-12-17)
function readingOrder(a: ReadResult, b: ReadResult): number
{
	const tall = Math.min(bottom(a) - top(a), bottom(b) - top(b));
	if (Math.abs(top(a) - top(b)) > tall / 2)
		return top(a) - top(b);
	return left(a) - left(b);
}

function bottom(r: ReadResult): number
{
	const p = r.position;
	return Math.max(p.topLeft.y, p.topRight.y, p.bottomLeft.y, p.bottomRight.y);
}

function top(r: ReadResult): number
{
	const p = r.position;
	return Math.min(p.topLeft.y, p.topRight.y, p.bottomLeft.y, p.bottomRight.y);
}

function left(r: ReadResult): number
{
	const p = r.position;
	return Math.min(p.topLeft.x, p.topRight.x, p.bottomLeft.x, p.bottomRight.x);
}

//==================================================================
//  Pictures
//==================================================================
// The code drawn on a canvas, scale pixels a module, dark on white with the quiet zone (every theme)
export function draw(canvas: HTMLCanvasElement, code: QrCode, scale: number)
{
	const { width, height, qx, qy } = frame(code);
	canvas.width = width * scale;
	canvas.height = height * scale;
	const g = canvas.getContext("2d")!;
	g.fillStyle = "#fff";
	g.fillRect(0, 0, canvas.width, canvas.height);
	g.fillStyle = "#000";
	code.modules.forEach((row, y) => row.forEach((dark, x) =>
	{
		if (dark)
			g.fillRect((x + qx) * scale, (y + qy) * scale, scale, scale);
	}));
}

// The code as SVG, one module a unit, quiet zone included: sharp at any size
export function svg(code: QrCode): string
{
	const { width, height, qx, qy } = frame(code);
	let path = "";
	code.modules.forEach((row, y) => row.forEach((dark, x) =>
	{
		if (dark)
			path += `M${x + qx},${y + qy}h1v1h-1z`;
	}));
	return `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ${width} ${height}" shape-rendering="crispEdges">`
		+ `<rect width="${width}" height="${height}" fill="#fff"/><path d="${path}" fill="#000"/></svg>`;
}
