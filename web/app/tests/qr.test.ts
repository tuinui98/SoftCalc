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
import * as payload from "../src/lib/qr/payload";
import { readFields } from "../src/lib/qr/fields";
import { SITES, findPlace, isShortLink } from "../src/lib/qr/maps";
import { KINDS, makeBarcode } from "../src/lib/qr/barcode";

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

	it("gives the code as read: its modules, version, level and mask", async () =>
	{
		const made = await make("SoftCalc 2026", { level: "Q", mask: 6, version: 4, weights: STANDARD_WEIGHTS });
		const [found] = await read(picture(made.code!.modules));
		expect(found.asRead?.modules).toEqual(made.code!.modules);
		expect([found.asRead?.version, found.asRead?.level, found.asRead?.mask]).toEqual([4, "Q", 6]);
	});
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

describe("the texts the forms write (data/qr-cases.json payloads)", () =>
{
	// "2026-12-20T09:00:00" is local time, a trailing Z is UTC, as the desktop reads them
	const when = (text: string) => text.endsWith("Z") ? new Date(text)
		: new Date(+text.slice(0, 4), +text.slice(5, 7) - 1, +text.slice(8, 10), +text.slice(11, 13), +text.slice(14, 16), +text.slice(17, 19));
	const run = (kind: string, a: (string | number | boolean)[]): string =>
	{
		const s = (i: number) => a[i] as string;
		switch (kind)
		{
			case "wifi": return payload.wifi(s(0), s(1), a[2] as number, a[3] as boolean);
			case "url": return payload.url(s(0));
			case "place": return payload.place(s(0));
			case "phone": return payload.phone(s(0));
			case "sms": return payload.sms(s(0), s(1), a[2] as number);
			case "email": return payload.email(s(0), s(1), s(2));
			case "contact": return payload.contact(s(0), s(1), s(2), s(3), s(4), s(5), s(6), s(7));
			case "event": return payload.event(s(0), when(s(1)), when(s(2)), a[3] as boolean, s(4), s(5), a[6] as number,
				s(7) ? when(s(7)) : undefined, s(8) || undefined);
		}
		throw new Error(kind);
	};
	for (const item of (cases as { payloads: { kind: string; args: (string | number | boolean)[]; text?: string; field?: number; error?: string }[] }).payloads)
	{
		it(`${item.kind} ${JSON.stringify(item.args).slice(0, 60)}`, () =>
		{
			if (item.text !== undefined)
				expect(run(item.kind, item.args)).toBe(item.text);
			else
			{
				let wrong: unknown = null;
				try
				{
					run(item.kind, item.args);
				}
				catch (error)
				{
					wrong = error;
				}
				expect(wrong).toBeInstanceOf(payload.FieldError);
				expect((wrong as payload.FieldError).field).toBe(item.field);
				expect((wrong as payload.FieldError).message).toBe(item.error);
			}
		});
	}

	it("writes timed events in UTC for the links and a whole calendar", () =>
	{
		const start = new Date(Date.UTC(2026, 11, 20, 2, 0, 0));
		const end = new Date(Date.UTC(2026, 11, 20, 3, 30, 0));
		expect(payload.event("A", start, end, false, "", "", payload.EventForm.Google))
			.toBe("https://calendar.google.com/calendar/render?action=TEMPLATE&text=A&dates=20261220T020000Z/20261220T033000Z");
		expect(payload.event("A", start, end, false, "", "", payload.EventForm.Outlook))
			.toBe("https://outlook.live.com/calendar/0/action/compose?subject=A&startdt=2026-12-20T02%3A00%3A00Z&enddt=2026-12-20T03%3A30%3A00Z");
		expect(payload.event("A", start, end, false, "", "", payload.EventForm.Icalendar, start, "u@softcalc"))
			.toContain("\r\nDTSTART:20261220T020000Z\r\nDTEND:20261220T033000Z\r\n");
	});
});

