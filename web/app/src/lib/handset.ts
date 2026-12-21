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
	share(options: { text?: string; image?: string; name?: string }): Promise<void>;
	joinWifi(options: { ssid: string; password: string; type: string; hidden: boolean }): Promise<{ result: string }>;
	takeShared(): Promise<{ text?: string }>;
	resolveLink(options: { url: string }): Promise<{ url: string }>;
	addListener(event: "shared", listener: (shared: { text: string }) => void): Promise<{ remove: () => Promise<void> }>;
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

// Share (owner 2026-12-21): a text, a PNG picture or both to another app. The APK through Android's share
// sheet (HandsetPlugin.share); a browser through navigator.share where it takes them. "shared", "cancelled"
// (the owner closed the sheet), or "unable" (this browser cannot share it)
export async function share(item: { text?: string; png?: Uint8Array; name?: string }): Promise<"shared" | "cancelled" | "unable">
{
	if (inApp())
	{
		let image: string | undefined;
		if (item.png)
		{
			let binary = "";
			for (let i = 0; i < item.png.length; i += 0x8000)
				binary += String.fromCharCode(...item.png.subarray(i, i + 0x8000));
			image = btoa(binary);
		}
		await Handset.share({ text: item.text, image, name: item.name });
		return "shared";
	}
	const data: ShareData = {};
	if (item.text)
		data.text = item.text;
	if (item.png)
		data.files = [new File([item.png as BlobPart], item.name ?? "SoftCalc-qr.png", { type: "image/png" })];
	if (!navigator.share || (navigator.canShare && !navigator.canShare(data)))
		return "unable";
	try
	{
		await navigator.share(data);
		return "shared";
	}
	catch (error)
	{
		return (error as Error).name === "AbortError" ? "cancelled" : "unable";
	}
}

// Join a Wi-Fi network the QR view read (owner 2026-12-21, W6): the APK only, through Android's own dialog
// (HandsetPlugin.joinWifi); type WPA, SAE (WPA3), WEP or nopass. "added", "known", "refused" or "settings"
export async function joinWifi(network: { ssid: string; password: string; type: string; hidden: boolean }): Promise<string>
{
	return (await Handset.joinWifi(network)).result;
}

// A text shared to SoftCalc from another app (owner 2026-12-21, W6; the APK): the one a cold start brought,
// then each one while it runs
export async function onShared(take: (text: string) => void): Promise<void>
{
	if (!inApp())
		return;
	await Handset.addListener("shared", shared => take(shared.text));
	const first = await Handset.takeShared();
	if (first.text)
		take(first.text);
}

// A short map link's full link, its redirects followed (the APK; a browser may not follow another site's)
export async function resolveLink(url: string): Promise<string | null>
{
	return inApp() ? (await Handset.resolveLink({ url })).url : null;
}
