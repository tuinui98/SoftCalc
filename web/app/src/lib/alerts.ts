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

import { LocalNotifications as native } from "@capacitor/local-notifications";
import type { Countdown } from "./timers";
import { inApp } from "./files";
import { title, at } from "./timers";

// The plugin is a proxy that answers any name, `then` too: it must never be what a promise
// resolves to, or the promise waits on a native `then` that never answers (owner 2026-11-29: the
// first test APK did nothing). It is used as it is, and only void promises are awaited.
const CHANNEL = "timers";
const TAKE_BACK_MS = 1500;    // how long before it is due the open app takes a notification back
let channel: Promise<void> | null = null;
let asking: Promise<void> | null = null;    // the one permission round of this run
let queue: Promise<void> = Promise.resolve();    // syncs one after another
let ids = new Map<string, number>();    // countdown -> its notification
const takenBack = new Set<string>();

// The Android app only; also false in the tests, which have no window
function app(): boolean
{
	return typeof window !== "undefined" && inApp();
}

const key = (countdown: Countdown) => `${countdown.kind}|${countdown.set}|${countdown.due}`;

function ready(): Promise<void>
{
	channel ??= native.createChannel({
		id: CHANNEL, name: "Timers and alarms", description: "A timer or an alarm is done",
		importance: 5, visibility: 1, vibration: true,
	}).catch(() => undefined);
	return channel;
}

// After a timer or an alarm is set: leave to notify, then ringing on time; once a run
export function countdownSet(confirmAsk: (text: string) => boolean = text => window.confirm(text)): Promise<void>
{
	if (!app())
		return Promise.resolve();
	asking ??= askOnce(confirmAsk);
	return asking;
}

async function askOnce(confirmAsk: (text: string) => boolean)
{
	await ready();
	const leave = await native.checkPermissions();
	if (leave.display !== "granted")
		await native.requestPermissions();
	const exact = await native.checkExactNotificationSetting().catch(() => ({ exact_alarm: "granted" }));
	if (exact.exact_alarm === "granted")
		return;
	const text = "To ring on time while SoftCalc is in the background, Android needs \"Alarms & reminders\" "
		+ "turned on for SoftCalc. Open that setting now?";
	if (confirmAsk(text))
		await native.changeExactNotificationSetting();
}

// The countdowns changed: Android's notifications follow them (one sync at a time)
export function sync(countdowns: readonly Countdown[], now = Date.now()): Promise<void>
{
	if (!app())
		return Promise.resolve();
	const coming = countdowns.filter(countdown => countdown.due > now + TAKE_BACK_MS && !takenBack.has(key(countdown)))
		.map(countdown => ({ ...countdown }));
	queue = queue.catch(() => undefined).then(() => scheduleOnly(coming));
	return queue;
}

async function scheduleOnly(coming: Countdown[])
{
	await ready();
	const pending = await native.getPending();
	if (pending.notifications.length > 0)
		await native.cancel({ notifications: pending.notifications.map(item => ({ id: item.id })) });
	ids = new Map(coming.map((countdown, index) => [key(countdown), index + 1]));
	if (coming.length === 0)
		return;
	await native.schedule({
		notifications: coming.map((countdown, index) => ({
			id: index + 1,
			title: `${title(countdown)} done`,
			body: `Done at ${at(countdown.due, countdown.kind === "alarm")}`,
			channelId: CHANNEL,
			schedule: { at: new Date(countdown.due), allowWhileIdle: true },
			autoCancel: true,
		})),
	});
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
	soon.forEach(countdown => takenBack.add(key(countdown)));
	if (gone.length === 0)
		return Promise.resolve();
	queue = queue.catch(() => undefined).then(() => native.cancel({ notifications: gone.map(id => ({ id })) }));
	return queue;
}
