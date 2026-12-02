// timers.ts - The stopwatch, timers and alarms the app keeps (owner 2026-11-27/28)
//
// The engine reads `:sw`, `:timer`, `:alarm` lines and sends an action
// (engine timers.py); this keeps the clock: one stopwatch with its laps,
// and a list of timers and alarms, each with the moment it is due. Times
// are wall-clock milliseconds, so the state is stored and a running
// stopwatch or a timer survives closing the app. Every function takes
// "now", so the tests need no waiting. The desktop's TimerState.cs is the
// same.

export interface Lap
{
	number: number;
	seconds: number;    // this lap
	total: number;      // since the start
	at?: number;        // ms, the clock then (owner 2026-12-02; none before 1.15)
	note?: string | null;
}

// A pause: the time shown then. Stored states before 1.15 kept only that number, which still reads.
export interface PauseMark
{
	total: number;
	at?: number;        // ms
	note?: string | null;
}

export interface Countdown
{
	kind: "timer" | "alarm";
	label: string;          // 5m, 0:15:00, 28.11.2026 14:30:00
	name: string | null;
	due: number;            // ms
	set: number;            // ms, when it was set
	exact?: boolean;        // the Android app rings it on the second (owner 2026-11-30; alerts.ts)
}

// A finished stopwatch run, kept so `:sw *` shows it after a restart (owner 2026-11-28)
export interface StopwatchRun
{
	total: number;
	laps: Lap[];
	pauses: PauseMark[];      // the time shown at each pause
	started?: number | null;  // ms (owner 2026-12-02; none before 1.15)
	ended: number;            // ms
	startNote?: string | null;
	stopNote?: string | null;
}

// A row of a run as the Timers view lists it (oldest first): start, laps and pauses, stop
export interface RunRow
{
	kind: "start" | "lap" | "pause" | "stop";
	mark: string;       // the start, the lap's number, a pause, the stop
	time: string;       // a lap, or the stop: since the lap before
	total: string;
	at: string;         // the clock then
	note: string | null;
	owner: Lap | PauseMark | TimerState | StopwatchRun;    // what keeps the note
}

export const SOUNDS = ["once", "repeat", "off"] as const;

// The countdown page's three numbers (owner 2026-11-28): what each shows and its format, kept per kind
export const SHOWS = ["left", "since", "done", "remain", "set", "started", "ends", "clock"] as const;
export const SHOW_NAMES: Record<string, string> = {
	left: "Time left", since: "Since start", done: "% done", remain: "% left", set: "Set length", started: "Started", ends: "Ends", clock: "Clock",
};
export const FORMATS = ["ddd hh:mm:ss.s", "hhh:mm:ss.s", "mmm:ss.s", "ssss.s"] as const;
// a time of day (owner 2026-11-28: the clock beside the end time): started, ends, this device's clock
export const CLOCK_FORMATS = ["HH:mm:ss.s", "HH:mm:ss", "dd.MM.yyyy HH:mm:ss.s"] as const;

export const isClock = (show: string) => show === "started" || show === "ends" || show === "clock";

// The formats a show takes: lengths, or times of day
export function formatsOf(show: string): readonly string[]
{
	return isClock(show) ? CLOCK_FORMATS : FORMATS;
}
export type Slot = [string, string];

export function defaultSlots(kind: string): Slot[]
{
	const format = kind === "alarm" ? "ddd hh:mm:ss.s" : "hhh:mm:ss.s";
	return [["left", format], ["since", format], ["done", format]];
}

function slotsFrom(stored: unknown, kind: string): Slot[]
{
	const good = Array.isArray(stored) && stored.length === 3 && stored.every(slot => Array.isArray(slot) && slot.length === 2
		&& (SHOWS as readonly string[]).includes(slot[0]) && formatsOf(slot[0]).includes(slot[1]));
	return good ? (stored as Slot[]).map(([a, b]) => [a, b] as Slot) : defaultSlots(kind);
}

export const DECIMAL_MODES = ["show", "small", "hide"] as const;
export type DecimalMode = typeof DECIMAL_MODES[number];

