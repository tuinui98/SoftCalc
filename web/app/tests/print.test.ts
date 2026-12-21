// print.test.ts - Copies of a code on paper (print.ts): the count, the pages, the masks, the guides

import { readFileSync } from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { beforeAll, describe, expect, it } from "vitest";
import { AUTO, load, make } from "../src/lib/qr/code";
import { PLAIN } from "../src/lib/qr/art";
import { checkedPrint, codesFor, grid, pageSvgs, pictureMm, plan, planText, PRINT_DEFAULTS } from "../src/lib/qr/print";

const here = path.dirname(fileURLToPath(import.meta.url));

beforeAll(async () =>
{
	const bytes = readFileSync(path.join(here, "..", "..", "node_modules", "zxing-wasm", "dist", "full", "zxing_full.wasm"));
	await load(bytes.buffer.slice(bytes.byteOffset, bytes.byteOffset + bytes.byteLength));
});

describe("printing copies", () =>
{
	it("fits a grid as the desktop does, a hair's tolerance included", () =>
	{
		expect(grid({ w: 190, h: 277 }, { w: 40, h: 40 }, 5)).toEqual({ columns: 4, rows: 6 });
		expect(grid({ w: 85, h: 40 }, { w: 40, h: 40 }, 5)).toEqual({ columns: 2, rows: 1 });    // exactly
		expect(grid({ w: 30, h: 30 }, { w: 40, h: 40 }, 5)).toEqual({ columns: 0, rows: 0 });
	});

	it("sizes the picture from the code itself", async () =>
	{
		const made = await make("hello", AUTO);
		// version 1: 21 modules, plain style adds the quiet zone (4 each side): 29 modules
		const mm = pictureMm(made.code!, PLAIN, null, 21);
		expect(mm.w).toBeCloseTo(29);
		expect(mm.h).toBeCloseTo(29);
	});

	it("counts pages and says the cut piece's size", () =>
	{
		const prefs = checkedPrint({ ...PRINT_DEFAULTS, copies: 30, cut: "lines" });
		const p = plan(prefs, { w: 40, h: 40 });
		expect([p.columns, p.rows, p.each, p.pages]).toEqual([4, 6, 24, 2]);
		expect(planText(prefs, p)).toContain("24 on a page (4 x 6), 2 pages of A4");
		expect(planText(prefs, p)).toContain("each piece 4.5 x 4.5 cm");
		const wide = plan({ ...prefs, landscape: true }, { w: 40, h: 40 });
		expect([wide.paper.w, wide.paper.h]).toEqual([297, 210]);
	});

	it("gives each copy another mask when asked, Auto's first", async () =>
	{
		const made = await make("https://example.com/", AUTO);
		const codes = await codesFor("https://example.com/", AUTO, made, 10, true);
		expect(codes[0].mask).toBe(made.code!.mask);
		expect(new Set(codes.map(c => c.mask)).size).toBe(8);
		expect(codes[8].mask).toBe(codes[0].mask);
		expect(new Set(codes.map(c => c.version)).size).toBe(1);
		const same = await codesFor("https://example.com/", AUTO, made, 3, false);
		expect(same.every(c => c === made.code)).toBe(true);
	});

	it("writes pages in mm, a code drawn once a page, with the guides", () =>
	{
		const code = { modules: [[true]], level: "M", version: 1, mask: 0, bytes: 1 };
		const prefs = checkedPrint({ ...PRINT_DEFAULTS, copies: 5, cut: "marks" });
		const p = plan(prefs, { w: 90, h: 90 });
		expect(p.each).toBe(4);
		const pages = pageSvgs(Array(5).fill(code), () => `<svg xmlns="x" viewBox="0 0 9 9"><rect/></svg>`, prefs, p);
		expect(pages.length).toBe(2);
		expect(pages[0]).toContain(`width="210mm" height="297mm"`);
		expect(pages[0].match(/<symbol /g)?.length).toBe(1);
		expect(pages[0].match(/<use /g)?.length).toBe(4);
		expect(pages[1].match(/<use /g)?.length).toBe(1);
		expect(pages[0]).toContain("stroke=\"#808080\"");
		// centred: two columns of 90 and a 5 gap in 190 mm from a 10 margin
		expect(pages[0]).toContain(`x="12.5" y="`);
	});

	it("keeps stored choices in range", () =>
	{
		const p = checkedPrint({ copies: 9999, codeCm: 0, paper: "B5", margins: [1, 2], cut: "x" });
		expect([p.copies, p.codeCm, p.paper, p.margins, p.cut]).toEqual([500, 1, "A4", [10, 10, 10, 10], "none"]);
	});
});