describe("a code's text back in its form's fields (data/qr-cases.json edits)", () =>
{
	const two = (n: number) => String(n).padStart(2, "0");
	const shown = (value: unknown) => value instanceof Date
		? `${value.getFullYear()}-${two(value.getMonth() + 1)}-${two(value.getDate())}T${two(value.getHours())}:${two(value.getMinutes())}:${two(value.getSeconds())}`
		: value;
	type Edit = { text: string; form?: string; values?: unknown[]; keptOut?: string[]; noteField?: number; extra?: string };
	for (const item of (cases as unknown as { edits: Edit[] }).edits)
	{
		it(item.text.slice(0, 50).replace(/\r?\n/g, "|"), () =>
		{
			const found = readFields(item.text);
			if (item.form === undefined)
			{
				expect(found).toBeNull();
				return;
			}
			expect(found?.form).toBe(item.form);
			expect(found?.values.map(shown)).toEqual(item.values);
			expect(found?.keptOut).toEqual(item.keptOut);
			expect(found?.noteField).toBe(item.noteField);
			expect(found?.extra).toBe(item.extra);
		});
	}

	it("gives UTC event times in local time", () =>
	{
		const found = readFields("BEGIN:VEVENT\nSUMMARY:A\nDTSTART:20261220T020000Z\nDTEND:20261220T033000Z\nEND:VEVENT");
		expect((found?.values[1] as Date).getTime()).toBe(Date.UTC(2026, 11, 20, 2, 0, 0));
		expect((found?.values[2] as Date).getTime()).toBe(Date.UTC(2026, 11, 20, 3, 30, 0));
		const link = readFields("https://outlook.live.com/calendar/0/action/compose?subject=A&startdt=2026-12-20T02%3A00%3A00Z&enddt=2026-12-20T03%3A30%3A00Z");
		expect((link?.values[1] as Date).getTime()).toBe(Date.UTC(2026, 11, 20, 2, 0, 0));
		expect(link?.values[6]).toBe(3);
	});
});

describe("places in what maps give (data/qr-cases.json places)", () =>
{
	for (const item of (cases as unknown as { places: { text: string; lat: string | null; lon: string | null; short: boolean; links: string[] | null }[] }).places)
	{
		it(item.text.slice(0, 60), () =>
		{
			const found = findPlace(item.text);
			expect(found?.lat ?? null).toBe(item.lat);
			expect(found?.lon ?? null).toBe(item.lon);
			expect(isShortLink(item.text)).toBe(item.short);
			expect(found ? SITES.map(site => site.link(found.lat, found.lon)) : null).toEqual(item.links);
		});
	}
});

describe("barcodes as the desktop makes them (data/qr-cases.json barcodes)", () =>
{
	type Case = { text: string; format: string; bar: number; row: number; turned: boolean; error: string | null; note: string | null;
		reads?: string; quietX?: number; quietY?: number; rows?: string[] };
	// each library packs these its own way: the same text read back, not the same modules
	const ownWay = ["CODE_128", "CODABAR", "DATA_MATRIX", "PDF_417", "AZTEC"];
	for (const item of (cases as unknown as { barcodes: Case[] }).barcodes)
	{
		it(`${item.format} ${JSON.stringify(item.text)}${item.turned ? " turned" : ""}`, async () =>
		{
			const made = await makeBarcode(item.text, { format: item.format, barHeight: item.bar, rowHeight: item.row, square: true, turned: item.turned });
			expect(made.error).toBe(item.error);
			expect(made.note).toBe(item.note);
			if (!item.rows)
				return;
			const code = made.code!;
			expect(code.reads).toBe(item.reads);
			expect([code.quietX, code.quietY]).toEqual([item.quietX, item.quietY]);
			const full = (code.quietX ?? 0) * 2 + code.modules[0].length;
			const rows = [
				...Array.from({ length: code.quietY! }, () => ".".repeat(full)),
				...code.modules.map(row => ".".repeat(code.quietX!) + row.map(dark => dark ? "#" : ".").join("") + ".".repeat(code.quietX!)),
				...Array.from({ length: code.quietY! }, () => ".".repeat(full)),
			];
			if (!ownWay.includes(item.format))
			{
				expect(rows).toEqual(item.rows);
				return;
			}
			// drawn 4 pixels a module and read back
			const scale = 4;
			const width = full * scale, height = rows.length * scale;
			const data = new Uint8ClampedArray(width * height * 4).fill(255);
			rows.forEach((row, y) => [...row].forEach((c, x) =>
			{
				if (c !== "#")
					return;
				for (let dy = 0; dy < scale; dy++)
				{
					for (let dx = 0; dx < scale; dx++)
					{
						const at = ((y * scale + dy) * width + x * scale + dx) * 4;
						data[at] = data[at + 1] = data[at + 2] = 0;
					}
				}
			}));
			const lib = await load();
			const kind = KINDS.find(k => k.format === item.format)!;
			const got = await lib.readBarcodes({ data, width, height, colorSpace: "srgb" } as ImageData, { formats: [kind.writes as "QRCode"], tryRotate: true });
			expect(got.map(r => r.text.replace(/^[ABCD](.*)[ABCD]$/, item.format === "CODABAR" ? "$1" : "$&"))).toContain(item.reads);
		});
	}
});

