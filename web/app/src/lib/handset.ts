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

// A contact or event opened in the app that takes it: in the APK Contacts or Calendar at once; in a
// browser the share sheet (where a phone lists Contacts) when it can share files. Gives what was
// done: "opened", "shared", "cancelled", or null when neither can be done here (owner 2026-12-17)
export async function openFile(name: string, type: string, text: string): Promise<"opened" | "shared" | "cancelled" | null>
{
	if (inApp())
	{
		// Android's Contacts knows text/x-vcard better than text/vcard
		await Handset.openFile({ name, type: type === "text/vcard" ? "text/x-vcard" : type, text });
		return "opened";
	}
	const file = new File([text], name, { type });
	if (!canShareFile(file))
		return null;
	try
	{
		await navigator.share({ files: [file] });
		return "shared";
	}
	catch (error)
	{
		if (error instanceof DOMException && error.name === "AbortError")
			return "cancelled";
		throw error;
	}
}

// Whether this browser can share a file of this kind (Chrome on a phone can; most desktops cannot)
export function canShareFile(file: File = new File(["x"], "x.vcf", { type: "text/vcard" })): boolean
{
	return inApp() || (typeof navigator.canShare === "function" && navigator.canShare({ files: [file] }));
}
