// grid.test.ts - The second look for small codes of thin strokes (grid.ts): turned and tilted ones read,
// and nothing is read where there is no code

import { readFileSync } from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { beforeAll, describe, expect, it } from "vitest";
import { load, make, read, STANDARD_WEIGHTS } from "../src/lib/qr/code";
import { correct, readGrid } from "../src/lib/qr/grid";

const TEXT = "HTTP://EXAMPLE.ORG";
const SIDE = 500;
let code: boolean[][];
let seed = 1;

function random(): number
{
	seed = seed * 16807 % 2147483647;
	return seed / 2147483647;
}

beforeAll(async () =>
{
	const here = path.dirname(fileURLToPath(import.meta.url));
	const bytes = readFileSync(path.join(here, "..", "..", "node_modules", "zxing-wasm", "dist", "full", "zxing_full.wasm"));
	await load(bytes.buffer.slice(bytes.byteOffset, bytes.byteOffset + bytes.byteLength));
	code = (await make(TEXT, { level: "M", mask: null, version: 1, weights: STANDARD_WEIGHTS })).code!.modules;
});

const inFinder = (row: number, column: number, size = 7) =>
	(row < size && (column < size || column >= 21 - size)) || (row >= 21 - size && column < size);

// Turned any way, and tilted: outside the finders a dark module is only a spot of this part of its width
function draw(modules: boolean[][], spot: number, tilt: number): ImageData
{
	const turn = random() * 2 * Math.PI, way = random() * 2 * Math.PI, half = 165 / 10.5;
	const data = new Uint8ClampedArray(SIDE * SIDE * 4).fill(255);
	for (let y = 0; y < SIDE; y++)
	{
		for (let x = 0; x < SIDE; x++)
		{
			const dx = x - SIDE / 2, dy = y - SIDE / 2;
			const w = 1 + tilt * (dx * Math.cos(way) + dy * Math.sin(way)) / SIDE;
			const u = (dx * Math.cos(turn) + dy * Math.sin(turn)) / w / half + 10.5;
			const v = (dy * Math.cos(turn) - dx * Math.sin(turn)) / w / half + 10.5;
			const row = Math.floor(v), column = Math.floor(u);
			const dark = modules[row]?.[column]
				&& (inFinder(row, column) || Math.max(Math.abs(u - column - 0.5), Math.abs(v - row - 0.5)) < spot / 2);
			const at = (y * SIDE + x) * 4;
			data[at] = data[at + 1] = data[at + 2] = (dark ? 50 : 210) + (random() + random() - 1) * 30;
		}
	}
	return { data, width: SIDE, height: SIDE, colorSpace: "srgb" } as ImageData;
}

describe("codes of thin strokes", () =>
{
	it("wrong modules are put right", () =>
	{
		expect(code.length).toBe(21);
		expect(correct(code)).toEqual(code);
		expect(correct(code.map((row, y) => row.map((dark, x) => dark !== (y === 12 && x > 12))))).toEqual(code);
	});

	it("turned and tilted ones read", () =>
	{
		let count = 0;
		for (let i = 0; i < 24; i++)
		{
			const modules = readGrid(draw(code, 0.45, i % 3 * 0.12));
			if (!modules)
				continue;
			count++;
			expect(modules).toEqual(code);
		}
		expect(count).toBeGreaterThanOrEqual(21);
	}, 20_000);

	it("read gives its text and modules, but not when only zxing is asked", async () =>
	{
		const pictures = Array.from({ length: 6 }, () => draw(code, 0.3, 0.15));
		const alone = await Promise.all(pictures.map(picture => read(picture, false, false)));
		const missed = pictures.filter((_, i) => alone[i].length === 0);
		expect(missed.length).toBeGreaterThan(0);
		const found = (await Promise.all(missed.map(picture => read(picture, false)))).filter(codes => codes.length > 0);
		expect(found.length).toBeGreaterThan(0);
		for (const [first] of found)
		{
			expect(first.text).toBe(TEXT);
			expect(first.asRead?.modules).toEqual(code);
		}
	});

	it("nothing is made up from chance modules, noise or an empty picture", () =>
	{
		for (let i = 0; i < 30; i++)
			expect(readGrid(draw(code.map((row, y) => row.map((dark, x) => inFinder(y, x, 8) ? dark : random() < 0.5)), 1, 0.1))).toBeNull();
		const noise = new Uint8ClampedArray(SIDE * SIDE * 4).map(() => random() * 256);
		expect(readGrid({ data: noise, width: SIDE, height: SIDE })).toBeNull();
		expect(readGrid({ data: new Uint8ClampedArray(SIDE * SIDE * 4), width: SIDE, height: SIDE })).toBeNull();
		expect(readGrid({ data: new Uint8ClampedArray(16), width: 2, height: 2 })).toBeNull();
	}, 20_000);
});
