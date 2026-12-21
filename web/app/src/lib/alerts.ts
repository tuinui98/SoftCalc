// alerts.ts - Android notifications for timers and alarms while the app is away (owner 2026-11-29)
//
// The page cannot ring while Android keeps the app in the background or
// has closed it, and its JavaScript may stop the moment the app goes
// away, so every countdown is handed to Android as a scheduled
// notification as soon as it is set, changed or cancelled (sync). While
// the app is open its tick takes each one back a moment before it is
// due (beforeDue) and rings itself, so nothing rings twice. Only in the
// app (@capacitor/local-notifications); a browser does nothing here.
//
// A countdown set in the app asks once for leave to notify (Android 13+),
// and, when Android would not ring on time ("Alarms & reminders" off,
// Android 12+), offers that setting once a run of the app: after Cancel,
// or after opening it, not again until the app is next started
// (owner 2026-11-29: the first version could offer it twice at once).
//
// Every countdown goes to the app's own plugin (ExactAlarmsPlugin.java:
// AlarmManager.setAlarmClock, on the second with the screen off too): owner
// 2026-12-22, an iQOO on its default background setting held plain ones back
// until the app was opened, exact ones rang on time. Setting one while
// Alarms & reminders is off always offers that setting, after a Cancel too;
// while it stays off, they ring as plain notifications.

import { registerPlugin } from "@capacitor/core";
import { LocalNotifications as native } from "@capacitor/local-notifications";
import type { Countdown } from "./timers";
import { inApp } from "./files";
import { title, at } from "./timers";

interface ExactAlarmsPlugin
{
	set(options: { alarms: { id: number; at: number; title: string; body: string; live: string }[] }): Promise<{ set: number }>;
	cancel(options: { ids: number[] }): Promise<void>;
}

// The plugins are proxies that answer any name, `then` too: one must never be what a promise
// resolves to, or the promise waits on a native `then` that never answers (owner 2026-11-29: the
// first test APK did nothing). They are used as they are, and only their calls' promises are awaited.
const exactAlarms = registerPlugin<ExactAlarmsPlugin>("ExactAlarms");
const CHANNEL = "timers";
const TAKE_BACK_MS = 1500;    // how long before it is due the open app takes a notification back
let channel: Promise<void> | null = null;
let asking: Promise<void> | null = null;    // the permission round of this run, then each exact offer
let queue: Promise<void> = Promise.resolve();    // syncs one after another
let ids = new Map<string, number>();    // countdown -> its notification
let exactIds = new Map<string, number>();    // countdown -> its exact alarm
const takenBack = new Set<string>();

// The Android app only; also false in the tests, which have no window
function app(): boolean
{
	return typeof window !== "undefined" && inApp();
}

const key = (countdown: Countdown) => `${countdown.kind}|${countdown.set}|${countdown.due}`;

// A countdown's own id (FNV-1a of its key, 1 to 2^31-1): the same over syncs, so one about to ring is
// left alone and a new one never takes its id
export function idOf(countdown: Countdown): number
{
	let hash = 0x811c9dc5;
	for (const char of key(countdown))
		hash = Math.imul(hash ^ char.charCodeAt(0), 0x01000193) >>> 0;
	return (hash % 0x7ffffffe) + 1;
}

function ready(): Promise<void>
{
	channel ??= native.createChannel({
		id: CHANNEL, name: "Timers and alarms", description: "A timer or an alarm is done",
		importance: 5, visibility: 1, vibration: true,
	}).catch(() => undefined);
	return channel;
}

// After a timer or an alarm is set: leave to notify once a run, then ringing on time
// each time while the setting is off (owner 2026-11-30, all of them since 2026-12-22)
export function countdownSet(confirmAsk: (text: string) => boolean = text => window.confirm(text)): Promise<void>
{
	if (!app())
		return Promise.resolve();
	if (asking === null)
	{
		// failed (the leave not given): asked again with the next one, not stuck until a restart
		const round: Promise<void> = askOnce(confirmAsk).catch(error =>
		{
			if (asking === round)
				asking = null;
			throw error;
		});
		asking = round;
		return round;
	}
	asking = asking.catch(() => undefined).then(() => offerExact(confirmAsk));    // one offer at a time
	return asking;
}

async function askOnce(confirmAsk: (text: string) => boolean)
{
	await ready();
	const leave = await native.checkPermissions();
	if (leave.display !== "granted")
		await native.requestPermissions();
	await offerExact(confirmAsk);
}