// A number's text around its decimals (TimerState.SplitDecimals): "45.3 %" -> ["45", ".3", " %"]; the last
// '.' with digits after it and a digit before it (a date's dots come earlier); none -> [text, "", ""]
export function splitDecimals(text: string): [string, string, string]
{
	for (let dot = text.length - 2; dot > 0; dot--)
	{
		if (text[dot] === "." && /\d/.test(text[dot - 1]) && /\d/.test(text[dot + 1]))
		{
			let end = dot + 1;
			while (end < text.length && /\d/.test(text[end]))
				end++;
			return [text.slice(0, dot), text.slice(dot, end), text.slice(end)];
		}
	}
	return [text, "", ""];
}

// The text as the mode shows it: hide cuts the decimals off (45.9 % -> 45 %)
export function withDecimals(text: string, mode: string): string
{
	if (mode !== "hide")
		return text;
	const [before, , after] = splitDecimals(text);
	return before + after;
}

// A format as the mode shows it: hide drops its .s
export function formatShown(format: string, mode: string): string
{
	return mode === "hide" && format.endsWith(".s") ? format.slice(0, -2) : format;
}

export interface TimerState
{
	before: number;               // seconds measured before the current run
	runningSince: number | null;  // ms; null when stopped or paused
	laps: Lap[];
	pauses: PauseMark[];          // the time shown at each pause of this run
	startedAt: number | null;     // ms, this run's first start (owner 2026-12-02)
	startNote: string | null;
	lastRun: StopwatchRun | null;
	countdowns: Countdown[];
	sound: string;                // when one is done (owner 2026-11-28: an option)
	timerSlots: Slot[];
	alarmSlots: Slot[];
	quietCountdown: boolean;      // no ticks in the last 10 seconds
	// owner 2026-11-29: the three numbers' decimals, show, small (the default) or hide (cut), per kind
	timerDecimals: DecimalMode;
	alarmDecimals: DecimalMode;
	// owner 2026-11-30: the Exact check box beside Start keeps its last choice, per tab (the Android app)
	timerExact: boolean;
	alarmExact: boolean;
}

export function newTimers(): TimerState
{
	return { before: 0, runningSince: null, laps: [], pauses: [], startedAt: null, startNote: null, lastRun: null, countdowns: [], sound: "once",
		timerSlots: defaultSlots("timer"), alarmSlots: defaultSlots("alarm"), quietCountdown: false,
		timerDecimals: "small", alarmDecimals: "small", timerExact: false, alarmExact: false };
}

// A stored state, checked: anything odd starts afresh
export function timersFrom(stored: unknown): TimerState
{
	const fresh = newTimers();
	if (!stored || typeof stored !== "object")
	{
		return fresh;
	}
	const s = stored as Partial<TimerState>;
	return {
		before: typeof s.before === "number" && s.before >= 0 ? s.before : 0,
		runningSince: typeof s.runningSince === "number" ? s.runningSince : null,
		laps: lapsFrom(s.laps),
		pauses: pausesFrom(s.pauses),
		startedAt: typeof s.startedAt === "number" ? s.startedAt : null,
		startNote: typeof s.startNote === "string" ? s.startNote : null,
		lastRun: s.lastRun && typeof s.lastRun === "object" && typeof s.lastRun.total === "number"
			? { total: s.lastRun.total, laps: lapsFrom(s.lastRun.laps), pauses: pausesFrom(s.lastRun.pauses),
				started: typeof s.lastRun.started === "number" ? s.lastRun.started : null, ended: Number(s.lastRun.ended) || 0,
				startNote: typeof s.lastRun.startNote === "string" ? s.lastRun.startNote : null,
				stopNote: typeof s.lastRun.stopNote === "string" ? s.lastRun.stopNote : null }
			: null,
		countdowns: Array.isArray(s.countdowns)
			? s.countdowns.filter(c => typeof c?.due === "number" && (c.kind === "timer" || c.kind === "alarm")) : [],
		sound: SOUNDS.includes(s.sound as typeof SOUNDS[number]) ? s.sound! : "once",
		timerSlots: slotsFrom(s.timerSlots, "timer"),
		alarmSlots: slotsFrom(s.alarmSlots, "alarm"),
		quietCountdown: s.quietCountdown === true,
		timerDecimals: (DECIMAL_MODES as readonly unknown[]).includes(s.timerDecimals) ? s.timerDecimals as DecimalMode : "small",
		alarmDecimals: (DECIMAL_MODES as readonly unknown[]).includes(s.alarmDecimals) ? s.alarmDecimals as DecimalMode : "small",
		timerExact: s.timerExact === true,
		alarmExact: s.alarmExact === true,
	};
}

