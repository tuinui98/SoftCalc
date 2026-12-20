// handset.ts - Reading the clipboard (a picture or text) and a short vibration, in a browser and in the APK
//
// A browser reads the clipboard through navigator.clipboard (it may ask once)
// and vibrates through navigator.vibrate (Chrome may not: on a vivo phone the
// system drops it). The APK's web view refuses both, so there the app's own plugin
// (HandsetPlugin.java) does them (owner 2026-12-17, web QR W1).

import { registerPlugin } from "@capacitor/core";
import { inApp } from "./files";

interface HandsetPlugin
{
	readClipboard(): Promise<{ text?: string; image?: string; type?: string }>;
	vibrate(options: { millis: number }): Promise<void>;
	openFile(options: { name: string; type: string; text: string }): Promise<void>;
}

const Handset = registerPlugin<HandsetPlugin>("Handset");

// What the clipboard holds: a picture, a text, or nothing; "refused" when it may not be read
export type Clipped = { picture: Blob } | { text: string } | { nothing: true } | { refused: true };

export async function readClipboard(): Promise<Clipped>
{
	if (inApp())
	{
		try
		{
			const got = await Handset.readClipboard();
			if (got.image)
			{
				const bytes = Uint8Array.from(atob(got.image), c => c.charCodeAt(0));
				return { picture: new Blob([bytes], { type: got.type ?? "image/png" }) };
			}
			return got.text ? { text: got.text } : { nothing: true };
		}
		catch
		{
			return { refused: true };
		}
	}
	try
	{
		if (navigator.clipboard?.read)
		{
			for (const item of await navigator.clipboard.read())
			{
				const type = item.types.find(t => t.startsWith("image/"));
				if (type)
					return { picture: await item.getType(type) };
			}
		}
		const text = await navigator.clipboard.readText();
		return text ? { text } : { nothing: true };
	}
	catch
	{
		return { refused: true };
	}
}

// A short vibration: in the APK the system's haptic feedback (see HandsetPlugin.java)
export function vibrate(millis: number)
{
	if (inApp())
		void Handset.vibrate({ millis }).catch(() => undefined);
	else
		navigator.vibrate?.(millis);
}

// A pattern (on, off, on, ...) in milliseconds. A browser plays it as given; in the APK each "on" is one
// system haptic at its start (about 60-100 ms each, the system's own length), as vivo drops an app's own
// vibration (owner 2026-12-20: the timer's alert did not vibrate in the APK)
export function vibratePattern(pattern: number[])
{
	if (!inApp())
	{
		navigator.vibrate?.(pattern);
		return;
	}
	let at = 0;
	pattern.forEach((millis, i) =>
	{
		if (i % 2 === 0)
			setTimeout(() => vibrate(millis), at);
		at += millis;
	});
}

// A contact or event opened in the app that takes it: in the APK, Contacts or Calendar at once.
// A phone browser's share sheet was tried and refused: Chrome shares only some file kinds (pictures,
// sound, video, PDF, text) and says "Permission denied" for .vcf (owner 2026-12-17), so a browser
// keeps Save only
export async function openFile(name: string, type: string, text: string): Promise<boolean>
{
	if (!inApp())
		return false;
	// Android's Contacts knows text/x-vcard better than text/vcard
	await Handset.openFile({ name, type: type === "text/vcard" ? "text/x-vcard" : type, text });
	return true;
}
