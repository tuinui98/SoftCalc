// art.test.ts - The styled code's layout, parts, colours and caption (art.ts, a port of the desktop's QrArt.cs)

import { describe, expect, it } from "vitest";
import { applyPalette, captionOf, checked, colourWarning, isPlain, isQr, layout, partAt, PALETTES, PLAIN, svgCanvas, draw } from "../src/lib/qr/art";
import type { QrCode } from "../src/lib/qr/code";
import { kindOf } from "../src/lib/qr/kind";

// a version 1 QR code's size, every module dark but a light one at (10, 10)
const modules = Array.from({ length: 21 }, (_, y) => Array.from({ length: 21 }, (_, x) => !(x === 10 && y === 10)));
const qr: QrCode = { modules, level: "M", version: 1, mask: 0, bytes: 5 };

describe("styled code", () =>
{
	it("lays out as the desktop: frame, border, space and a caption band", () =>
	{
		const at = layout(qr, { ...PLAIN, frame: "thick", space: 3 }, "hello", 10);
		// 21 + 2 x 4 quiet = 29 across; border 2 and space 3 each side; a caption adds 5 - 1 rows
		expect([at.whole.w, at.whole.h]).toEqual([(29 + 10) * 10, (29 + 10 + 4) * 10]);
		expect([at.code.x, at.code.y]).toEqual([50, 50]);
		expect(at.caption).toEqual({ x: 60, y: 50 + 280, w: 270, h: 50 });
	});

	it("puts a logo on an odd module count in the middle", () =>
	{
		const at = layout(qr, { ...PLAIN, logo: "data:image/png;base64,x", logoPercent: 20 }, null, 1);
		expect(at.logoModules).toBe(5);    // 21 x 20% = 4, made odd as 21
		expect(at.logo).toEqual({ x: 12, y: 12, w: 5, h: 5 });
	});

	it("names the part under a point", () =>
	{
		const style = { ...PLAIN, frame: "line" as const, space: 2 };
		const at = layout(qr, style, null, 10);
		expect(partAt(qr, style, at, 5, 5)).toBe("outside");
		expect(partAt(qr, style, at, 25, 25)).toBe("frame");
		expect(partAt(qr, style, at, 35, 35)).toBe("background");    // the quiet zone
		expect(partAt(qr, style, at, 30 + 45, 30 + 45)).toBe("corner");
		expect(partAt(qr, style, at, 30 + 145, 30 + 145)).toBe("background");    // the light module (10, 10)
		expect(partAt(qr, style, at, 30 + 125, 30 + 145)).toBe("dot");
	});

	it("tells a QR code from a barcode", () =>
	{
		expect(isQr(qr)).toBe(true);
		expect(isQr({ ...qr, format: "DATA_MATRIX" })).toBe(false);
	});

	it("puts stored values back in range", () =>
	{
		const style = checked({ dots: "star", dotColor: "#12ab3c", space: 40, logo: "javascript:x", logoPercent: 5 });
		expect([style.dots, style.dotColor, style.space, style.logo, style.logoPercent]).toEqual(["square", "#12AB3C", 10, "", 10]);
		expect(isPlain(checked({}))).toBe(true);
		expect(isPlain(applyPalette(PLAIN, PALETTES[2]))).toBe(false);
	});

	it("warns of light dots and low contrast", () =>
	{
		expect(colourWarning(PLAIN)).toBe(null);
		expect(colourWarning({ ...PLAIN, dotColor: "#FFFFFF", background: "#000000" })).toMatch(/light dots/);
		expect(colourWarning({ ...PLAIN, dotColor: "#BBBBBB" })).toMatch(/low contrast/);
	});

	it("takes a caption from the code", () =>
	{
		expect(captionOf("WIFI:T:WPA;S:home;P:pw;;", kindOf("WIFI:T:WPA;S:home;P:pw;;"), null)).toBe("Wi-Fi: home");
		expect(captionOf("https://example.com/a?b=1", kindOf("https://example.com/a?b=1"), null)).toBe("example.com");
		expect(captionOf("590123412345", kindOf("590123412345", "EAN13"), "5901234123457")).toBe("5901234123457");
	});

	it("writes SVG in layers, a path a colour", () =>
	{
		const style = { ...applyPalette(PLAIN, PALETTES[2]), dots: "circle" as const, corners: "rounded" as const, frame: "rounded" as const };
		const at = layout(qr, style, null, 10);
		const svg = svgCanvas(() => 0);
		draw(svg, qr, style, null, null, at);
		const text = svg.document(at);
		expect(text.startsWith("<svg")).toBe(true);
		expect(text).toContain(`fill="${style.dotColor}"`);
		expect(text).toContain(`fill="${style.cornerColor}"`);
	});
});