function lapsFrom(stored: unknown): Lap[]
{
	return Array.isArray(stored) ? stored.filter(lap => typeof lap?.total === "number") : [];
}

// a plain number (before 1.15) or { total, at, note }
function pausesFrom(stored: unknown): PauseMark[]
{
	if (!Array.isArray(stored))
		return [];
	return stored.flatMap(p => typeof p === "number" ? [{ total: p }]
		: p && typeof p === "object" && typeof p.total === "number"
			? [{ total: p.total, at: typeof p.at === "number" ? p.at : undefined, note: typeof p.note === "string" ? p.note : null }] : []);
}

export const running = (s: TimerState) => s.runningSince !== null;
export const started = (s: TimerState) => running(s) || s.before > 0 || s.laps.length > 0 || s.pauses.length > 0;    // paused at 0 is still started
export const active = (s: TimerState) => started(s) || s.countdowns.length > 0;

// The Timers view's first tab (owner 2026-12-01): the kind of the timer or alarm nearest to done,
// else the stopwatch (nothing running, or only it)
export function openingTab(s: TimerState): "stopwatch" | "timer" | "alarm"
{
	const nearest = [...s.countdowns].sort((a, b) => a.due - b.due)[0];
	return nearest?.kind ?? "stopwatch";
}

export function elapsed(s: TimerState, now: number): number
{
	return s.before + (s.runningSince !== null ? Math.max(0, (now - s.runningSince) / 1000) : 0);
}

// Starts a new run (its note kept with the start) or goes on with a paused one
export function start(s: TimerState, now: number, note: string | null = null)
{
	if (!started(s))
	{
		s.startedAt = now;
		s.startNote = cleanNote(note);
	}
	s.runningSince ??= now;
}

export function pause(s: TimerState, now: number, note: string | null = null)
{
	if (s.runningSince !== null)
	{
		s.before = elapsed(s, now);
		s.runningSince = null;
		s.pauses.push({ total: s.before, at: now, note: cleanNote(note) });
	}
}

export function reset(s: TimerState)
{
	s.before = 0;
	s.runningSince = null;
	s.laps = [];
	s.pauses = [];
	s.startedAt = null;
	s.startNote = null;
}

// The time measured, and the stopwatch cleared; null when it never started
export function stop(s: TimerState, now: number, note: string | null = null): number | null
{
	if (!started(s))
	{
		return null;
	}
	const total = elapsed(s, now);
	s.lastRun = { total, laps: [...s.laps], pauses: [...s.pauses], started: s.startedAt, ended: now, startNote: s.startNote,
		stopNote: cleanNote(note) };
	reset(s);
	return total;
}

// A new lap, or null when the stopwatch is not running (paused: the same time again, owner 2026-11-28)
export function addLap(s: TimerState, now: number, note: string | null = null): Lap | null
{
	if (!running(s))
	{
		return null;
	}
	const total = elapsed(s, now);
	const lap = { number: s.laps.length + 1, seconds: total - (s.laps.at(-1)?.total ?? 0), total, at: now, note: cleanNote(note) };
	s.laps.push(lap);
	return lap;
}

//==================================================================
//  Notes, start and end times (owner 2026-12-02), as TimerState.cs
//==================================================================
export const NOTE_MAX = 100;

// A note as kept: quotes and extra spaces out, at most NOTE_MAX characters; null when empty (engine timers.note_of)
export function cleanNote(note: string | null | undefined): string | null
{
	if (note == null)
		return null;
	const clean = note.replaceAll("\"", "").split(/\s+/).filter(word => word.length > 0).join(" ");
	return clean.length === 0 ? null : clean.slice(0, NOTE_MAX);
}

// "text · note", or the text alone
export function withNote(text: string, note: string | null | undefined): string
{
	return note == null ? text : text.length === 0 ? note : `${text} · ${note}`;
}

// The local clock at a moment, "" when not known
export function atText(ms: number | null | undefined, withDate: boolean): string
{
	return typeof ms === "number" ? at(ms, withDate) : "";
}

// A run that crosses midnight shows its dates
export function crossesDays(started: number | null | undefined, end: number): boolean
{
	return typeof started === "number" && new Date(started).toDateString() !== new Date(end).toDateString();
}

