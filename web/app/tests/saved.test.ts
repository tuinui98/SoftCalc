// saved.test.ts - The QR codes file shared with the desktop (saved.ts): written and read back, and the desktop's shape read

import { describe, expect, it } from "vitest";
import { exportText, importText, type SavedCode } from "../src/lib/qr/saved";
import { PLAIN } from "../src/lib/qr/art";

const code: SavedCode = {
	id: "a1", name: "Home Wi-Fi", text: "WIFI:T:WPA;S:home;P:pw;;", level: "Q", version: 3, mask: 5, format: null,
	barHeight: 40, rowHeight: 3, rectangle: false, turned: false,
	style: { ...PLAIN, dots: "circle", font: "serif", captionFromCode: true, logo: "data:image/png;base64,AAAA",
		stickers: [{ icon: "fill/star", image: "", color: "#FF0000", x: 0.1, y: 0.9, size: 0.2 }] },
	created: "2026-12-21T01:00:00.000Z", modified: "2026-12-21T02:00:00.000Z",
};

describe("QR codes file", () =>
{
	it("reads back what it writes", () =>
	{
		const { codes, error } = importText(exportText([code]));
		expect(error).toBe(null);
		expect(codes).toEqual([code]);
	});

	it("writes the desktop's fields and fonts", () =>
	{
		const file = JSON.parse(exportText([code]));
		expect(file.Format).toBe("softcalc-qr-codes");
		expect(file.Codes[0]).toMatchObject({ Id: "a1", Level: "Q", Mask: 5, Format: null });
		expect(file.Codes[0].Style).toMatchObject({ Dots: "circle", Font: "Georgia", CaptionFromCode: true, Turned: false });
		expect(file.Codes[0].Style.Stickers[0]).toEqual({ Icon: "fill/star", Image: "", Color: "#FF0000", X: 0.1, Y: 0.9, Size: 0.2 });
	});

	it("reads a desktop barcode with a font the web lacks", () =>
	{
		const desktop = { Format: "softcalc-qr-codes", Version: 1, Codes: [{
			Id: "b2", Name: "Box", Text: "SOFT-128", Level: null, Version: null, Mask: null, Format: "CODE_128",
			BarHeight: 60, RowHeight: null, Rectangle: false, Created: "2026-12-15T10:00:00Z", Modified: "2026-12-15T10:00:00Z",
			Style: { Dots: "square", Font: "Tahoma", Bold: false, Turned: true, Logo: "C:\\pictures\\logo.png", Stickers: [{ Image: "D:\\x.png" }] },
		}] };
		const [read] = importText(JSON.stringify(desktop)).codes;
		expect([read.format, read.barHeight, read.rowHeight, read.turned, read.style.font, read.style.bold]).toEqual(["CODE_128", 60, 3, true, "", false]);
		expect([read.style.logo, read.style.stickers.length]).toEqual(["", 0]);    // a path is not a picture here
	});

	it("says what is wrong with another file", () =>
	{
		expect(importText("{").error).toMatch(/not JSON/);
		expect(importText(JSON.stringify({ Codes: [] })).error).toMatch(/not a SoftCalc/);
	});
});
