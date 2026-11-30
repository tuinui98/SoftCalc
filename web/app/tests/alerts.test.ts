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
// The app's own plugin for exact ones (ExactAlarmsPlugin.java), a proxy too
const exact = {
	set: vi.fn(async (_options: { alarms: { id: number; at: number; title: string }[] }) => ({ set: 0 })),
	cancel: vi.fn(async (_options: { ids: number[] }) => undefined),
};
const exactProxy = new Proxy(exact, {
	get: (target, name) => name in target ? target[name as keyof typeof exact] : () => new Promise(() => undefined),
});
vi.mock("@capacitor/core", () => ({ registerPlugin: () => exactProxy }));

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
		Object.values(exact).forEach(mock => mock.mockClear());
		native.checkExactNotificationSetting.mockImplementation(async () => ({ exact_alarm: "denied" }));
		native.checkPermissions.mockImplementation(async () => ({ display: "granted" }));
	});
	afterEach(() => vi.unstubAllGlobals());

	it("asks once a run, also when two are set at once (owner: the offer came twice)", async () =>
	{
		native.checkPermissions.mockImplementation(async () => ({ display: "prompt" }));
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
		expect(scheduled.map(item => [item.id, item.title])).toEqual([[alerts.idOf(tea), 'Timer 5m "tea" done']]);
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
		expect(native.cancel).toHaveBeenCalledWith({ notifications: [{ id: alerts.idOf(tea) }] });
		await alerts.beforeDue([tea], tea.due - 500);
		expect(native.cancel).toHaveBeenCalledTimes(1);
	});

	it("an exact one goes to the app's plugin, the rest stay notifications (owner 2026-11-30)", async () =>
	{
		native.checkExactNotificationSetting.mockImplementation(async () => ({ exact_alarm: "granted" }));
		const alerts = await fresh();
		const egg: Countdown = { ...tea, name: "egg", due: NOW + 60_000, exact: true };
		await alerts.sync([tea, egg], NOW);
		expect(exact.set).toHaveBeenCalledWith({ alarms: [{ id: alerts.idOf(egg), at: egg.due, title: 'Timer 5m "egg" done', body: expect.any(String) }] });
		const scheduled = (native.schedule.mock.calls[0] as unknown as [{ notifications: { title: string }[] }])[0].notifications;
		expect(scheduled.map(item => item.title)).toEqual(['Timer 5m "tea" done']);
		await alerts.beforeDue([tea, egg], egg.due - 1000);    // the open app rings it itself
		expect(exact.cancel).toHaveBeenCalledWith({ ids: [alerts.idOf(egg)] });
	});

	it("a sync on the second one is due leaves that one to Android (owner 2026-11-30, emulator)", async () =>
	{
		const alerts = await fresh();
		native.getPending.mockImplementationOnce(async () => ({ notifications: [
			{ id: 7, schedule: { at: new Date(NOW + 200).toString() } },
			{ id: 8, schedule: { at: new Date(NOW + 60_000).toString() } },
		] } as never));
		await alerts.sync([tea], NOW);
		expect(native.cancel).toHaveBeenCalledWith({ notifications: [{ id: 8 }] });
	});

	it("ids stay the same for a countdown and differ between two", async () =>
	{
		const alerts = await fresh();
		expect(alerts.idOf({ ...tea })).toBe(alerts.idOf(tea));
		expect(alerts.idOf({ ...tea, due: tea.due + 1 })).not.toBe(alerts.idOf(tea));
		expect(alerts.idOf(tea)).toBeGreaterThan(0);
	});

	it("an exact one while Alarms & reminders is off: a plain notification, and the plugin's list emptied", async () =>
	{
		const alerts = await fresh();
		const egg: Countdown = { ...tea, exact: true };
		await alerts.sync([egg], NOW);
		expect(exact.set).toHaveBeenCalledWith({ alarms: [] });
		expect(native.schedule).toHaveBeenCalledTimes(1);
		// asked for exact, the plugin would open the setting itself on each schedule
		const scheduled = (native.schedule.mock.calls[0] as unknown as [{ notifications: { isExactNotification: boolean }[] }])[0].notifications;
		expect(scheduled[0].isExactNotification).toBe(false);
	});

	it("the plugin refuses: a plain notification", async () =>
	{
		native.checkExactNotificationSetting.mockImplementation(async () => ({ exact_alarm: "granted" }));
		exact.set.mockImplementationOnce(async () => { throw new Error("not_allowed"); });
		const alerts = await fresh();
		await alerts.sync([{ ...tea, exact: true }], NOW);
		expect(native.schedule).toHaveBeenCalledTimes(1);
	});

	it("an exact one offers Alarms & reminders each time, after a Cancel too", async () =>
	{
		const alerts = await fresh();
		const ask = vi.fn(() => false);
		await alerts.countdownSet(ask, true);
		await alerts.countdownSet(ask, false);    // a plain one: once a run
		await alerts.countdownSet(ask, true);
		await alerts.countdownSet(ask, true);
		expect(ask).toHaveBeenCalledTimes(3);
	});

	it("waits for the leave to notify before scheduling, and asks again after a failure (owner 2026-11-30)", async () =>
	{
		native.checkPermissions.mockImplementation(async () => ({ display: "prompt" }));
		const alerts = await fresh();
		let allow: () => void = () => undefined;
		native.requestPermissions.mockImplementationOnce(() => new Promise(resolve => { allow = () => resolve({ display: "granted" }); }));
		const set = alerts.countdownSet(() => false);
		const synced = alerts.sync([tea], NOW);
		await new Promise(resolve => setTimeout(resolve, 10));
		expect(native.schedule).not.toHaveBeenCalled();    // not while Android asks
		native.checkPermissions.mockImplementation(async () => ({ display: "granted" }));
		allow();
		await Promise.all([set, synced]);
		expect(native.schedule).toHaveBeenCalledTimes(1);
		native.checkPermissions.mockImplementation(async () => ({ display: "prompt" }));

		const again = await fresh();
		native.requestPermissions.mockImplementationOnce(async () => { throw new Error("Notifications are not enabled on this device."); });
		await expect(again.countdownSet(() => false)).rejects.toThrow("not enabled");
		native.requestPermissions.mockClear();
		await again.countdownSet(() => false);
		expect(native.requestPermissions).toHaveBeenCalledTimes(1);    // asked again, not stuck
	});

	it("no leave to notify: nothing scheduled, so the plugin does not ask on its own", async () =>
	{
		native.checkPermissions.mockImplementation(async () => ({ display: "denied" }));
		const alerts = await fresh();
		await alerts.sync([tea], NOW);
		expect(native.schedule).not.toHaveBeenCalled();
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
