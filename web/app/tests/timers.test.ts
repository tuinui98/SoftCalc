// timers.test.ts - The stopwatch, timers and alarms the app keeps, as the desktop's TimerStateTests (owner 2026-11-28)

import { describe, expect, it } from "vitest";
import {
	add, addLap, cancel, clock, elapsed, left, length, marks, nameHint, newTimers, pause, readout, slot, span, start, started, stop,
	takeDue, timersFrom, secondsTo, splitDecimals, withDecimals, formatShown, openingTab,
	rows, runRows, runSpan, setNote, copyText, NOTE_MAX, at as clockAt,
} from "../src/lib/timers";

const T0 = Date.UTC(2026, 10, 28, 7, 0, 0);
const at = (seconds: number) => T0 + seconds * 1000;

describe("timers", () =>
{
	it("a stopwatch runs, pauses, laps and stops", () =>
	{
		const s = newTimers();
		expect(stop(s, T0)).toBeNull();
		start(s, T0);
		expect(elapsed(s, at(12.5))).toBeCloseTo(12.5);
		pause(s, at(10));
		expect(elapsed(s, at(99))).toBeCloseTo(10);    // paused: the time stays
		expect(addLap(s, at(99))).toBeNull();          // no lap while paused (owner 2026-11-28)
		start(s, at(100));
		expect(addLap(s, at(105))).toEqual({ number: 1, seconds: 15, total: 15, at: at(105), note: null });
		expect(addLap(s, at(112))).toEqual({ number: 2, seconds: 7, total: 22, at: at(112), note: null });
		expect(stop(s, at(115))).toBeCloseTo(25);
		expect([started(s), s.laps.length]).toEqual([false, 0]);
	});

	it("timers and alarms come due in order and cancel", () =>
	{
		const s = newTimers();
		add(s, "timer", "5m", "tea", 300, T0);
		add(s, "alarm", "14:30:00", null, 60, T0);
		add(s, "timer", "1h", null, 3600, T0);
		expect(s.countdowns[0].kind).toBe("alarm");    // nearest first
		expect(cancel(s, "timer", "TEA")).toBe(1);       // names ignore case
		expect(takeDue(s, at(61)).length).toBe(1);
		expect(takeDue(s, at(62)).length).toBe(0);
		expect(cancel(s, "timer", null)).toBe(1);
		expect(s.countdowns).toEqual([]);
	});

	it("the readout shows the stopwatch and the nearest", () =>
	{
		const s = newTimers();
		expect(readout(s, T0)).toBe("");
		start(s, T0);
		add(s, "timer", "5m", null, 300, T0);
		add(s, "alarm", "8:00", null, 3600, T0);
		expect(readout(s, at(83.45))).toBe("⏱ 0:01:23.4   ⌛ 3:37 +1");
		pause(s, at(90));
		expect(readout(s, at(95))).toMatch(/^⏸ 0:01:30\.0/);
	});

	it.each([[83.456, 1, "0:01:23.4"], [83.456, 2, "0:01:23.45"], [3725, 1, "1:02:05.0"], [0, 0, "0:00:00"]])(
		"clock(%f, %i) is %s", (seconds, places, want) =>
		{
			expect(clock(seconds, places)).toBe(want);
		});

	it("time left rounds up", () =>
	{
		const countdown = { kind: "timer" as const, label: "", name: null, due: at(3851.2), set: T0 };
		expect(left(countdown, T0)).toBe("1:04:12");
		expect(left(countdown, at(3850.5))).toBe("0:01");
	});

	it("survives storage; anything odd starts afresh", () =>
	{
		const s = newTimers();
		start(s, T0);
		addLap(s, at(3));
		add(s, "timer", "5m", "tea", 300, T0);
		const back = timersFrom(JSON.parse(JSON.stringify(s)));
		expect([elapsed(back, at(10)), back.countdowns[0].name, back.laps.length]).toEqual([10, "tea", 1]);
		expect(timersFrom("junk")).toEqual(newTimers());
		expect(timersFrom({ sound: "loud", countdowns: [{ kind: "x", due: 1 }] })).toEqual(newTimers());
	});
});

