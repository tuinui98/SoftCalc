// alerts.ts - Android notifications for timers and alarms while the app is away (owner 2026-11-29)
//
// The page cannot ring while Android keeps the app in the background or
// has closed it, so when the app goes away every countdown still to come
// is handed to Android as a scheduled notification; when it comes back
// they are taken back, and the page's own sound and History line take
// over (a countdown done meanwhile shows as before). Only in the app
// (@capacitor/local-notifications); a browser does nothing here.
//
// A countdown set in the app asks once for leave to notify (Android 13+),
// and, when Android would not ring on time ("Alarms & reminders" off,
// Android 12+), offers that setting. Not now is kept until the app is
// next started (owner 2026-11-29).

import { LocalNotifications as native } from "@capacitor/local-notifications";
import type { Countdown } from "./timers";
import { inApp } from "./files";
import { title, at } from "./timers";

// The plugin is a proxy that answers any name, `then` too: it must never be what a promise
// resolves to, or the promise waits on a native `then` that never answers (owner 2026-11-29: the
// first test APK did nothing). It is used as it is, and only a void promise is awaited.
const CHANNEL = "timers";
let channel: Promise<void> | null = null;
let declined = false;    // "Not now" to Alarms & reminders, this run of the app
let asked = false;       // leave to notify asked this run
let problem: string | null = null;    // a failure while the app was away, told when it is back

// The Android app only; also false in the tests, which have no window
function app(): boolean
{
	return typeof window !== "undefined" && inApp();
}

function ready(): Promise<void>
{
	channel ??= native.createChannel({
		id: CHANNEL, name: "Timers and alarms", description: "A timer or an alarm is done",
		importance: 5, visibility: 1, vibration: true,
	}).catch(() => undefined);
	return channel;
}

// After a timer or an alarm is set: leave to notify, then ringing on time
export async function countdownSet(confirmAsk: (text: string) => boolean = text => window.confirm(text))
{
	if (!app())
		return;
	await ready();
	if (!asked)
	{
		asked = true;
		const leave = await native.checkPermissions();
		if (leave.display !== "granted")
			await native.requestPermissions();
	}
	if (declined)
		return;
	const exact = await native.checkExactNotificationSetting().catch(() => ({ exact_alarm: "granted" }));
	if (exact.exact_alarm === "granted")
		return;
	const text = "To ring on time while SoftCalc is in the background, Android needs \"Alarms & reminders\" "
		+ "turned on for SoftCalc. Open that setting now?";
	if (confirmAsk(text))
		await native.changeExactNotificationSetting();
	else
		declined = true;
}

// The app went away: Android rings for each countdown still to come
export async function handOver(countdowns: readonly Countdown[], now = Date.now())
{
	if (!app())
		return;
	try
	{
		await scheduleComing(countdowns, now);
	}
	catch (error)
	{
		problem = error instanceof Error ? error.message : String(error);
	}
}

async function scheduleComing(countdowns: readonly Countdown[], now: number)
{
	await ready();
	await takeBack();
	const coming = countdowns.filter(countdown => countdown.due > now);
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

// The app is back: the page rings again, so Android's are taken back
export async function takeBack()
{
	if (!app())
		return;
	await ready();
	const pending = await native.getPending();
	if (pending.notifications.length > 0)
		await native.cancel({ notifications: pending.notifications.map(item => ({ id: item.id })) });
}

// Wire it to the app's coming and going (App.svelte); report: a failure, for History
export function watchAppState(countdowns: () => readonly Countdown[], report: (text: string) => void)
{
	if (!app())
		return;
	const back = () => takeBack().catch(error => report(String(error)));
	void import("@capacitor/app").then(({ App }) =>
	{
		void App.addListener("appStateChange", ({ isActive }) =>
		{
			if (!isActive)
			{
				void handOver(countdowns());
				return;
			}
			void back();
			if (problem)
			{
				report(problem);
				problem = null;
			}
		});
	});
	void back();    // a start: any left from last time are the page's again
}
