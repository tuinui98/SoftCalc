// alerts.test.ts - Android notifications for timers and alarms while the app is away (owner 2026-11-29)

import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import type { Countdown } from "../src/lib/timers";

const native = {
	createChannel: vi.fn(async () => undefined),
	checkPermissions: vi.fn(async () => ({ display: "prompt" })),
	requestPermissions: vi.fn(async () => ({ display: "granted" })),
	checkExactNotificationSetting: vi.fn(async () => ({ exact_alarm: "denied" })),
	changeExactNotificationSetting: vi.fn(async () => ({ exact_alarm: "granted" })),
	schedule: vi.fn(async () => ({ notifications: [] })),
	getPending: vi.fn(async () => ({ notifications: [{ id: 1 }, { id: 2 }] })),
	cancel: vi.fn(async () => undefined),
};
// Like Capacitor's plugin proxy, it answers any name, `then` too, with a call that never comes back:
// a promise resolved to it would wait for ever (owner 2026-11-29: the first test APK did nothing)
const proxy = new Proxy(native, {
	get: (target, name) => name in target ? target[name as keyof typeof native] : () => new Promise(() => undefined),
});
vi.mock("@capacitor/local-notifications", () => ({ LocalNotifications: proxy }));

async function fresh()
{
	vi.resetModules();
	return await import("../src/lib/alerts");
}

const NOW = new Date(2026, 10, 29, 10, 0, 0).getTime();
const tea: Countdown = { kind: "timer", label: "5m", name: "tea", due: NOW + 300_000, set: NOW };
const past: Countdown = { kind: "alarm", label: "29.11.2026 09:00:00", name: null, due: NOW - 1000, set: NOW - 9000 };

describe("alerts in the app", () =>
{
	beforeEach(() =>
	{
		vi.stubGlobal("window", { Capacitor: { isNativePlatform: () => true } });
		vi.stubGlobal("document", { visibilityState: "visible" });
		Object.values(native).forEach(mock => mock.mockClear());
	});
	afterEach(() => vi.unstubAllGlobals());

	it("asks once a run, also when two are set at once (owner: the offer came twice)", async () =>
	{
		const alerts = await fresh();
		const ask = vi.fn(() => false);
		await Promise.all([alerts.countdownSet(ask), alerts.countdownSet(ask)]);
		await alerts.countdownSet(ask);
		expect(native.requestPermissions).toHaveBeenCalledTimes(1);
		expect(ask).toHaveBeenCalledTimes(1);
		expect(native.changeExactNotificationSetting).not.toHaveBeenCalled();
		const again = await fresh();    // the next start
		await again.countdownSet(() => true);
		expect(native.changeExactNotificationSetting).toHaveBeenCalledTimes(1);
	});

	it("hands the countdowns to come to Android as soon as they change", async () =>
	{
		const alerts = await fresh();
		await alerts.sync([tea, past], NOW);
		expect(native.cancel).toHaveBeenCalledWith({ notifications: [{ id: 1 }, { id: 2 }] });    // the old ones first
		const scheduled = (native.schedule.mock.calls[0] as unknown as [{ notifications: { id: number; title: string; schedule: { at: Date } }[] }])[0].notifications;
		expect(scheduled.map(item => [item.id, item.title])).toEqual([[1, 'Timer 5m "tea" done']]);
		expect(scheduled[0].schedule.at.getTime()).toBe(tea.due);
	});

	it("the open app takes one back just before it is due, and rings itself", async () =>
	{
		const alerts = await fresh();
		await alerts.sync([tea], NOW);
		native.cancel.mockClear();
		await alerts.beforeDue([tea], tea.due - 5000);
		expect(native.cancel).not.toHaveBeenCalled();
		await alerts.beforeDue([tea], tea.due - 1000);
		expect(native.cancel).toHaveBeenCalledWith({ notifications: [{ id: 1 }] });
		await alerts.beforeDue([tea], tea.due - 500);
		expect(native.cancel).toHaveBeenCalledTimes(1);
	});

	it("an app away keeps Android's", async () =>
	{
		vi.stubGlobal("document", { visibilityState: "hidden" });
		const alerts = await fresh();
		await alerts.sync([tea], NOW);
		native.cancel.mockClear();
		await alerts.beforeDue([tea], tea.due - 1000);
		expect(native.cancel).not.toHaveBeenCalled();
	});
});

describe("alerts in a browser", () =>
{
	it("do nothing", async () =>
	{
		vi.stubGlobal("window", {});
		const alerts = await fresh();
		await alerts.countdownSet(() => true);
		await alerts.sync([tea]);
		await alerts.beforeDue([tea]);
		expect(native.checkPermissions).not.toHaveBeenCalled();
		expect(native.schedule).not.toHaveBeenCalled();
		vi.unstubAllGlobals();
	});
});
