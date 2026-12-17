// qr.test.ts - The web's QR logic gives the desktop's answers (data/qr-cases.json, written by
// ui/SoftCalc.Tests/QrCasesTests.cs), and codes made read back

import { readFileSync } from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { beforeAll, describe, expect, it } from "vitest";
import cases from "../../../data/qr-cases.json";
import { brief, kindOf } from "../src/lib/qr/kind";
import * as promptpay from "../src/lib/qr/promptpay";
import { load, make, read, STANDARD_WEIGHTS, QUIET } from "../src/lib/qr/code";
import { fileOf, opener } from "../src/lib/qr/actions";

const here = path.dirname(fileURLToPath(import.meta.url));

beforeAll(async () =>
{
	const bytes = readFileSync(path.join(here, "..", "..", "node_modules", "zxing-wasm", "dist", "full", "zxing_full.wasm"));
	await load(bytes.buffer.slice(bytes.byteOffset, bytes.byteOffset + bytes.byteLength));
});

describe("what a code holds", () =>
{
	for (const c of cases.kinds)
	{
		it(`${c.format} ${JSON.stringify(c.text.slice(0, 40))}`, () =>
		{
			const found = kindOf(c.text, c.format);
			expect([found.kind, found.label, found.formatName, found.network, found.password, brief(c.text)])
				.toEqual([c.kind, c.label, c.formatName, c.network, c.password, c.brief]);
		});
	}
});

describe("PromptPay", () =>
{
	for (const c of cases.promptpay)
	{
		it(`${c.id} ${c.amount}`, () =>
		{
			expect(promptpay.make(c.id, c.amount)).toEqual({ text: c.text, error: c.error });
		});
	}
});

describe("QR codes made", () =>
{
	for (const c of cases.codes)
	{
		it(`${JSON.stringify(c.text)} ${c.level} ${c.mask} ${c.version}`, async () =>
		{
			const made = await make(c.text, { level: c.level, mask: c.mask, version: c.version, weights: STANDARD_WEIGHTS });
			expect(made.error).toBe(c.error);
			if (!c.rows)
				return;
			// the desktop's code (UTF-8 without an ECI mark for Thai) reads here as its text
			const desktop = c.rows.map(row => [...row].map(ch => ch === "#"));
			expect((await read(picture(desktop))).map(f => f.text)).toEqual([c.text]);
			const code = made.code!;
			expect(code.level).toBe(c.madeLevel);
			// zxing-wasm may mix modes (WIFI:T:WPA as letters, the rest as bytes): a smaller code, read alike
			if (code.version < c.madeVersion! || !/^[\x00-\x7f]*$/.test(c.text))    // Thai: an ECI mark here, none there
			{
				expect((await read(picture(code.modules))).map(f => f.text)).toEqual([c.text]);
				return;
			}
			expect([code.version, code.mask, made.auto]).toEqual([c.madeVersion, c.madeMask, c.auto]);
			expect(code.modules.map(row => row.map(dark => dark ? "#" : ".").join(""))).toEqual(c.rows);
			expect(made.scores.map(s => [s.n1, s.n2, s.n3, s.n4, Math.round(s.dark * 10000) / 10000, s.total])).toEqual(c.scores);
		});
	}
});

// A code drawn into a picture (RGBA, the quiet zone around, 4 pixels a module), as a camera frame is
function picture(modules: boolean[][], scale = 4)
{
	const size = (modules.length + 2 * QUIET) * scale;
	const data = new Uint8ClampedArray(size * size * 4).fill(255);
	modules.forEach((row, y) => row.forEach((dark, x) =>
	{
		if (!dark)
			return;
		for (let dy = 0; dy < scale; dy++)
		{
			for (let dx = 0; dx < scale; dx++)
			{
				const at = (((y + QUIET) * scale + dy) * size + (x + QUIET) * scale + dx) * 4;
				data[at] = data[at + 1] = data[at + 2] = 0;
			}
		}
	}));
	return { data, width: size, height: size, colorSpace: "srgb" } as ImageData;
}

describe("codes read back", () =>
{
	for (const text of ["HELLO", "สวัสดี 12.5 บาท", "WIFI:T:WPA;S:home;P:pass1;;", "00020101021129370016A000000677010111011300668123456785802TH530376463045D82"])
	{
		it(JSON.stringify(text), async () =>
		{
			const made = await make(text);
			const found = await read(picture(made.code!.modules));
			expect(found.map(f => f.text)).toEqual([text]);
			expect(found[0].formatName).toBe(null);
		});
	}
});

describe("contact and event actions", () =>
{
	const event = "BEGIN:VEVENT\r\nSUMMARY:SoftCalc test\\, one\r\nDTSTART:20261220T090000\r\nDTEND:20261220T100000\r\nLOCATION:Office\r\nEND:VEVENT";

	it("opens an event in Google Calendar, filled in", () =>
	{
		const link = opener(kindOf(event));
		expect(link?.label).toBe("Add to Google Calendar");
		const query = new URL(link!.href).searchParams;
		expect(query.get("text")).toBe("SoftCalc test, one");
		expect(query.get("dates")).toBe("20261220T090000/20261220T100000");
		expect(query.get("location")).toBe("Office");
	});

	it("saves an event as an .ics calendar", () =>
	{
		const file = fileOf(kindOf(event));
		expect(file?.name).toMatch(/^SoftCalc-event-\d{4}-\d\d-\d\d-\d{6}\.ics$/);
		expect(file?.text.startsWith("BEGIN:VCALENDAR\r\nVERSION:2.0\r\n")).toBe(true);
		expect(file?.text).toContain("SUMMARY:SoftCalc test");
	});

	it("saves a vCard as it is and a MECARD as a vCard", () =>
	{
		const card = "BEGIN:VCARD\nVERSION:3.0\nFN:Soft Tester\nEND:VCARD";
		expect(fileOf(kindOf(card))?.text).toBe("BEGIN:VCARD\r\nVERSION:3.0\r\nFN:Soft Tester\r\nEND:VCARD\r\n");
		const me = fileOf(kindOf("MECARD:N:Tester,Soft;TEL:+66812345678;EMAIL:soft@example.com;ADR:1 Road\\, Bangkok;;"));
		expect(me?.name).toMatch(/^SoftCalc-contact-\d{4}-\d\d-\d\d-\d{6}\.vcf$/);
		expect(me?.text).toBe("BEGIN:VCARD\r\nVERSION:3.0\r\nN:Tester;Soft;;;\r\nFN:Soft Tester\r\nTEL:+66812345678\r\n"
			+ "EMAIL:soft@example.com\r\nADR:;;1 Road, Bangkok;;;;\r\nEND:VCARD\r\n");
	});

	it("has no file for other kinds", () =>
	{
		expect(fileOf(kindOf("hello"))).toBeNull();
		expect(fileOf(kindOf("tel:123"))).toBeNull();
	});
});