describe("a code read is drawn again as its kind (fromName)", () =>
{
	it("names zxing-wasm gives map to the kinds made here", async () =>
	{
		const { fromName } = await import("../src/lib/qr/barcode");
		const { formatName } = await import("../src/lib/qr/kind");
		for (const [read, format] of [["EAN13", "EAN_13"], ["EAN8", "EAN_8"], ["UPCA", "UPC_A"], ["UPCE", "UPC_E"], ["Code128", "CODE_128"],
			["Code39", "CODE_39"], ["Code93", "CODE_93"], ["ITF", "ITF"], ["Codabar", "CODABAR"], ["DataMatrix", "DATA_MATRIX"],
			["PDF417", "PDF_417"], ["Aztec", "AZTEC"]])
			expect(fromName(formatName(read))?.format).toBe(format);
		expect(fromName(formatName("QRCode"))).toBeUndefined();
		expect(fromName(formatName("MaxiCode"))).toBeUndefined();
		expect(fromName(null)).toBeUndefined();
	});
});

describe("web search for a code", () =>
{
	it("looks up a product, a book, or the text", async () =>
	{
		const { searchHref } = await import("../src/lib/qr/actions");
		expect(searchHref(kindOf("8850999320014", "EAN_13"))?.label).toBe("Look up the product");
		expect(searchHref(kindOf("9780306406157", "EAN_13"))?.href).toBe("https://www.google.com/search?q=ISBN%209780306406157");
		expect(searchHref(kindOf("hello  world", "QR_CODE"))?.href).toBe("https://www.google.com/search?q=hello%20world");
		expect(searchHref(kindOf("https://example.com/", "QR_CODE"))).toBe(null);
		expect(searchHref(kindOf("WIFI:T:WPA;S:home;P:x;;", "QR_CODE"))).toBe(null);
	});
});

describe("a text shared to SoftCalc", () =>
{
	it("sends a map's share to the Place form, other text to a code", async () =>
	{
		const { sharedStart } = await import("../src/lib/qr/actions");
		expect(sharedStart("Central World\nhttps://maps.app.goo.gl/AbC123")).toEqual({ place: "https://maps.app.goo.gl/AbC123" });
		expect(sharedStart("https://www.google.com/maps/place/x/@13.7466,100.5393,17z")).toEqual({ place: "https://www.google.com/maps/place/x/@13.7466,100.5393,17z" });
		expect(sharedStart("13.7563, 100.5018")).toEqual({ place: "13.7563, 100.5018" });
		expect(sharedStart("read this https://example.com/a")).toEqual({ text: "read this https://example.com/a" });
		expect(sharedStart("hello")).toEqual({ text: "hello" });
	});
});