async function offerExact(confirmAsk: (text: string) => boolean)
{
	if (await exactAllowed())
		return;
	const text = "To ring on time while SoftCalc is in the background, Android needs \"Alarms & reminders\" "
		+ "turned on for SoftCalc. Open that setting now?";
	if (confirmAsk(text))
		await native.changeExactNotificationSetting();
}

async function exactAllowed(): Promise<boolean>
{
	const exact = await native.checkExactNotificationSetting().catch(() => ({ exact_alarm: "granted" }));
	return exact.exact_alarm === "granted";
}

// The countdowns changed: Android's notifications follow them (one sync at a time)
export function sync(countdowns: readonly Countdown[], now = Date.now()): Promise<void>
{
	if (!app())
		return Promise.resolve();
	const coming = countdowns.filter(countdown => countdown.due > now + TAKE_BACK_MS && !takenBack.has(key(countdown)))
		.map(countdown => ({ ...countdown }));
	// after the permission round: the plugin's schedule asks for leave too, and two asks at once
	// failed both (owner 2026-11-30, iQOO and Lenovo: Allow, then "Notifications are not enabled")
	queue = queue.catch(() => undefined).then(() => asking?.catch(() => undefined)).then(() => scheduleOnly(coming, now));
	return queue;
}

async function scheduleOnly(coming: Countdown[], now: number)
{
	await ready();
	if ((await native.checkPermissions()).display !== "granted")
		return;    // no leave to notify: nothing to hand over, and no second ask from the plugin
	// Those to come go and are set again; one about to ring stays (owner 2026-11-30, emulator: with
	// the app away its page still ticks, and a sync on the second the next one was due cancelled
	// that one before Android showed it)
	const pending = await native.getPending();
	const future = pending.notifications.filter(item => !(new Date(String(item.schedule?.at ?? "")).getTime() <= now + TAKE_BACK_MS));
	if (future.length > 0)
		await native.cancel({ notifications: future.map(item => ({ id: item.id })) });
	// all to the app's plugin (the whole list, none too); refused or not allowed: plain ones
	const allowed = coming.length === 0 || await exactAllowed();
	const exact = allowed ? [...coming] : [];
	const alarms = exact.map(countdown => ({ id: idOf(countdown), at: countdown.due, ...texts(countdown), live: title(countdown) }));
	const handed = await exactAlarms.set({ alarms }).then(() => true, () => false);
	exactIds = handed ? new Map(exact.map(countdown => [key(countdown), idOf(countdown)])) : new Map();
	const plain = coming.filter(countdown => !exactIds.has(key(countdown)));
	ids = new Map(plain.map(countdown => [key(countdown), idOf(countdown)]));
	if (plain.length === 0)
		return;
	await native.schedule({
		notifications: plain.map(countdown => ({
			id: idOf(countdown),
			...texts(countdown),
			channelId: CHANNEL,
			schedule: { at: new Date(countdown.due), allowWhileIdle: true },
			// Not allowed: inexact from the start. Asked for exact, the plugin itself opens Alarms &
			// reminders on each schedule (owner 2026-11-30, emulator: after a Cancel, at every sync)
			isExactNotification: allowed,
			autoCancel: true,
		})),
	});
}

function texts(countdown: Countdown)
{
	return { title: `${title(countdown)} done`, body: `Done at ${at(countdown.due, countdown.kind === "alarm")}` };
}

// The open app's tick: a countdown about to be due rings in the page, so Android's is taken back
export function beforeDue(countdowns: readonly Countdown[], now = Date.now()): Promise<void>
{
	if (!app() || (typeof document !== "undefined" && document.visibilityState !== "visible"))
		return Promise.resolve();
	const soon = countdowns.filter(countdown => countdown.due - now <= TAKE_BACK_MS && !takenBack.has(key(countdown)));
	if (soon.length === 0)
		return Promise.resolve();
	const gone = soon.map(countdown => ids.get(key(countdown))).filter((id): id is number => id !== undefined);
	const goneExact = soon.map(countdown => exactIds.get(key(countdown))).filter((id): id is number => id !== undefined);
	soon.forEach(countdown => takenBack.add(key(countdown)));
	if (gone.length === 0 && goneExact.length === 0)
		return Promise.resolve();
	queue = queue.catch(() => undefined).then(async () =>
	{
		if (gone.length > 0)
			await native.cancel({ notifications: gone.map(id => ({ id })) });
		if (goneExact.length > 0)
			await exactAlarms.cancel({ ids: goneExact });
	});
	return queue;
}