// "14:02:10 – 14:03:33", or "" when the start is not known (a run from before 1.15)
export function runSpan(started: number | null | undefined, ended: number): string
{
	const dates = crossesDays(started, ended);
	return typeof started === "number" ? `${at(started, dates)} – ${at(ended, dates)}` : "";
}

// The rows the Timers view lists: this run's, or the last run's when none is going
export function rows(s: TimerState, now: number): RunRow[]
{
	if (!started(s) && s.lastRun)
		return runRows(s.lastRun);
	return started(s) ? rowsOf(s.laps, s.pauses, s.startedAt, s.startNote, s, null, now) : [];
}

export function runRows(run: StopwatchRun): RunRow[]
{
	return rowsOf(run.laps, run.pauses, run.started ?? null, run.startNote ?? null, run, run, run.ended);
}

function rowsOf(laps: Lap[], pauses: PauseMark[], startedAt: number | null, startNote: string | null, startOwner: TimerState | StopwatchRun,
	ended: StopwatchRun | null, now: number): RunRow[]
{
	const dates = crossesDays(startedAt, ended?.ended ?? now);
	const list: RunRow[] = [];
	if (startedAt !== null || startNote !== null)
		list.push({ kind: "start", mark: "▶", time: "start", total: "", at: atText(startedAt, dates), note: startNote, owner: startOwner });
	const marked = [
		...laps.map(l => ({ total: l.total, order: 0, row: { kind: "lap", mark: String(l.number), time: clock(l.seconds, 2), total: clock(l.total, 2),
			at: atText(l.at, dates), note: l.note ?? null, owner: l } as RunRow })),
		...pauses.map(p => ({ total: p.total, order: 1, row: { kind: "pause", mark: "⏸", time: "paused", total: clock(p.total, 1),
			at: atText(p.at, dates), note: p.note ?? null, owner: p } as RunRow })),
	].sort((a, b) => a.total - b.total || a.order - b.order);
	list.push(...marked.map(m => m.row));
	if (ended)    // the time after the last lap and the total (owner 2026-12-02); not a lap of its own
	{
		const since = ended.total - (laps.at(-1)?.total ?? 0);
		list.push({ kind: "stop", mark: "■", time: clock(since, 2), total: clock(ended.total, 2), at: atText(ended.ended, dates),
			note: ended.stopNote ?? null, owner: ended });
	}
	return list;
}

// A row's note changed (✎ in the Timers view)
export function setNote(row: RunRow, note: string | null)
{
	const clean = cleanNote(note);
	const owner = row.owner as Partial<Lap & PauseMark & TimerState & StopwatchRun>;
	if (row.kind === "lap" || row.kind === "pause")
		owner.note = clean;
	else if (row.kind === "stop")
		owner.stopNote = clean;
	else
		owner.startNote = clean;
}

// The rows as tab-separated lines with a header (Copy all in the Timers view)
export function copyText(list: RunRow[]): string
{
	return ["Lap\tTime\tTotal\tAt\tNote", ...list.map(r => [r.mark, r.time, r.total, r.at, r.note ?? ""].join("\t"))].join("\n") + "\n";
}

// A new timer or alarm; a name already in use sets that one again (owner 2026-11-28). changed: it was there.
export function add(s: TimerState, kind: Countdown["kind"], label: string, name: string | null, seconds: number, now: number)
	: { countdown: Countdown; changed: boolean }
{
	const found = name === null ? undefined : s.countdowns.find(c => c.kind === kind && c.name?.toLowerCase() === name.toLowerCase());
	const countdown = found ?? { kind, label, name, due: 0, set: 0 };
	Object.assign(countdown, { label, due: now + seconds * 1000, set: now });
	if (!found)
		s.countdowns.push(countdown);
	s.countdowns.sort((a, b) => a.due - b.due);
	return { countdown, changed: found !== undefined };
}

// A run's rows as History lists them: ["Lap 1  0:00:12.30", "total 0:00:12.30, 14:02:22 · note"], from the start (its
// clock time) to the stop (the time after the last lap, the total, its clock time; owner 2026-12-02: all of it right
// after Stop, no :sw last needed). The stop's note is on the Stopwatch line.
export function marks(list: RunRow[]): [string, string][]
{
	const out: [string, string][] = [];
	for (const row of list)
	{
		if (row.kind === "start")
			out.push([`Started ${row.at}`.trimEnd(), row.note ?? ""]);
		else if (row.kind === "lap")
			out.push([`Lap ${row.mark}  ${row.time}`, withNote(`total ${row.total}` + (row.at ? `, ${row.at}` : ""), row.note)]);
		else if (row.kind === "pause")
			out.push([`Paused at ${row.total}`, withNote(row.at, row.note)]);
		else if (row.kind === "stop")
			out.push([`Stop  ${row.time}`, `total ${row.total}` + (row.at ? `, ${row.at}` : "")]);
	}
	return out;
}

