// display.ts - Printing laid-out pages and a full screen code, in a browser and in the APK (web QR W5, owner 2026-12-21)
//
// Pages (SVG in mm, lib/qr/print.ts) go into one element at the end of the
// body that only print shows; @page gives the paper with no margin of its
// own, so a code prints at the size asked. A browser prints with
// window.print() (its dialog has Save as PDF); the APK's web view cannot, so
// DisplayPlugin.java opens Android's print dialog (a printer or Save as PDF).
// Full screen: a browser's Fullscreen API and a wake lock; in the APK the
// plugin takes the bars away, keeps the screen on and at full brightness.

import { registerPlugin } from "@capacitor/core";
import { inApp } from "./files";
import { PAPERS, type Paper } from "./qr/print";

interface DisplayPlugin
{
	print(options: { name: string; paper: string; landscape: boolean }): Promise<void>;
	bright(options: { on: boolean }): Promise<void>;
}

const Display = registerPlugin<DisplayPlugin>("Display");

const ROOT = "qr-print-pages";

function clearPages()
{
	document.querySelectorAll(`.${ROOT}, style[data-${ROOT}]`).forEach(e => e.remove());
}

// The pages printed: Android's dialog in the APK, the browser's otherwise
export async function printPages(pages: string[], paper: Paper, landscape: boolean, name: string)
{
	clearPages();
	const [w, h] = PAPERS[paper];
	const across = landscape ? h : w, down = landscape ? w : h;
	const css = document.createElement("style");
	css.setAttribute(`data-${ROOT}`, "");
	css.textContent = `
@media screen { .${ROOT} { display: none; } }
@media print
{
	@page { size: ${across}mm ${down}mm; margin: 0; }
	html, body { margin: 0 !important; padding: 0 !important; background: #fff !important; height: auto !important;
		overflow: visible !important; }
	body > *:not(.${ROOT}) { display: none !important; }
	.${ROOT} { -webkit-print-color-adjust: exact; print-color-adjust: exact; }
	.${ROOT} > div { width: ${across}mm; height: ${down - 0.5}mm; overflow: hidden; break-after: page; }
	.${ROOT} > div:last-child { break-after: auto; }
	.${ROOT} svg { display: block; }
}`;
	const root = document.createElement("div");
	root.className = ROOT;
	root.innerHTML = pages.map(page => `<div>${page}</div>`).join("");
	document.head.appendChild(css);
	document.body.appendChild(root);
	if (inApp())
	{
		// the dialog draws the page while it is open: the pages stay until the next print
		await Display.print({ name, paper, landscape });
		return;
	}
	// a browser's Save as PDF names the file after the page's title
	const title = document.title;
	document.title = name;
	window.addEventListener("afterprint", () =>
	{
		document.title = title;
		clearPages();
	}, { once: true });
	window.print();
}

// A page as a PNG at dpi dots an inch
export async function pagePng(page: string, widthMm: number, heightMm: number, dpi = 300): Promise<Uint8Array>
{
	const url = URL.createObjectURL(new Blob([page], { type: "image/svg+xml" }));
	try
	{
		const image = new Image();
		image.src = url;
		await image.decode();
		const canvas = document.createElement("canvas");
		canvas.width = Math.round(widthMm / 25.4 * dpi);
		canvas.height = Math.round(heightMm / 25.4 * dpi);
		const g = canvas.getContext("2d")!;
		g.fillStyle = "#fff";
		g.fillRect(0, 0, canvas.width, canvas.height);
		g.drawImage(image, 0, 0, canvas.width, canvas.height);
		const blob = await new Promise<Blob | null>(resolve => canvas.toBlob(resolve, "image/png"));
		if (!blob)
			throw new Error("the page could not be drawn");
		return new Uint8Array(await blob.arrayBuffer());
	}
	finally
	{
		URL.revokeObjectURL(url);
	}
}

let lock: { release(): Promise<void> } | null = null;

// Full screen on or off for an element: the bars away, the screen kept on (and bright in the APK)
export async function fullScreen(element: HTMLElement | null, on: boolean)
{
	if (inApp())
	{
		try
		{
			await Display.bright({ on });
		}
		catch
		{
			// an older APK without the plugin: the code is still shown over the page
		}
		return;
	}
	try
	{
		if (on)
		{
			await element?.requestFullscreen?.();
			const wake = (navigator as Navigator & { wakeLock?: { request(kind: "screen"): Promise<{ release(): Promise<void> }> } }).wakeLock;
			lock = await wake?.request("screen") ?? null;
		}
		else
		{
			if (document.fullscreenElement)
				await document.exitFullscreen();
			await lock?.release();
			lock = null;
		}
	}
	catch
	{
		// refused (no gesture, an iframe): the code is still shown over the page
	}
}
