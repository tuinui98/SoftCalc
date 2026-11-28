// alerts.test.ts - Android notifications for timers and alarms while the app is away (owner 2026-11-29)

import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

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

describe("alerts in the app", () =>
{
	beforeEach(() =>
	{
		vi.stubGlobal("window", { Capacitor: { isNativePlatform: () => true } });
		Object.values(native).forEach(mock => mock.mockClear());
	});
	afterEach(() => vi.unstubAllGlobals());

	it("asks leave to notify once, and offers Alarms & reminders until Not now", async () =>
	{
		const alerts = await fresh();
		const ask = vi.fn(() => false);
		await alerts.countdownSet(ask);
		await alerts.countdownSet(ask);
		expect(native.requestPermissions).toHaveBeenCalledTimes(1);
		expect(ask).toHaveBeenCalledTimes(1);    // Not now: kept until the app starts again
		expect(native.changeExactNotificationSetting).not.toHaveBeenCalled();
		const again = await fresh();    // the next start
		await again.countdownSet(() => true);
		expect(native.changeExactNotificationSetting).toHaveBeenCalledTimes(1);
	});

	it("hands the countdowns still to come to Android, and takes them back", async () =>
	{
		const alerts = await fresh();
		const now = new Date(2026, 10, 29, 10, 0, 0).getTime();
		await alerts.handOver([
			{ kind: "timer", label: "5m", name: "tea", due: now + 300_000, set: now },
			{ kind: "alarm", label: "29.11.2026 09:00:00", name: null, due: now - 1000, set: now - 9000 },
		], now);
		expect(native.cancel).toHaveBeenCalledWith({ notifications: [{ id: 1 }, { id: 2 }] });    // the old ones first
		const scheduled = (native.schedule.mock.calls[0] as unknown as [{ notifications: { title: string; schedule: { at: Date } }[] }])[0].notifications;
		expect(scheduled.map(item => item.title)).toEqual(['Timer 5m "tea" done']);
		expect(scheduled[0].schedule.at.getTime()).toBe(now + 300_000);
	});
});

describe("alerts in a browser", () =>
{
	it("do nothing", async () =>
	{
		vi.stubGlobal("window", {});
		const alerts = await fresh();
		await alerts.countdownSet(() => true);
		await alerts.handOver([]);
		expect(native.checkPermissions).not.toHaveBeenCalled();
		vi.unstubAllGlobals();
	});
});