describe("names, runs and the name hint (owner 2026-11-28)", () =>
{
	it("a name in use sets its time again; without a name each is new", () =>
	{
		const s = newTimers();
		const first = add(s, "timer", "5m", "tea", 300, T0);
		const again = add(s, "timer", "10m", "TEA", 600, T0);
		add(s, "alarm", "8:00", "tea", 60, T0);
		add(s, "timer", "1m", null, 60, T0);
		add(s, "timer", "1m", null, 60, T0);
		expect(again.countdown).toBe(first.countdown);
		expect([first.changed, again.changed, again.countdown.label, again.countdown.due]).toEqual([false, true, "10m", at(600)]);
		expect(s.countdowns.filter(c => c.kind === "timer").length).toBe(3);
	});

	it("the last run keeps its laps and pauses in order", () =>
	{
		const s = newTimers();
		expect(s.lastRun).toBeNull();
		start(s, T0);
		addLap(s, at(12.3));
		pause(s, at(20));
		start(s, at(30));
		addLap(s, at(51.5));
		stop(s, at(60));
		expect([s.lastRun!.total, s.lastRun!.laps.length, s.lastRun!.pauses.length, s.pauses.length]).toEqual([50, 2, 1, 0]);
		expect(marks(runRows(s.lastRun!)).map(m => m[0]))
			.toEqual([`Started ${clockAt(T0, false)}`, "Lap 1  0:00:12.30", "Paused at 0:00:20.0", "Lap 2  0:00:29.20", "Stop  0:00:08.50"]);
	});

	// owner 2026-12-02: the start and end times, the time after the last lap, a note with each row
	it("a run keeps its times, notes and the stop", () =>
	{
		const s = newTimers();
		start(s, T0, 'warm "up"');
		addLap(s, at(10), "one");
		pause(s, at(15), "  phone   call ");
		start(s, at(20), "not kept");    // going on: the start keeps its note
		addLap(s, at(30));
		stop(s, at(42), "end");
		const run = s.lastRun!;
		expect([run.started, run.ended, run.startNote, run.stopNote]).toEqual([T0, at(42), "warm up", "end"]);
		const t = (seconds: number) => clockAt(at(seconds), false);
		const list = runRows(run);
		expect(list.map(r => r.kind)).toEqual(["start", "lap", "pause", "lap", "stop"]);
		expect(list.map(r => r.mark)).toEqual(["▶", "1", "⏸", "2", "■"]);
		expect(list.map(r => r.at)).toEqual([t(0), t(10), t(15), t(30), t(42)]);
		expect(list.map(r => r.note)).toEqual(["warm up", "one", "phone call", null, "end"]);
		expect([list[4].time, list[4].total]).toEqual(["0:00:12.00", "0:00:37.00"]);    // after lap 2 (25 s), and the total
		expect(runSpan(run.started, run.ended)).toBe(`${t(0)} – ${t(42)}`);
		const m = marks(list);
		expect(m[0]).toEqual([`Started ${t(0)}`, "warm up"]);
		expect(m[1][1]).toBe(`total 0:00:10.00, ${t(10)} · one`);
		expect(m[2][1]).toBe(`${t(15)} · phone call`);
		expect(m.at(-1)).toEqual(["Stop  0:00:12.00", `total 0:00:37.00, ${t(42)}`]);
	});

	it("notes change and copy", () =>
	{
		const s = newTimers();
		start(s, T0);
		addLap(s, at(5));
		const list = rows(s, at(6));
		expect(list.map(r => r.kind)).toEqual(["start", "lap"]);    // running: no stop row
		setNote(list[0], "go");
		setNote(list[1], "x".repeat(150));
		expect(s.startNote).toBe("go");
		expect(s.laps[0].note!.length).toBe(NOTE_MAX);
		setNote(list[1], "  ");
		expect(s.laps[0].note).toBeNull();
		stop(s, at(8));
		const ended = runRows(s.lastRun!);
		setNote(ended.at(-1)!, "done");
		setNote(ended[0], "first");
		expect([s.lastRun!.stopNote, s.lastRun!.startNote]).toEqual(["done", "first"]);
		const lines = copyText(rows(s, at(9))).trimEnd().split("\n");
		expect(lines[0]).toBe("Lap\tTime\tTotal\tAt\tNote");
		expect(lines.at(-1)).toBe(`■\t0:00:03.00\t0:00:08.00\t${clockAt(at(8), false)}\tdone`);
	});

	it("a run over midnight shows its dates", () =>
	{
		const begin = new Date(2026, 11, 2, 23, 59, 0).getTime();
		expect(runSpan(begin, begin + 120000)).toBe("02.12.2026 23:59:00 – 03.12.2026 00:01:00");
	});

	// stored states from before 1.15 kept a pause as a plain number and no start time
	it("an old stored state still reads", () =>
	{
		const s = timersFrom({ before: 20, laps: [{ number: 1, seconds: 5, total: 5 }], pauses: [20],
			lastRun: { total: 9, laps: [], pauses: [3.5], ended: T0 } });
		expect([s.pauses[0].total, s.lastRun!.pauses[0].total, s.startedAt]).toEqual([20, 3.5, null]);
		expect(rows(s, T0).map(r => r.kind)).toEqual(["lap", "pause"]);    // no start row without its time
		expect(runSpan(s.lastRun!.started, s.lastRun!.ended)).toBe("");
		s.pauses[0].note = "n";
		const back = timersFrom(JSON.parse(JSON.stringify(s)));
		expect(back.pauses[0]).toEqual({ total: 20, at: undefined, note: "n" });
	});

	it("the name hint lists the names in use", () =>
	{
		const s = newTimers();
		add(s, "timer", "5m", "tea", 300, T0);
		add(s, "timer", "9m", "eggs", 540, T0);
		expect(nameHint(s, ':timer 10m "')).toBe("timer names: tea, eggs  (one of them sets its time again)");
		expect(nameHint(s, ':timer 10m "E')).toMatch(/^timer names: eggs/);
		expect(nameHint(s, ':alarm 7:00 "')).toBe("alarm names: none yet; a new name starts a new alarm");
		expect(nameHint(s, ':timer 10m "tea" ')).toBeNull();
		expect(nameHint(s, ':sw "')).toBeNull();
	});
});

