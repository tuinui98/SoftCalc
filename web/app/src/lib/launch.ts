// launch.ts - The Scan QR shortcut (owner 2026-12-21): its link, and marks timing how fast the camera comes up
//
// The APK's long-press shortcut (android/app/src/main/res/xml/shortcuts.xml)
// opens the app on io.github.tuinui98.softcalc://qr/camera. A start from it
// opens the QR view's camera at once: no start screen, the engine later.
// While on, timeMark writes "SoftCalcTime name epoch-ms" to the APK's log
// (DisplayPlugin.mark; a release build keeps the console out of it), beside
// ScannerPlugin's camera lines, so a launch can be timed from adb.

import { registerPlugin } from "@capacitor/core";
import { inApp } from "./files";

const Display = registerPlugin<{ mark(options: { name: string; at: number }): Promise<void> }>("Display");

let timing = false;

export function isScanLink(url: string | null | undefined): boolean
{
	return !!url && /:\/\/qr\/camera(?:[/?#]|$)/.test(url);
}

// The link the APK was opened with; null in a browser or from the app icon
export async function launchLink(): Promise<string | null>
{
	if (!inApp())
		return null;
	try
	{
		const { App } = await import("@capacitor/app");
		return (await App.getLaunchUrl())?.url ?? null;
	}
	catch
	{
		return null;
	}
}

export function startTiming()
{
	timing = true;
}

export function timeMark(name: string)
{
	if (timing)
		void Display.mark({ name, at: Math.round(performance.timeOrigin + performance.now()) }).catch(() => {});
}