// The hint for a name being typed in quotes: `:timer 5m "te` lists the timers' names (owner 2026-11-28)
export function nameHint(s: TimerState, left: string): string | null
{
	const match = /^\s*:(timer|alarm)\b[^"]*"([^"]*)$/i.exec(left);
	if (!match)
	{
		return null;
	}
	const kind = match[1].toLowerCase();
	const typed = match[2].toLowerCase();
	const names = [...new Set(s.countdowns.filter(c => c.kind === kind && c.name !== null && c.name.toLowerCase().startsWith(typed))
		.map(c => c.name!))];
	if (names.length === 0)
	{
		return `${kind} names: none${typed.length > 0 ? " like that" : " yet"}; a new name starts a new ${kind}`;
	}
	return `${kind} names: ${names.join(", ")}  (one of them sets its time again)`;
}

// Cancels the timers or alarms of a kind, all or by name; how many went
export function cancel(s: TimerState, kind: string, name: string | null): number
{
	const before = s.countdowns.length;
	s.countdowns = s.countdowns.filter(c => !(c.kind === kind && (name === null || c.name?.toLowerCase() === name.toLowerCase())));
	return before - s.countdowns.length;
}

export function cancelOne(s: TimerState, countdown: Countdown): number
{
	const before = s.countdowns.length;
	s.countdowns = s.countdowns.filter(c => c !== countdown);
	return before - s.countdowns.length;
}

// Those due by now, taken off the list
export function takeDue(s: TimerState, now: number): Countdown[]
{
	const due = s.countdowns.filter(c => c.due <= now);
	s.countdowns = s.countdowns.filter(c => c.due > now);
	return due;
}

// The faint text at the right of the hint line: the stopwatch, the nearest countdown, and how many more
export function readout(s: TimerState, now: number): string
{
	const parts: string[] = [];
	if (started(s))
	{
		parts.push((running(s) ? "⏱ " : "⏸ ") + clock(elapsed(s, now), 1));
	}
	if (s.countdowns.length > 0)
	{
		const next = s.countdowns[0];
		parts.push((next.kind === "alarm" ? "⏰ " : "⌛ ") + left(next, now) + (s.countdowns.length > 1 ? ` +${s.countdowns.length - 1}` : ""));
	}
	return parts.join("   ");
}

// Time left, whole seconds rounded up: 4:12, 1:04:12
export function left(countdown: Countdown, now: number): string
{
	const seconds = Math.ceil(Math.max(0, (countdown.due - now) / 1000));
	const hours = Math.floor(seconds / 3600);
	const minutes = Math.floor(seconds / 60) % 60;
	const rest = String(seconds % 60).padStart(2, "0");
	return hours > 0 ? `${hours}:${String(minutes).padStart(2, "0")}:${rest}` : `${minutes}:${rest}`;
}

// h:mm:ss with places decimals, as the engine writes a duration: 0:01:23.4
export function clock(seconds: number, places: number): string
{
	const scale = 10 ** places;
	const rounded = Math.floor(Math.max(0, seconds) * scale + 1e-9) / scale;
	const hours = Math.floor(rounded / 3600);
	const minutes = Math.floor(rounded / 60) % 60;
	const rest = rounded - hours * 3600 - minutes * 60;
	const text = rest.toFixed(places).padStart(places > 0 ? places + 3 : 2, "0");
	return `${hours}:${String(minutes).padStart(2, "0")}:${text}`;
}

// Seconds from now to an alarm's time as the engine sends it ("28.11.2026 10:50:00", local), or fallback.
// The engine's own seconds count from its whole-second now, so an alarm set at 10:49:12.7 for 10:50 would
// ring at 10:50:00.7 (owner 2026-11-28).
export function secondsTo(at: unknown, fallback: number, now: number): number
{
	const m = typeof at === "string" ? /^(\d\d)\.(\d\d)\.(\d{4}) (\d\d):(\d\d):(\d\d)$/.exec(at) : null;
	if (!m)
		return fallback;
	const local = new Date(+m[3], +m[2] - 1, +m[1], +m[4], +m[5], +m[6]).getTime();
	return (local - now) / 1000;
}

// What a countdown is called in History: Timer 5m "tea"
export function title(countdown: Countdown): string
{
	return `${countdown.kind === "alarm" ? "Alarm" : "Timer"} ${countdown.label}` + (countdown.name !== null ? ` "${countdown.name}"` : "");
}

// The local clock time of a moment: 14:05:00, or with the date for an alarm
export function at(ms: number, withDate: boolean): string
{
	const d = new Date(ms);
	const two = (n: number) => String(n).padStart(2, "0");
	const time = `${two(d.getHours())}:${two(d.getMinutes())}:${two(d.getSeconds())}`;
	return withDate ? `${two(d.getDate())}.${two(d.getMonth() + 1)}.${d.getFullYear()} ${time}` : time;
}

//==================================================================
//  The countdown page (owner 2026-11-28): its numbers and lines, as TimerState.cs
//==================================================================
const pad = (n: number) => String(n).padStart(2, "0");

// A length in one of FORMATS; up rounds tenths down, a countdown rounds them up (it never shows 0 early)
export function span(seconds: number, format: string, roundUp: boolean): string
{
	const tenths = roundUp ? Math.ceil(Math.max(0, seconds) * 10 - 1e-9) : Math.floor(Math.max(0, seconds) * 10 + 1e-9);
	const whole = Math.floor(tenths / 10), tenth = tenths % 10;
	const s = whole % 60, m = Math.floor(whole / 60) % 60, h = Math.floor(whole / 3600), d = Math.floor(whole / 86400);
	switch (format)
	{
		case "ddd hh:mm:ss.s": return `${d} ${pad(h % 24)}:${pad(m)}:${pad(s)}.${tenth}`;
		case "hhh:mm:ss.s": return `${h}:${pad(m)}:${pad(s)}.${tenth}`;
		case "mmm:ss.s": return `${Math.floor(whole / 60)}:${pad(s)}.${tenth}`;
		default: return `${whole}.${tenth}`;
	}
}

// The Set line: no days or hours when they are 0, at least mm:ss.ss
export function length(seconds: number): string
{
	const hundredths = Math.round(Math.max(0, seconds) * 100);
	const whole = Math.floor(hundredths / 100), hund = pad(hundredths % 100);
	const s = whole % 60, m = Math.floor(whole / 60) % 60, h = Math.floor(whole / 3600) % 24, d = Math.floor(whole / 86400);
	if (d > 0)
		return `${d} ${pad(h)}:${pad(m)}:${pad(s)}.${hund}`;
	return h > 0 ? `${h}:${pad(m)}:${pad(s)}.${hund}` : `${pad(m)}:${pad(s)}.${hund}`;
}

// Local date and time to a tenth: 28.11.2026 14:03:12.4
export function stamp(ms: number): string
{
	return `${at(ms, true)}.${Math.floor(new Date(ms).getMilliseconds() / 100)}`;
}

// One number of the countdown page: T- 0:04:12.3, then T+ once it is past; 15.9 %
export function slot(countdown: Countdown, show: string, format: string, now: number): string
{
	const total = Math.max(0.001, (countdown.due - countdown.set) / 1000);
	const since = (now - countdown.set) / 1000, left = (countdown.due - now) / 1000;
	const done = Math.min(100, Math.max(0, since / total * 100));
	switch (show)
	{
		case "left": return left > 0 ? `T- ${span(left, format, true)}` : `T+ ${span(-left, format, false)}`;
		case "since": return span(since, format, false);
		case "done": return `${done.toFixed(1)} %`;
		case "remain": return `${(100 - done).toFixed(1)} %`;
		case "started": return timeOfDay(countdown.set, format);
		case "ends": return timeOfDay(countdown.due, format);
		case "clock": return timeOfDay(now, format);
		default: return span(total, format, false);
	}
}

// A moment in one of CLOCK_FORMATS, local time: 14:03:12.4
export function timeOfDay(ms: number, format: string): string
{
	const full = stamp(ms);    // dd.MM.yyyy HH:mm:ss.s
	if (format === "dd.MM.yyyy HH:mm:ss.s")
		return full;
	return format === "HH:mm:ss" ? full.slice(11, 19) : full.slice(11);
}