describe("the countdown page (owner 2026-11-28), as the desktop's", () =>
{
	it.each([
		[93784.56, "ddd hh:mm:ss.s", false, "1 02:03:04.5"], [93784.56, "hhh:mm:ss.s", false, "26:03:04.5"],
		[93784.56, "mmm:ss.s", false, "1563:04.5"], [93784.56, "ssss.s", false, "93784.5"],
		[252.21, "hhh:mm:ss.s", true, "0:04:12.3"], [0, "mmm:ss.s", false, "0:00.0"],
	])("span(%f, %s)", (seconds, format, roundUp, want) =>
	{
		expect(span(seconds as number, format as string, roundUp as boolean)).toBe(want);
	});

	it("the Set line drops zero days and hours", () =>
	{
		expect([length(25), length(7500.5), length(93900)]).toEqual(["00:25.00", "2:05:00.50", "1 02:05:00.00"]);
	});

	it("slots count down, then on", () =>
	{
		const countdown = { kind: "timer" as const, label: "", name: null, set: T0, due: at(100) };
		expect(slot(countdown, "left", "hhh:mm:ss.s", at(10))).toBe("T- 0:01:30.0");
		expect(slot(countdown, "left", "hhh:mm:ss.s", at(105.25))).toBe("T+ 0:00:05.2");
		expect(slot(countdown, "since", "hhh:mm:ss.s", at(10))).toBe("0:00:10.0");
		expect([slot(countdown, "done", "", at(25)), slot(countdown, "remain", "", at(25))]).toEqual(["25.0 %", "75.0 %"]);
		expect(slot(countdown, "set", "mmm:ss.s", at(25))).toBe("1:40.0");
		// times of day, local (owner 2026-11-28: the clock beside the end time)
		const local = (ms: number) => { const d = new Date(ms); return [d.getHours(), d.getMinutes(), d.getSeconds()].map(n => String(n).padStart(2, "0")).join(":"); };
		expect(slot(countdown, "ends", "HH:mm:ss.s", T0)).toBe(`${local(at(100))}.0`);
		expect(slot(countdown, "ends", "HH:mm:ss", T0)).toBe(local(at(100)));
		expect(slot(countdown, "clock", "HH:mm:ss.s", at(3.45))).toBe(`${local(at(3.45))}.4`);
		expect(slot(countdown, "started", "dd.MM.yyyy HH:mm:ss.s", T0)).toMatch(/^\d\d\.\d\d\.2026 \d\d:\d\d:\d\d\.0$/);
	});

	it("odd slots in storage go back to the defaults", () =>
	{
		expect(timersFrom({ timerSlots: [["left", "nope"]] }).timerSlots).toEqual(newTimers().timerSlots);
		expect(timersFrom({ alarmSlots: [["set", "ssss.s"], ["since", "mmm:ss.s"], ["done", "ssss.s"]] }).alarmSlots[0]).toEqual(["set", "ssss.s"]);
	});
});

