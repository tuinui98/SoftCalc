// scanlog.ts - the QR view's scan timing: each new read from the camera logged, kept between visits
//
// Timing mode (owner 2026-12-20) keeps the camera reading after a find and
// logs a read whenever it finds a code not seen in the last few seconds
// (owner 2026-12-21: the APK reads every frame, and a page of many codes
// gives each frame a different part of them): how many frames it took, how
// long each frame's read took, and the wall-clock time since the camera
// started and since the read logged before. The log stays in localStorage
// (the newest LIMIT reads, owner 2026-12-21) until it is cleared, and goes
// out as text.

const KEY = "softcalc-qr-scanlog";
const MODE_KEY = "softcalc-qr-timing";
const LIMIT = 1000;

export interface ScanRead
{
	at: string;    // local time, to the second
	sinceStart: number;    // ms from the camera's start
	sincePrev: number;    // ms from the read before; the camera's start for the first
	frames: number;    // frames read since the read before, this one included
	decodeMs: number;    // this frame's read
	avgMs: number;    // the mean read of those frames
	size: string;    // the part of the frame read, w x h
	zoom: number | null;
	bytes?: number | null;    // the first new code's text in UTF-8 bytes (owner 2026-12-21)
	version?: string | null;    // its version: QR 1-40, a Data Matrix or Aztec size
	codes: string[];    // "format: text", text cut at 40
}

export function loadTiming(): boolean
{
	return localStorage.getItem(MODE_KEY) === "1";
}

export function saveTiming(on: boolean)
{
	localStorage.setItem(MODE_KEY, on ? "1" : "0");
}

export function loadLog(): ScanRead[]
{
	try
	{
		const kept = JSON.parse(localStorage.getItem(KEY) ?? "[]");
		return Array.isArray(kept) ? kept as ScanRead[] : [];
	}
	catch
	{
		return [];
	}
}

export function saveLog(log: ScanRead[])
{
	localStorage.setItem(KEY, JSON.stringify(log.slice(-LIMIT)));
}

// The log as tab-separated text with a heading line and, at the end, the means
export function logText(log: ScanRead[]): string
{
	const head = "at\tsince start ms\tsince prev ms\tframes\tdecode ms\tavg ms\tsize\tzoom\tbytes\tversion\tcodes";
	const rows = log.map(r => [r.at, r.sinceStart, r.sincePrev, r.frames, r.decodeMs, r.avgMs, r.size, r.zoom ?? "-",
		r.bytes ?? "-", r.version ?? "-", r.codes.join(" | ")].join("\t"));
	if (log.length === 0)
		return head;
	const mean = (pick: (r: ScanRead) => number) => Math.round(log.reduce((sum, r) => sum + pick(r), 0) / log.length);
	return [head, ...rows, `mean of ${log.length}\t\t${mean(r => r.sincePrev)}\t${mean(r => r.frames)}\t${mean(r => r.decodeMs)}\t${mean(r => r.avgMs)}`].join("\n");
}

export function stamp(time = new Date()): string
{
	const two = (n: number) => String(n).padStart(2, "0");
	return `${time.getFullYear()}-${two(time.getMonth() + 1)}-${two(time.getDate())} ${two(time.getHours())}:${two(time.getMinutes())}:${two(time.getSeconds())}`;
}