describe("an alarm rings on the second it names (owner 2026-11-28: 10:50 rang at 10:50:00.7)", () =>
{
	it("counts from the alarm's own time, not the engine's whole-second now", () =>
	{
		const now = new Date(2026, 10, 28, 10, 49, 12, 700).getTime();
		const seconds = secondsTo("28.11.2026 10:50:00", 48, now);
		expect(seconds).toBeCloseTo(47.3);
		expect(new Date(now + seconds * 1000).getMilliseconds()).toBe(0);
		expect(secondsTo("junk", 48, now)).toBe(48);
	});
});

describe("countdown decimals (owner 2026-11-29): show, small or hide (cut)", () =>
{
	it("splits off the last decimals, cuts them for hide, keeps them per kind", () =>
	{
		expect(splitDecimals("T- 0:04:12.3")).toEqual(["T- 0:04:12", ".3", ""]);
		expect(splitDecimals("45.3 %")).toEqual(["45", ".3", " %"]);
		expect(splitDecimals("28.11.2026 14:03:12.4")).toEqual(["28.11.2026 14:03:12", ".4", ""]);
		expect(splitDecimals("14:03:12")).toEqual(["14:03:12", "", ""]);
		expect(withDecimals("45.9 %", "hide")).toBe("45 %");
		expect(withDecimals("T- 0:00:00.9", "hide")).toBe("T- 0:00:00");
		expect(withDecimals("45.9 %", "small")).toBe("45.9 %");
		expect(formatShown("hhh:mm:ss.s", "hide")).toBe("hhh:mm:ss");
		expect(formatShown("hhh:mm:ss.s", "show")).toBe("hhh:mm:ss.s");
		const state = timersFrom({ alarmDecimals: "hide", timerDecimals: "odd" });
		expect([state.timerDecimals, state.alarmDecimals]).toEqual(["small", "hide"]);
		expect(timersFrom(null).timerDecimals).toBe("small");
	});
});
describe("the Timers view's first tab (owner 2026-12-01)", () =>
{
	it("is the timer or alarm nearest to done, else the stopwatch", () =>
	{
		const s = newTimers();
		expect(openingTab(s)).toBe("stopwatch");
		start(s, 0);
		expect(openingTab(s)).toBe("stopwatch");
		add(s, "alarm", "7:10", null, 600, 0);
		expect(openingTab(s)).toBe("alarm");
		add(s, "timer", "5m", null, 300, 0);
		expect(openingTab(s)).toBe("timer");
	});
});
