<!-- QrView.svelte - ⋮ > QR code: a text as a QR code, and codes read from the camera or a picture
     (owner 2026-12-16: web QR plan, round W1; the desktop's QR & Barcode window).
     The code is drawn from the text box as it is typed (level M, else L, as the desktop). Opened
     from a History line, Result / Line / Line = result choose what goes in. Camera reads codes
     from the back camera until one is found; Picture reads a picture file; Clipboard takes the
     clipboard's text or picture where the browser lets it. A code read shows what it holds, with
     its own button (Open link, Call, Message, E-mail, Map), the Wi-Fi password to copy, or Add to
     definitions for a `:qr defs` text; several codes in a picture are listed to choose from.
     Nothing is opened or joined by reading. Save keeps PNG and SVG; Copy the text.
     Code (a fold under the text, web QR W3, owner 2026-12-20): QR with level, version, mask and its
     penalty table and weights; 1D and 2D barcodes with kind, height, Data Matrix shape and Turned.
     A code read is drawn again as its kind. -->
<script lang="ts">
	import { onDestroy, onMount, tick, untrack } from "svelte";
	import type { Calculator } from "../lib/calc";
	import { copySecret, copyText } from "../lib/clipboard";
	import { joinWifi, openFile, readClipboard, share, vibrate } from "../lib/handset";
	import { exportNames } from "../lib/transfer";
	import { inApp, pickFiles, saveFiles } from "../lib/files";
	import { Scanner, type NativeFrame, type Place } from "../lib/qr/scanner";
	import { cameraChoices, isBack, keepCamera, keepMirror, keptMirror, lastCamera, type CameraChoice } from "../lib/qr/cameras";
	import type { PluginListenerHandle } from "@capacitor/core";
	import { loadLog, loadTiming, logText, saveLog, saveTiming, stamp, type ScanRead } from "../lib/qr/scanlog";
	import { tapOn } from "../lib/repeat";
	import { draw, frame, make, read, STANDARD_WEIGHTS, type QrCode, type QrMade } from "../lib/qr/code";
	import { KINDS, fromName, kindOf as barcodeKind, makeBarcode } from "../lib/qr/barcode";
	import { loadPrefs, savePrefs, type CodeGroup } from "../lib/qr/prefs";
	import { brief, kind, kindOf, type AsRead, type QrFound } from "../lib/qr/kind";
	import { definitions, fileOf, opener, searchHref, type QrStart } from "../lib/qr/actions";
	import { FORMS, LINK, MAKERS, PROMPTPAY, WIFI, makerFor, type FieldValue, type Maker } from "../lib/qr/makers";
	import { readFields, type QrEdit } from "../lib/qr/fields";
	import QrMakeSheet from "./QrMakeSheet.svelte";
	import { FONTS, FRAMES, MAX_STICKERS, PALETTES, PARTS, SHAPES, applyPalette, canvas2d, captionOf, colourWarning, draw as drawArt, svgCanvas,
		isPlain, kindIcon, layout as artLayout, loadStyle, partAt, pictures, place as placeSticker, saveStyle, stickerAt, stickerBox, tinted,
		PLAIN, checked, type Logo, type Part as StylePart, type Pictures, type QrStyle, type Sticker, type Words } from "../lib/qr/art";
	import { deleteSaved, exportText, importText, loadSaved, newId, putSaved, type SavedCode } from "../lib/qr/saved";
	import { checkedPrint, codesFor, loadPrint, pageSvgs, pictureMm, plan, planText, savePrint, PAPERS, type Plan } from "../lib/qr/print";
	import { fullScreen, pagePng, printPages } from "../lib/display";
	import { sheetCell, sheetItems, wantsIcons } from "../lib/qr/sheet";
	import { timeMark } from "../lib/launch";

	let { calc, start, onclose, oninsert, inner = $bindable(0) }: {
		calc: Calculator;
		start: QrStart;
		onclose: () => void;
		oninsert: (text: string) => void;
		inner?: number;    // layers open over the page: Back closes the top one first (closeInner)
	} = $props();

	const tap = (button: HTMLElement, act: () => void) => ({ destroy: tapOn(button, () => act()) });

	// svelte-ignore state_referenced_locally
	const line = start.line ?? null;
	type Part = "result" | "line" | "both";
	// svelte-ignore state_referenced_locally
	let part: Part = $state(line?.result !== null && line?.result !== undefined ? "result" : "line");
	let text = $state("");
	let made: QrMade | null = $state(null);
	let info = $state("");
	let infoBad = $state(false);
	let found: QrFound[] = $state([]);
	let chosen: QrFound | null = $state(null);
	// a code read is drawn from its own modules with its own settings until the text box is touched
	// or a setting changed (owner 2026-12-20); readDiff: SoftCalc's own at those settings against it
	let asRead: AsRead | null = $state(null);
	let readDiff: number | null = $state(null);    // modules that differ; -1 another size
	let readFrom = $state("");
	let showPassword = $state(false);
	let scanning = $state(false);
	let canvas: HTMLCanvasElement;
	// Style (W4a, owner 2026-12-21): the desktop's colours, shapes, frame, caption and logo; kept between visits
	let style: QrStyle = $state(loadStyle());
	let styleOpen = $state(false);
	let logOpen = $state(false);
	let stylePart: StylePart = $state("dot");    // the part a colour goes to: tap it on the code or in the list
	let logo: Logo | null = $state(null);
	let styleWarn: string | null = $state(null);    // the styled code does not read, or its colours are hard to read
	let styleTicket = 0, paintTicket = 0;
	let ready: Pictures = new Map();    // icons and pictures decoded for the canvas
	let icons: typeof import("../lib/qr/icons") | null = $state(null);
	let iconWeight: "fill" | "regular" = $state("fill");
	let iconsOpen = $state(false);
	let chosenSticker = $state(-1);    // the decoration picked on the code
	const touches = new Map<number, [number, number]>();
	let grip: { gap: number; size: number; dx: number; dy: number; moved: boolean } | null = null;
	let stickerInput: HTMLInputElement;
	// Saved codes (W4c)
	let savedOpen = $state(false);
	let savedList: SavedCode[] = $state([]);
	let savedQuery = $state("");
	let savedNote = $state("");
	let openedId: string | null = $state(null);    // the kept code shown now, for Update
	let previewId: string | null = $state(null);    // the kept code tapped in Saved, shown before Open
	let previewSvg = $state("");
	// Update shows only when the open kept code differs from what is kept (owner 2026-12-21)
	let keptKey = $state("");
	const shownKey = $derived(openedId ? JSON.stringify({ ...currentCode("", "", ""), modified: "" }) : "");
	const changed = $derived(!!openedId && keptKey !== "" && shownKey !== keptKey && savedList.some(c => c.id === openedId));
	let renaming: string | null = $state(null);
	let ask: { act: "new" | "update" | "delete"; words: string; code?: SavedCode } | null = $state(null);
	// Print and full screen (W5)
	let printOpen = $state(false);
	let printPrefs = $state(loadPrint());
	let printPlan: Plan | null = $state(null);
	let printPagesMade: string[] = $state([]);
	let printPage = $state(0);
	let printText = $state("");
	let printNote = $state("");
	let printTicket = 0;
	// Print several saved codes on one sheet: copies by code id; null the one code shown
	let sheetCopies: Record<string, number> | null = $state(null);
	// the codes the pages were laid from, so Print draws them again with their own ids
	let printBuilt: { codes: QrCode[]; picture: (code: QrCode) => string; sizeOf?: (code: QrCode) => { w: number; h: number } } | null = null;
	let fullOpen = $state(false);
	let fullView: HTMLDivElement | undefined = $state();
	let fullCanvas: HTMLCanvasElement | undefined = $state();
	const savedShown = $derived(savedList.filter(c => !savedQuery.trim()
		|| (c.name + "\n" + c.text).toLowerCase().includes(savedQuery.trim().toLowerCase())));
	let logoInput: HTMLInputElement;
	const SWATCHES = ["#000000", "#FFFFFF", "#374151", "#9CA3AF", "#1E3A8A", "#1D4ED8", "#0E7490", "#14532D", "#15803D",
		"#65A30D", "#CA8A04", "#C2410C", "#B91C1C", "#BE185D", "#701A75", "#6D28D9", "#3E2723", "#FFF8E1"];
	let video: HTMLVideoElement | undefined = $state();
	let stream: MediaStream | null = null;
	let scanTimer: ReturnType<typeof setTimeout> | undefined;
	let focusAt: { x: number; y: number } | null = $state(null);    // the ring where the camera was tapped
	let focusTimer: ReturnType<typeof setTimeout> | undefined;
	let zoom: number | null = $state(null);    // the camera's zoom when it has one, set by a pinch
	const fingers = new Map<number, { x: number; y: number }>();
	let pinch: { gap: number; zoom: number } | null = null;
	let gestureMoved = false;    // two fingers or a drag: no focus when the fingers lift
	let torch: boolean | null = $state(null);    // the camera's light on or off; null when it has none
	let cameras: CameraChoice[] = $state([]);    // the browser's; the APK's own button is in ScannerPlugin.java
	let cameraId = $state("");
	let mirrored = $state(false);    // shown as in a mirror: a camera that faces the user, or as the button left it
	const NO_FOCUS = "This camera does not focus on a tap: move the code nearer or farther";
	let switching = false;
	let frameSize = $state({ w: 0, h: 0 });    // the camera's picture, for the box drawn on it
	const readBox = $derived.by(() =>
	{
		const { w, h } = frameSize;
		if (!w || !h)
			return null;
		const side = cropSide(w, h);
		// the picture is shown as a square cut from its middle (the whole width when upright)
		const shown = Math.min(w, h);
		return { width: side / shown * 100, height: side / shown * 100 };
	});
	let timing = $state(loadTiming());    // keep reading after a find and log each new read
	let scanLog: ScanRead[] = $state(loadLog());
	let started = 0, lastRead = 0, framesSince = 0, msSince = 0;
	const seenAt = new Map<string, number>();    // timing: each code's text, last seen (performance.now)
	const SEEN_FOR = 3000;    // ms: a code seen again within this is not a new read
	let framesTried = 0;
	// the APK's own camera (scanner.ts): CameraX laid over the page's square, read by zxing-cpp
	const nativeCamera = inApp();
	let lens: HTMLDivElement | undefined = $state();
	let head: HTMLDivElement | undefined = $state();
	let nativeCodes: PluginListenerHandle | null = null;
	let nativeSwitched: PluginListenerHandle | null = null;
	let nativeNoFocus: PluginListenerHandle | null = null;
	let placing = 0;    // every other camera frame is also read turned over (light-on-dark codes)
	let drawTimer: ReturnType<typeof setTimeout> | undefined;
	let drawing = 0;
	let placeStart: FieldValue[] | null = $state(null);    // a shared place, the Place form's first value
	let maker: Maker | null = $state(null);    // the form open (Link, Wi-Fi, PromptPay, Make's kinds)
	let menu: "make" | "convert" | "share" | null = $state(null);
	let editing: { values: FieldValue[]; edit: QrEdit } | null = $state(null);    // Edit: the form filled in
	// the tap that opened the view (the menu's QR code) must not land on a field under the finger: with
	// the Code fold open it focused N1 and raised the keyboard (owner 2026-12-20); taps wait 400 ms
	let settled = $state(false);
	// Code fold open on an upright screen: the code at half the width and the text box (1-2 lines) stay
	// at the top while the settings scroll under them (owner 2026-12-20)
	let sideHeight = $state(0);
	// Code settings (W3): kept between visits but for version and mask (the mask goes back to Auto for a new text)
	let prefs = $state(loadPrefs());
	let version: number | null = $state(null);
	let mask: number | null = $state(null);
	let note: string | null = $state(null);    // a barcode's word on its text: "check digit 7 added"
	let drawnText = "";
	const LEVELS: [string, string][] = [["auto", "Auto (M, else L)"], ["L", "L  7%"], ["M", "M 15%"], ["Q", "Q 25%"], ["H", "H 30%"]];
	const groupKinds = $derived(KINDS.filter(k => k.is2D === (prefs.group === "2d")));
	const format = $derived(prefs.group === "1d" ? prefs.kind1D : prefs.group === "2d" ? prefs.kind2D : "QR_CODE");
	const tall = $derived.by(() =>
	{
		const shown = (made as QrMade | null)?.code;    // a wide barcode by its width, a turned one by its height
		return shown ? frame(shown).height > frame(shown).width : false;
	});
	const wide = $derived.by(() =>
	{
		const shown = (made as QrMade | null)?.code;    // a 1D code wider than a QR code's box
		return shown ? frame(shown).width > 1.5 * frame(shown).height : false;
	});
	const summary = $derived((asRead ? "as read, " : "") + (prefs.group === "qr"
		? `QR, level ${prefs.level === "auto" ? "Auto" : prefs.level}${version !== null ? `, version ${version}` : ""}${mask !== null ? `, mask ${mask}` : ""}`
		: `${barcodeKind(format)?.name ?? format}${prefs.turned ? ", turned" : ""}`));

	// a barcode made says what it holds as a reader would (a product number, a Code 128 code)
	const what = $derived.by(() =>
	{
		if (chosen)
			return chosen;
		if (!text)
			return null;
		const shown = (made as QrMade | null)?.code;
		return shown?.format ? kindOf(shown.reads ?? text, shown.format) : kind(text);
	});
	const open = $derived(what ? opener(what) : null);
	const search = $derived(what ? searchHref(what) : null);
	const file = $derived(what ? fileOf(what) : null);
	const canOpen = inApp();    // the APK opens Contacts or Calendar; a browser saves the file
	const openLabel = $derived(!file ? "" : "Add " + (file.type === "text/calendar" ? "event" : "contact"));
	// The visible part of the page: a phone browser's keyboard covers the page without making it
	// shorter (the APK's page does get shorter), so the view keeps to it (owner 2026-12-17)
	let room = $state({ top: 0, height: window.visualViewport?.height ?? window.innerHeight });
	let box: HTMLTextAreaElement;
	let flash = $state(false);    // a found code: the picture lit up a moment (a phone may not vibrate)
	const defs = $derived(text ? definitions(text) : null);
	// owner 2026-12-17: a text of a known kind (made, read or typed) opens its form filled in
	const editable = $derived(text ? readFields(text) : null);
	// a barcode shown has no form (as the desktop); QR again for Edit
	const editForm = $derived(editable && !(made as QrMade | null)?.code?.format ? makerFor(editable) : null);

	function lineText(p: Part): string
	{
		if (!line)
			return "";
		if (p === "result" && line.result !== null)
			return line.result;
		if (p === "both" && line.result !== null)
			return `${line.input} = ${line.result}`;
		return line.input;
	}

	onMount(() =>
	{
		text = start.text ?? lineText(part);
		// the note after the first draw, which would put the "Type a text" hint over it
		void redraw().then(() =>
		{
			if (start.note)
				say(start.note);
		});
		if (start.make === "wifi")
			maker = WIFI;
		if (start.place !== undefined)
		{
			placeStart = [start.place];
			maker = MAKERS.find(item => item.place) ?? null;
		}
		if (start.quick)
		{
			// a scan from the tile or the shortcut: just the camera, whatever was kept (not saved here, so ⋮ > QR code
			// keeps its own)
			timing = false;
			prefs.open = false;
			styleOpen = false;
			logOpen = false;
		}
		if (start.read === "camera")
			void camera();
		else if (start.read === "picture")
			void picture();
		else if (start.read === "clipboard")
			void clipboard();
	});

	function fitView()
	{
		const view = window.visualViewport;
		if (!view)
			return;
		room = { top: view.offsetTop, height: view.height };
		// the sheets at the bottom sit on the keyboard and fit above it (owner 2026-12-21: a tablet's number pad
		// pushed Print several's boxes off the screen)
		const root = document.documentElement.style;
		root.setProperty("--qr-under", `${Math.max(0, window.innerHeight - view.offsetTop - view.height)}px`);
		root.setProperty("--qr-room", `${view.height}px`);
	}

	// a box tapped in a sheet: brought into sight once the keyboard is up
	function keepInSight(event: FocusEvent)
	{
		const target = event.target as HTMLElement;
		if (target.matches("input, select, textarea"))
			setTimeout(() => target.scrollIntoView({ block: "nearest" }), 350);
	}

	//==================================================================
	//  Back (the phone's, the browser's): the top layer first, in the order they opened
	//  (owner 2026-12-21: Back in Print several went to the calculator)
	//==================================================================
	$effect(() =>
	{
		inner = printOpen && sheetCopies ? 2
			: fullOpen || printOpen || savedOpen || maker !== null || menu !== null || scanning ? 1 : 0;
	});

	export function closeInner()
	{
		if (fullOpen)
			closeFull();
		else if (printOpen)
			closePrint();
		else if (savedOpen)
		{
			if (renaming)
				renaming = null;
			else if (ask)
				ask = null;
			else if (previewId)
				previewId = null;
			else
				savedOpen = false;
		}
		else if (maker !== null)
		{
			maker = null;
			editing = null;
			placeStart = null;
		}
		else if (menu !== null)
			menu = null;
		else if (scanning)
			stopCamera();
	}

	// Print several goes back to the Saved list it came from
	function closePrint()
	{
		printOpen = false;
		if (sheetCopies)
		{
			sheetCopies = null;
			void openSavedList();
		}
	}

	onMount(() =>
	{
		setTimeout(() => { settled = true; }, 400);
		void loadLogo().then(() => paint());
		window.visualViewport?.addEventListener("resize", fitView);
		window.visualViewport?.addEventListener("scroll", fitView);
		fitView();
		return () =>
		{
			window.visualViewport?.removeEventListener("resize", fitView);
			window.visualViewport?.removeEventListener("scroll", fitView);
		};
	});

	// a menu or a form ends the scan: the APK's camera lies over the page and would cover them
	$effect(() =>
	{
		if ((menu !== null || maker !== null || savedOpen || printOpen || fullOpen) && untrack(() => scanning))
			untrack(stopCamera);
	});

	// full screen: drawn again as the window takes the screen (or turns)
	$effect(() =>
	{
		if (!fullOpen)
			return;
		const again = () => drawFull();
		const left = () => { if (!document.fullscreenElement && !inApp()) closeFull(); };
		window.addEventListener("resize", again);
		document.addEventListener("fullscreenchange", left);
		return () =>
		{
			window.removeEventListener("resize", again);
			document.removeEventListener("fullscreenchange", left);
		};
	});

	$effect(() =>
	{
		if (!nativeCamera || !scanning || !lens)
			return;
		const watch = new ResizeObserver(placeSoon);
		watch.observe(document.body);
		watch.observe(lens);
		return () => watch.disconnect();
	});

	onDestroy(() =>
	{
		window.visualViewport?.removeEventListener("resize", fitView);
		window.visualViewport?.removeEventListener("scroll", fitView);
		stopCamera();
		clearTimeout(drawTimer);
		closeFull();
	});

	function say(message: string, bad = false)
	{
		info = message;
		infoBad = bad;
	}

	//==================================================================
	//  The code drawn from the text
	//==================================================================
	async function redraw()
	{
		const ticket = ++drawing;
		const now = text;
		if (now.length === 0)
		{
			made = null;
			canvas.width = canvas.height = 0;
			if (!scanning && !readFrom)
				say("Type a text, or read a code with Camera, Picture or Clipboard");
			return;
		}
		if (now !== drawnText)
		{
			drawnText = now;
			mask = null;    // a new text: the mask back to Auto, as the desktop
		}
		let result: QrMade;
		try
		{
			if (prefs.group === "qr")
			{
				result = await make(now, { level: prefs.level === "auto" ? (style.logo ? "H" : null) : prefs.level, mask, version, weights: prefs.weights });
				note = null;
			}
			else
			{
				const bar = await makeBarcode(now, { format, barHeight: prefs.barHeight, rowHeight: prefs.rowHeight, square: prefs.square, turned: prefs.turned });
				result = { code: bar.code, error: bar.error, scores: [], auto: -1 };
				note = bar.note;
			}
		}
		catch (error)
		{
			say(`Could not load the QR library: ${String(error)}`, true);
			return;
		}
		if (ticket !== drawing)
			return;    // the text changed meanwhile
		readDiff = null;
		if (asRead && now === chosen?.text)
		{
			const own = result.code;
			readDiff = own ? differ(own.modules, asRead.modules) : -1;
			result = { ...result, error: null, code: {
				modules: asRead.modules, level: asRead.level ?? own?.level ?? "", version: asRead.version ?? own?.version ?? 0,
				mask: asRead.mask ?? own?.mask ?? 0, bytes: new TextEncoder().encode(now).length,
				format: own?.format, quietX: own?.quietX, quietY: own?.quietY, reads: own?.reads,
			} };
		}
		made = result;
		if (!result.code)
		{
			canvas.width = canvas.height = 0;
			say(result.error ?? "", true);
			return;
		}
		paint();
		const c = result.code;
		const holds = what ? what.label : "text";
		const who = brief(now);
		const head = readFrom ? `Read ${readFrom}: ${holds}` : holds[0].toUpperCase() + holds.slice(1);
		const bytes = `${c.bytes} byte${c.bytes === 1 ? "" : "s"}`;
		const asIs = readDiff === null ? ""
			: ". Drawn as read" + (readDiff === 0 ? "; SoftCalc makes the same, every module"
				: readDiff < 0 ? "; SoftCalc makes another size at these settings"
				: `; SoftCalc's own differs in ${readDiff} module${readDiff === 1 ? "" : "s"} (the text split another way)`)
				+ ". Tap the text to make SoftCalc's (Auto)";
		if (c.format)
		{
			const name = barcodeKind(c.format)?.name ?? c.format;
			say(`${head}${who ? ` (${who})` : ""}. ${name}${note ? `, ${note}` : ""}, ${bytes}${asIs}`);
			return;
		}
		say(`${head}${who ? ` (${who})` : ""}. Version ${c.version}, level ${c.level}, mask ${c.mask}, ${bytes}${asIs}`
			+ (c.version > 10 && !asIs ? ". A large code: an older phone may not read it; a shorter text helps" : ""));
	}

	// modules that differ between two codes; -1 when their sizes differ
	function differ(a: boolean[][], b: boolean[][]): number
	{
		if (a.length !== b.length || a[0]?.length !== b[0]?.length)
			return -1;
		let count = 0;
		a.forEach((row, y) => row.forEach((dark, x) => { if (dark !== b[y][x]) count++; }));
		return count;
	}

	// the code as read is left for SoftCalc's own: the text box touched (settings back to Auto) or a setting changed
	function leaveRead(toAuto: boolean)
	{
		if (!asRead)
			return;
		asRead = null;
		readDiff = null;
		if (toAuto)
		{
			version = null;
			mask = null;
			prefs.level = "auto";
			void redraw();
		}
	}

	//==================================================================
	//  The code drawn with the style (W4a), read back to warn when it does not read
	//==================================================================
	function wordsOf(): Words | null
	{
		const code = made?.code;
		if (!code)
			return null;
		const fromCode = () => what ? captionOf(text, what, code.reads ?? null) : null;
		const top = style.topFromCode ? fromCode() : style.topCaption.trim() || null;
		const bottom = style.captionFromCode ? fromCode() : style.caption.trim() || null;
		if (!top && !bottom)
			return null;
		return { top, bottom, icon: what ? kindIcon(what.kind) : null };
	}

	// the icon list's module, loaded the first time a style needs an icon or the list opens; a page left
	// open across an update asks for a file the server no longer has: then say to load the page again
	async function ensureIcons()
	{
		try
		{
			icons ??= await import("../lib/qr/icons");
		}
		catch (error)
		{
			say(`The icons did not load (${String((error as Error).message ?? error).slice(0, 80)}): load the page again`, true);
		}
		return icons;
	}

	$effect(() =>
	{
		if (iconsOpen)
			void untrack(ensureIcons);
	});

	function needsIcons(): boolean
	{
		return style.stickers.some(s => s.icon) || style.kindIcon && (style.caption.trim() !== "" || style.captionFromCode);
	}

	const iconOf = (key: string) => icons?.iconText(key) ?? null;

	// a picture of the code: the plain one, or styled at scale pixels a module (pictures decoded before: ready)
	function drawPicture(target: HTMLCanvasElement, scale: number)
	{
		const code = made?.code;
		if (!code)
			return null;
		if (isPlain(style))
		{
			draw(target, code, scale);
			return null;
		}
		const words = wordsOf();
		const at = artLayout(code, style, words, scale);
		target.width = Math.ceil(at.whole.w);
		target.height = Math.ceil(at.whole.h);
		const g = target.getContext("2d")!;
		drawArt(canvas2d(g, ready), code, style, logo, words, at);
		return { at, g };
	}

	function paint()
	{
		const code = made?.code;
		if (!code || !canvas)
			return;
		const ticket = ++paintTicket;
		void (async () =>
		{
			if (!isPlain(style))
			{
				if (needsIcons())
					await ensureIcons();
				ready = await pictures(style, wordsOf(), iconOf, ready);
				if (ticket !== paintTicket)
					return;
			}
			const drawn = drawPicture(canvas, isPlain(style) ? 8 : Math.ceil(8 * Math.max(1, Math.min(3, window.devicePixelRatio || 1))));
			// the decoration being moved: a dashed box round it, on screen only
			const sticker = chosenSticker >= 0 ? style.stickers[chosenSticker] : null;
			if (drawn && sticker)
			{
				const b = stickerBox(sticker, drawn.at);
				drawn.g.setLineDash([drawn.at.scale * 0.8, drawn.at.scale * 0.5]);
				drawn.g.lineWidth = Math.max(2, drawn.at.scale * 0.25);
				drawn.g.strokeStyle = "#2563EB";
				drawn.g.strokeRect(b.x, b.y, b.w, b.h);
			}
			void checkStyle();
		})();
	}

	// the styled code read back (as the desktop): a word when it does not read or its colours are hard to read
	async function checkStyle()
	{
		const ticket = ++styleTicket;
		const code = made?.code;
		if (!code || isPlain(style))
		{
			styleWarn = null;
			return;
		}
		const small = document.createElement("canvas");
		drawPicture(small, 4);
		const pixels = small.getContext("2d")!.getImageData(0, 0, small.width, small.height);
		const expected = code.reads ?? text;
		const reads = (await read(pixels, true, false)).some(f => f.text === expected || "0" + f.text === expected);
		if (ticket !== styleTicket)
			return;
		styleWarn = !reads ? "the styled code does not read back: change the style" : colourWarning(style);
	}

	function restyle(change: Partial<QrStyle>)
	{
		const logoChanged = "logo" in change && change.logo !== style.logo;
		style = { ...style, ...change };
		if (chosenSticker >= style.stickers.length)
			chosenSticker = -1;
		if (!saveStyle(style))
			say("This browser would not keep the style (storage full): it lasts until the view closes", true);
		if (logoChanged)
			void loadLogo().then(() => void redraw());    // Auto level: H with a logo
		else
			paint();
	}

	function colourOf(part: StylePart): string
	{
		if (part === "sticker")
		{
			const sticker = style.stickers[chosenSticker];
			return sticker?.color || style.frameColor;
		}
		const key = PARTS.find(([p]) => p === part)![1];
		return style[key] as string;
	}

	function setColour(color: string)
	{
		if (stylePart === "sticker")
		{
			if (chosenSticker >= 0)
				changeSticker({ color: color.toUpperCase() });
			return;
		}
		const key = PARTS.find(([p]) => p === stylePart)![1];
		restyle({ [key]: color.toUpperCase() } as Partial<QrStyle>);
	}

	//==================================================================
	//  Decorations (W4b): added from the list, moved and sized by touch on the code
	//==================================================================
	function changeSticker(change: Partial<Sticker>)
	{
		const at = currentLayout();
		if (!at || chosenSticker < 0)
			return;
		const stickers = [...style.stickers];
		let next = { ...stickers[chosenSticker], ...change };
		const b = stickerBox(next, at);
		next = placeSticker(next, at, b.x + b.w / 2, b.y + b.h / 2);    // kept off the code at its new size
		stickers[chosenSticker] = next;
		restyle({ stickers });
	}

	function addSticker(sticker: Omit<Sticker, "x" | "y">)
	{
		const at = currentLayout();
		if (!at)
			return;
		if (style.stickers.length >= MAX_STICKERS)
		{
			say(`${MAX_STICKERS} decorations at most`, true);
			return;
		}
		const size = sticker.size * at.span * at.scale;
		const placed = placeSticker({ ...sticker, x: 0, y: 0 }, at, at.whole.x + size / 2, at.whole.y + size / 2);    // the top left corner
		chosenSticker = style.stickers.length;
		stylePart = "sticker";
		restyle({ stickers: [...style.stickers, placed] });
		say("Drag the decoration on the code to move it, pinch to size it; it stays off the code");
	}

	function removeSticker()
	{
		if (chosenSticker < 0)
			return;
		const stickers = style.stickers.filter((_, i) => i !== chosenSticker);
		chosenSticker = -1;
		stylePart = "dot";
		restyle({ stickers });
	}

	function currentLayout(scale = 100)
	{
		const code = made?.code;
		return code ? artLayout(code, style, wordsOf(), scale) : null;
	}

	// a point on the screen in the layout's pixels (scale 100)
	function onCode(e: PointerEvent, at: ReturnType<typeof artLayout>): [number, number]
	{
		const rect = canvas.getBoundingClientRect();
		return [(e.clientX - rect.left) / rect.width * at.whole.w, (e.clientY - rect.top) / rect.height * at.whole.h];
	}

	// a finger on the code with Style open: a decoration is picked and dragged (two fingers size it); a tap
	// elsewhere picks the part a colour goes to
	function codeDown(e: PointerEvent)
	{
		const code = made?.code;
		const at = currentLayout();
		if (!styleOpen || !code || !at)
			return;
		const [x, y] = onCode(e, at);
		touches.set(e.pointerId, [e.clientX, e.clientY]);
		if (touches.size === 2 && chosenSticker >= 0)
		{
			const [a, b] = [...touches.values()];
			grip = { gap: Math.hypot(a[0] - b[0], a[1] - b[1]), size: style.stickers[chosenSticker].size, dx: 0, dy: 0, moved: true };
			return;
		}
		const hit = stickerAt(style, at, x, y);
		if (hit >= 0)
		{
			canvas.setPointerCapture(e.pointerId);
			chosenSticker = hit;
			stylePart = "sticker";
			const b = stickerBox(style.stickers[hit], at);
			grip = { gap: 0, size: style.stickers[hit].size, dx: b.x + b.w / 2 - x, dy: b.y + b.h / 2 - y, moved: false };
			paint();
			return;
		}
		grip = null;
		const part = partAt(code, style, at, x, y);
		chosenSticker = -1;
		stylePart = part && part !== "sticker" ? part : "dot";
		paint();
	}

	function codeMove(e: PointerEvent)
	{
		if (!grip || chosenSticker < 0 || !touches.has(e.pointerId))
			return;
		touches.set(e.pointerId, [e.clientX, e.clientY]);
		const at = currentLayout();
		if (!at)
			return;
		const sticker = style.stickers[chosenSticker];
		if (touches.size >= 2 && grip.gap > 0)
		{
			const [a, b] = [...touches.values()];
			const size = Math.min(0.6, Math.max(0.04, grip.size * Math.hypot(a[0] - b[0], a[1] - b[1]) / grip.gap));
			changeSticker({ size: Math.round(size * 1000) / 1000 });
			return;
		}
		const [x, y] = onCode(e, at);
		grip.moved = true;
		const stickers = [...style.stickers];
		stickers[chosenSticker] = placeSticker(sticker, at, x + grip.dx, y + grip.dy);
		style = { ...style, stickers };
		paint();
	}

	function codeUp(e: PointerEvent)
	{
		touches.delete(e.pointerId);
		if (touches.size === 0 && grip)
		{
			grip = null;
			restyle({});    // kept, and read back
		}
	}

	// a picture as a decoration: made at most 256 px a side, kept as PNG
	async function pickSticker(files: FileList | null)
	{
		const file = files?.[0];
		if (!file)
			return;
		try
		{
			const bitmap = await createImageBitmap(file);
			const ratio = Math.min(1, 256 / Math.max(bitmap.width, bitmap.height));
			const small = document.createElement("canvas");
			small.width = Math.max(1, Math.round(bitmap.width * ratio));
			small.height = Math.max(1, Math.round(bitmap.height * ratio));
			small.getContext("2d")!.drawImage(bitmap, 0, 0, small.width, small.height);
			bitmap.close();
			addSticker({ icon: "", image: small.toDataURL("image/png"), color: "", size: 0.2 });
		}
		catch
		{
			say(`${file.name} is not a picture this browser can open`, true);
		}
		stickerInput.value = "";
	}

	async function loadLogo()
	{
		if (!style.logo)
		{
			logo = null;
			return;
		}
		const image = new Image();
		image.src = style.logo;
		try
		{
			await image.decode();
			logo = { image, url: style.logo };
		}
		catch
		{
			logo = null;
		}
	}

	// a picture for the logo: made at most 512 px a side, kept as PNG (its clear parts stay clear)
	async function pickLogo(files: FileList | null)
	{
		const file = files?.[0];
		if (!file)
			return;
		try
		{
			const bitmap = await createImageBitmap(file);
			const ratio = Math.min(1, 512 / Math.max(bitmap.width, bitmap.height));
			const small = document.createElement("canvas");
			small.width = Math.max(1, Math.round(bitmap.width * ratio));
			small.height = Math.max(1, Math.round(bitmap.height * ratio));
			small.getContext("2d")!.drawImage(bitmap, 0, 0, small.width, small.height);
			bitmap.close();
			restyle({ logo: small.toDataURL("image/png") });
		}
		catch
		{
			say(`${file.name} is not a picture this browser can open`, true);
		}
		logoInput.value = "";
	}

	function typed()
	{
		leaveRead(false);
		found = [];    // a new text: the list of codes read before goes too
		chosen = null;
		readFrom = "";
		showPassword = false;
		clearTimeout(drawTimer);
		drawTimer = setTimeout(() => void redraw(), 250);
	}

	//==================================================================
	//  Code settings (W3)
	//==================================================================
	function setting()
	{
		leaveRead(false);
		savePrefs(prefs);
		void redraw();
	}

	function chooseGroup(group: CodeGroup)
	{
		prefs.group = group;
		setting();
	}

	function chooseMask(value: number | null)
	{
		leaveRead(false);
		mask = value;
		void redraw();
	}

	function weight(i: number, value: string)
	{
		const number = Math.round(Number(value));
		if (!Number.isFinite(number))
			return;
		prefs.weights[i] = Math.min(999, Math.max(0, number));
		setting();
	}

	function height(value: string)
	{
		const number = Math.round(Number(value));
		if (!Number.isFinite(number) || value.trim() === "")
			return;
		if (format === "PDF_417")
			prefs.rowHeight = Math.min(10, Math.max(1, number));
		else
			prefs.barHeight = Math.min(300, Math.max(5, number));
		setting();
	}

	function choosePart(p: Part)
	{
		part = p;
		text = lineText(p);
		chosen = null;
		readFrom = "";
		void redraw();
	}

	//==================================================================
	//  Reading codes
	//==================================================================
	async function show(codes: QrFound[], from: string)
	{
		found = codes;
		if (codes.length === 0)
		{
			say(`No QR code or barcode found ${from}`, true);
			return;
		}
		pickFound(codes[0], from);
	}

	function pickFound(code: QrFound, from = readFrom)
	{
		// drawn again as the kind it was read as; QR for a kind not made here (as the desktop)
		const read = fromName(code.formatName);
		prefs.group = !read ? "qr" : read.is2D ? "2d" : "1d";
		if (read && read.is2D)
			prefs.kind2D = read.format;
		else if (read)
			prefs.kind1D = read.format;
		savePrefs(prefs);
		asRead = code.asRead ?? null;
		if (asRead && prefs.group === "qr")
		{
			version = asRead.version;    // shown in the Code fold; not kept (level not saved)
			mask = asRead.mask;
			if (asRead.level)
				prefs.level = asRead.level as typeof prefs.level;
			drawnText = code.text;    // so redraw keeps the mask
		}
		chosen = code;
		readFrom = from;
		showPassword = false;
		text = code.text;
		void redraw();
	}

	//==================================================================
	//  Saved codes (W4c): kept in the browser, opened, changed, shared with the desktop as a file
	//==================================================================
	async function openSavedList()
	{
		savedOpen = true;
		ask = null;
		previewId = null;
		try
		{
			savedList = await loadSaved();
		}
		catch (error)
		{
			savedNote = `This browser would not open its storage: ${String(error)}`;
		}
	}

	// what is shown now as a kept code
	function currentCode(id: string, name: string, created: string): SavedCode
	{
		const now = new Date().toISOString();
		const bar = prefs.group !== "qr";
		return {
			id, name, text, level: !bar && prefs.level !== "auto" ? prefs.level : null, version: bar ? null : version,
			mask: bar ? null : mask, format: bar ? format : null, barHeight: prefs.barHeight, rowHeight: prefs.rowHeight,
			rectangle: format === "DATA_MATRIX" && !prefs.square, turned: prefs.turned, style: $state.snapshot(style),
			created, modified: now,
		};
	}

	// a Wi-Fi password or a PromptPay ID is kept as typed: asked first (as the desktop)
	function secretIn(): string | null
	{
		if (what?.kind === "Wifi" && what.password)
			return "the Wi-Fi password";
		if (what?.kind === "Payment")
			return "the PromptPay ID";
		return null;
	}

	function saveNew(confirmed = false)
	{
		if (!text)
			return;
		const secret = secretIn();
		if (secret && !confirmed)
		{
			ask = { act: "new", words: `This keeps ${secret} as typed, in this browser's storage. Save it?` };
			return;
		}
		ask = null;
		// a name from what the code holds (a network's name, never its password)
		const name = ((what ? captionOf(text, what, made?.code?.reads ?? null) : null) ?? text.replace(/\s+/g, " ")).slice(0, 40);
		const code = currentCode(newId(), name, new Date().toISOString());
		void putSaved(code).then(async () =>
		{
			openedId = code.id;
			savedList = await loadSaved();
			savedNote = `Saved as "${code.name}"`;
		}).catch(error => { savedNote = `Not saved: ${String(error)}`; });
	}

	function update(confirmed = false)
	{
		const old = savedList.find(c => c.id === openedId);
		if (!old || !text)
			return;
		const secret = secretIn();
		if (secret && !confirmed)
		{
			ask = { act: "update", words: `This keeps ${secret} as typed, in this browser's storage. Update "${old.name}"?` };
			return;
		}
		ask = null;
		void putSaved(currentCode(old.id, old.name, old.created)).then(async () =>
		{
			savedList = await loadSaved();
			savedNote = `Updated "${old.name}"`;
			say(`Updated "${old.name}"`);
			keptKey = shownKey;
		});
	}

	// Update by Saved on the main row: a code with a secret asks first, in the Saved list (owner 2026-12-21)
	function updateHere()
	{
		if (secretIn())
			void openSavedList().then(() => update());
		else
			update();
	}

	// A kept code tapped in Saved: its picture and text on top of the list, until Open (owner 2026-12-21:
	// tapping closed Saved at once; look through them first)
	async function previewCode(code: SavedCode)
	{
		previewId = code.id;
		previewSvg = "";
		if (wantsIcons(code))
			await ensureIcons();
		const { items } = await sheetItems([{ saved: code, copies: 1 }], prefs.weights, 30, false, iconOf);
		if (previewId === code.id && items[0])
			previewSvg = items[0].picture(items[0].codes[0]);
	}

	function openCode(code: SavedCode)
	{
		leaveRead(false);
		found = [];
		chosen = null;
		readFrom = "";
		showPassword = false;
		const kind = code.format ? barcodeKind(code.format) : undefined;
		prefs.group = !kind ? "qr" : kind.is2D ? "2d" : "1d";
		if (kind?.is2D)
			prefs.kind2D = kind.format;
		else if (kind)
			prefs.kind1D = kind.format;
		prefs.barHeight = code.barHeight;
		prefs.rowHeight = code.rowHeight;
		prefs.square = !code.rectangle;
		prefs.turned = code.turned;
		prefs.level = code.level ?? "auto";
		savePrefs(prefs);
		version = code.version;
		mask = code.mask;
		text = code.text;
		drawnText = code.text;    // so redraw keeps the mask
		style = checked(code.style);
		saveStyle(style);
		chosenSticker = -1;
		openedId = code.id;
		keptKey = "";
		savedOpen = false;
		// what is kept, as drawn: the redraw settles version and mask first
		void loadLogo().then(async () =>
		{
			await redraw();
			if (openedId === code.id)
				keptKey = shownKey;
		});
	}

	async function renameCode(code: SavedCode, name: string)
	{
		const trimmed = name.trim();
		renaming = null;
		if (!trimmed || trimmed === code.name)
			return;
		await putSaved({ ...code, name: trimmed, modified: new Date().toISOString() });
		savedList = await loadSaved();
	}

	async function duplicateCode(code: SavedCode)
	{
		const now = new Date().toISOString();
		await putSaved({ ...code, id: newId(), name: `${code.name} (copy)`, created: now, modified: now });
		savedList = await loadSaved();
	}

	async function deleteCode(code: SavedCode, confirmed = false)
	{
		if (!confirmed)
		{
			ask = { act: "delete", words: `Delete "${code.name}"? It cannot be undone.`, code };
			return;
		}
		ask = null;
		await deleteSaved(code.id);
		if (openedId === code.id)
			openedId = null;
		savedList = await loadSaved();
		savedNote = `Deleted "${code.name}"`;
	}

	async function exportCodes()
	{
		if (savedList.length === 0)
			return;
		const name = exportNames().qr.replace("-qr-", "-qr-codes-").replace(/\.png$/, ".json");
		const folder = await saveFiles([{ name, type: "application/json", bytes: new TextEncoder().encode(exportText(savedList)) }]);
		savedNote = `Exported ${savedList.length} code${savedList.length === 1 ? "" : "s"} to ${name} in ${folder}; the desktop's Saved tab imports it`;
	}

	// codes from a file: one with the same id as a kept code is left (said so)
	async function importCodes()
	{
		const files = await pickFiles(".json,application/json");
		if (files.length === 0)
			return;
		const { codes, error } = importText(await files[0].text());
		if (error)
		{
			savedNote = `${files[0].name}: ${error}`;
			return;
		}
		const have = new Set(savedList.map(c => c.id));
		const fresh = codes.filter(c => !have.has(c.id));
		for (const code of fresh)
			await putSaved(code);
		savedList = await loadSaved();
		const kept = codes.length - fresh.length;
		savedNote = `Imported ${fresh.length} code${fresh.length === 1 ? "" : "s"} from ${files[0].name}`
			+ (kept > 0 ? `; ${kept} already here left as they are` : "");
	}

	async function picture()
	{
		const files = await pickFiles("image/*");
		if (files.length === 0)
			return;
		stopCamera();    // a picture chosen while the camera runs: the camera's square gives way (owner 2026-12-29)
		say("Reading...");
		try
		{
			await show(await read(files[0]), `in ${files[0].name}`);
		}
		catch (error)
		{
			say(`Could not read the picture: ${String(error)}`, true);
		}
	}

	async function clipboard()
	{
		stopCamera();
		const clipped = await readClipboard();
		if ("refused" in clipped)
		{
			say("SoftCalc may not read the clipboard here: paste the text in the box", true);
			return;
		}
		if ("nothing" in clipped)
		{
			say("The clipboard holds no text or picture", true);
			return;
		}
		if ("picture" in clipped)
		{
			let codes: QrFound[];
			try
			{
				codes = await read(clipped.picture);
			}
			catch (error)
			{
				say(`Could not read the clipboard's picture: ${String(error)}`, true);
				return;
			}
			if (codes.length === 0)
			{
				say("The clipboard's picture holds no QR code or barcode", true);
				return;
			}
			await show(codes, "from the clipboard");
			return;
		}
		found = [];
		chosen = null;
		readFrom = "";
		text = clipped.text;
		await redraw();
	}

	async function camera()
	{
		if (nativeCamera)
		{
			await startNative();
			return;
		}
		if (!navigator.mediaDevices?.getUserMedia)
		{
			say("This browser has no camera for pages (it needs https)", true);
			return;
		}
		try
		{
			const last = lastCamera();
			// the one used last may be unplugged or in use
			stream = await (last ? openCamera(last).catch(error =>
			{
				if ((error as Error).name === "NotAllowedError")
					throw error;    // not asked twice
				return openCamera(null);
			}) : openCamera(null));
		}
		catch (error)
		{
			say(`The camera did not start: ${(error as Error).name === "NotAllowedError" ? "not allowed" : String(error)}`, true);
			return;
		}
		scanning = true;
		started = lastRead = performance.now();
		framesSince = msSince = 0;
		seenAt.clear();
		await tick();
		await showCamera(false);
		if (scanning)
			scan();
	}

	// id: that camera and no other (an ideal id may give another); null: the back one, or the browser's choice
	function openCamera(id: string | null): Promise<MediaStream>
	{
		// 1920x1080 if the camera has it: thin bars need the pixels (owner 2026-12-20); ideal never fails
		return navigator.mediaDevices.getUserMedia({
			video: { ...(id ? { deviceId: { exact: id } } : { facingMode: "environment" }), width: { ideal: 1920 }, height: { ideal: 1080 } },
			audio: false,
		});
	}

	// The open stream on the page, with what its camera can do; named: say which camera it is
	async function showCamera(named: boolean)
	{
		const track = stream?.getVideoTracks()[0];
		if (!track)
			return;
		const caps = (track.getCapabilities?.() ?? {}) as { zoom?: { min: number }; torch?: boolean; focusMode?: string[] };
		const settings = track.getSettings() as MediaTrackSettings & { zoom?: number };
		zoom = caps.zoom ? settings.zoom ?? caps.zoom.min : null;
		torch = caps.torch ? false : null;
		cameraId = settings.deviceId ?? "";
		cameras = cameraChoices(await navigator.mediaDevices.enumerateDevices().catch(() => []));
		const name = cameras.find(c => c.id === cameraId)?.name ?? "";
		mirrored = keptMirror(cameraId) ?? (settings.facingMode ? settings.facingMode === "user" : !isBack(name));
		if (!scanning || !video)
			return;
		say(`${named && name ? `${name}. ` : ""}Point the camera's box at a code${focuses(caps.focusMode) ? "; tap to focus" : ""}${zoom !== null ? ", pinch to zoom" : ""}`);
		video.srcObject = stream;
		await video.play().catch(() => {});
		frameSize = { w: video.videoWidth, h: video.videoHeight };
	}

	// Another camera (owner 2026-12-29). The one open is closed first: a phone opens one at a time. scan()
	// goes on by itself: it waits while there is no picture
	async function switchCamera(id: string)
	{
		if (switching || !scanning || id === cameraId)
			return;
		switching = true;
		const before = cameraId;
		stream?.getTracks().forEach(track => track.stop());
		focusAt = null;
		let failed = "";
		let opened: MediaStream | null = null;
		try
		{
			opened = await openCamera(id);
		}
		catch (error)
		{
			failed = `${cameras.find(c => c.id === id)?.name ?? "That camera"} did not start: ${(error as Error).message || String(error)}`;
			opened = await openCamera(before).catch(() => null);
		}
		switching = false;
		if (!scanning)    // stopped, or a code found, meanwhile
		{
			opened?.getTracks().forEach(track => track.stop());
			return;
		}
		if (!opened)
		{
			stopCamera();
			say(failed, true);
			return;
		}
		stream = opened;
		await showCamera(true);
		if (failed)
			say(failed, true);
		else
			keepCamera(cameraId || id);
	}

	// Only the picture on the page: a code is read from the camera's own (owner 2026-12-30)
	function toggleMirror()
	{
		mirrored = !mirrored;
		focusAt = null;
		keepMirror(cameraId, mirrored);
	}

	// A front camera's focus is often fixed: Chrome then gives "manual" alone, or nothing
	const focuses = (modes: string[] = []) => modes.includes("single-shot") || modes.includes("continuous");

	// A frame 120 ms after the last read until a code is found
	function scan()
	{
		scanTimer = setTimeout(async () =>
		{
			if (!scanning || !video || video.videoWidth === 0)
			{
				if (scanning)
					scan();
				return;
			}
			// a square in the middle, 70% of the width (the box drawn on the picture): a whole 1920x1080 frame is slow
			if (frameSize.w !== video.videoWidth || frameSize.h !== video.videoHeight)
				frameSize = { w: video.videoWidth, h: video.videoHeight };
			const side = cropSide(video.videoWidth, video.videoHeight);
			const sx = Math.round((video.videoWidth - side) / 2), sy = Math.round((video.videoHeight - side) / 2);
			const frame = document.createElement("canvas");
			frame.width = frame.height = side;
			const g = frame.getContext("2d", { willReadFrequently: true })!;
			const began = performance.now();
			g.drawImage(video, sx, sy, side, side, 0, 0, side, side);
			// one frame turned over, the next with the second look for thin strokes: each costs time
			const turned = framesTried++ % 2 === 1;
			const codes = await read(g.getImageData(0, 0, side, side), turned, !turned).catch(() => []);
			const decodeMs = Math.round(performance.now() - began);
			framesSince++;
			msSince += decodeMs;
			if (!scanning)
				return;
			if (codes.length > 0 && timing)
			{
				logRead(codes, decodeMs, side);
				scan();
				return;
			}
			if (codes.length > 0)
			{
				stopCamera();
				vibrate(150);
				flash = true;
				setTimeout(() => { flash = false; }, 700);
				await show(codes, "from the camera");
				return;
			}
			scan();
		}, 120);    // after each read; a read takes 100-350 ms on a phone (owner 2026-12-20)
	}

	//==================================================================
	//  The APK's camera (ScannerPlugin.java)
	//==================================================================
	async function startNative()
	{
		scanning = true;
		await tick();
		started = lastRead = performance.now();
		framesSince = msSince = 0;
		seenAt.clear();
		nativeCodes = await Scanner.addListener("codes", frame => void nativeFound(frame));
		nativeSwitched = await Scanner.addListener("camera", ({ name, focus, error }) =>
			say(error ? `${name} did not start: ${error}` : `${name}. Point the camera's box at a code${focus ? "; tap to focus" : ""}`, !!error));
		nativeNoFocus = await Scanner.addListener("nofocus", () => say(NO_FOCUS));
		try
		{
			timeMark("camera-asked");
			const got = await Scanner.start({ ...nativePlace(), picture: !timing });
			timeMark("camera-started");
			say(`Point the camera's box at a code${got.focus ? "; tap to focus" : ""}${got.zoomMax > 1 ? `, pinch to zoom (up to ${Math.round(got.zoomMax)}x)` : ""}`);
		}
		catch (error)
		{
			stopCamera();
			const name = (error as { code?: string }).code;
			say(`The camera did not start: ${name === "NotAllowedError" ? "not allowed" : String((error as Error).message ?? error)}`, true);
			return;
		}
		window.addEventListener("scroll", placeSoon, true);
		window.addEventListener("resize", placeSoon);
	}

	// Where the square is in the page, and where the page's bar ends
	function nativePlace(): Place
	{
		const box = lens?.getBoundingClientRect();
		const bar = head?.getBoundingClientRect();
		return { x: box?.left ?? 0, y: box?.top ?? 0, side: box?.width ?? 1, clipTop: bar?.bottom ?? 0 };
	}

	function placeSoon()
	{
		if (placing)
			return;
		placing = requestAnimationFrame(() =>
		{
			placing = 0;
			if (scanning && nativeCamera)
				void Scanner.place(nativePlace()).catch(() => {});
		});
	}

	async function nativeFound(frame: NativeFrame)
	{
		if (!scanning)
			return;
		framesSince += frame.frames;    // the frames read natively since the codes before
		msSince += frame.ms;
		const codes = frame.codes.map(c => ({ ...kindOf(c.text, c.format), version: c.version }))
			.filter((f, i, all) => all.findIndex(g => g.text === f.text && g.formatName === f.formatName) === i);
		zoom = frame.zoom;
		if (timing)
		{
			logRead(codes, frame.decodeMs, frame.size);
			return;
		}
		stopCamera();
		vibrate(150);
		flash = true;
		setTimeout(() => { flash = false; }, 700);
		await show(frame.picture ? await withRead(codes, frame.picture) : codes, "from the camera");
	}

	// the APK's codes with their modules and settings: its square read again by zxing-wasm (zxing-cpp's
	// Android wrapper gives no module matrix); a code not found again stays as the APK read it
	async function withRead(codes: QrFound[], picture: string): Promise<QrFound[]>
	{
		try
		{
			const bytes = Uint8Array.from(atob(picture), c => c.charCodeAt(0));
			const again = await read(new Blob([bytes], { type: "image/jpeg" }));
			return codes.map(c => ({ ...c, asRead: again.find(g => g.text === c.text && g.formatName === c.formatName)?.asRead }));
		}
		catch
		{
			return codes;
		}
	}

	// The side of the square read from a w x h frame: 70% of the width, no more than the height
	function cropSide(w: number, h: number)
	{
		return Math.round(Math.min(w * 0.7, h));
	}

	// Timing mode: a read with a code not seen in the last SEEN_FOR ms, logged with only those codes
	function logRead(codes: QrFound[], decodeMs: number, size: number | string)
	{
		const now = performance.now();
		const fresh = codes.filter(c => now - (seenAt.get(c.text) ?? -Infinity) > SEEN_FOR);
		for (const c of codes)
			seenAt.set(c.text, now);
		if (fresh.length === 0)
			return;
		codes = fresh;
		const entry: ScanRead = {
			at: stamp(), sinceStart: Math.round(now - started), sincePrev: Math.round(now - lastRead), frames: framesSince,
			decodeMs, avgMs: Math.round(msSince / Math.max(1, framesSince)), size: typeof size === "number" ? `${size}x${size}` : size,
			zoom: zoom === null ? null : Math.round(zoom * 10) / 10,
			bytes: new TextEncoder().encode(codes[0].text).length,
			version: codes[0].version ?? (codes[0].asRead?.version != null ? String(codes[0].asRead.version) : null),
			codes: codes.map(c => `${c.formatName ?? `QR, ${c.label}`}: ${c.text.length > 40 ? c.text.slice(0, 40) + "..." : c.text}`),
		};
		lastRead = now;
		framesSince = msSince = 0;
		scanLog = [...scanLog, entry].slice(-1000);    // scanlog.ts keeps the newest 1000
		saveLog(scanLog);
		flash = true;    // no vibration while timing: it shakes the picture of the next read
		setTimeout(() => { flash = false; }, 400);
		say(`Read ${scanLog.length}: ${codes.length} code${codes.length === 1 ? "" : "s"} after ${entry.frames} frame${entry.frames === 1 ? "" : "s"}, ` +
			`${entry.decodeMs} ms this frame (mean ${entry.avgMs}), ${entry.sincePrev} ms since the last. ${entry.codes[0]}`);
	}

	function setTiming(on: boolean)
	{
		timing = on;
		saveTiming(on);
		seenAt.clear();
		if (nativeCamera && scanning)
			void Scanner.picture({ on: !on }).catch(() => {});
		framesSince = msSince = 0;
		lastRead = performance.now();
	}

	async function copyLog()
	{
		await copy(logText(scanLog));
	}

	async function saveLogFile()
	{
		const name = exportNames().qr.replace("-qr-", "-scanlog-").replace(/\.png$/, ".tsv");
		const folder = await saveFiles([{ name, type: "text/tab-separated-values", bytes: new TextEncoder().encode(logText(scanLog)) }]);
		say(`Saved the scan log ${name} to ${folder}`);
	}

	function clearLog()
	{
		scanLog = [];
		saveLog(scanLog);
		seenAt.clear();
	}

	async function toggleTorch()
	{
		const track = stream?.getVideoTracks()[0];
		if (!track || torch === null)
			return;
		try
		{
			await track.applyConstraints({ advanced: [{ torch: !torch } as MediaTrackConstraintSet] });
			torch = !torch;
		}
		catch
		{
			say("The camera's light did not switch", true);
		}
	}

	// Fingers on the camera's picture: two pinch the camera's zoom, one lifted where it went down focuses
	function fingerDown(event: PointerEvent)
	{
		(event.currentTarget as Element).setPointerCapture(event.pointerId);
		fingers.set(event.pointerId, { x: event.clientX, y: event.clientY });
		if (fingers.size === 1)
			gestureMoved = false;
		if (fingers.size === 2)
		{
			gestureMoved = true;
			pinch = zoom !== null ? { gap: fingerGap(), zoom } : null;
		}
	}

	function fingerMove(event: PointerEvent)
	{
		const at = fingers.get(event.pointerId);
		if (!at)
			return;
		if (fingers.size === 1 && Math.hypot(event.clientX - at.x, event.clientY - at.y) > 12)
			gestureMoved = true;
		if (fingers.size === 1)
			return;
		fingers.set(event.pointerId, { x: event.clientX, y: event.clientY });
		const track = stream?.getVideoTracks()[0];
		const caps = (track?.getCapabilities?.() ?? {}) as { zoom?: { min: number; max: number; step: number } };
		if (!pinch || !track || !caps.zoom || zoom === null)
			return;
		const { min, max, step } = caps.zoom;
		const wanted = Math.min(max, Math.max(min, pinch.zoom * fingerGap() / pinch.gap));
		const rounded = Math.round(wanted / (step || 0.1)) * (step || 0.1);
		if (Math.abs(rounded - zoom) < (step || 0.1) / 2)
			return;
		zoom = rounded;
		void track.applyConstraints({ advanced: [{ zoom: rounded } as MediaTrackConstraintSet] }).catch(() => {});
	}

	function fingerUp(event: PointerEvent)
	{
		if (!fingers.delete(event.pointerId))
			return;
		if (fingers.size === 1)
			pinch = null;
		if (fingers.size === 0 && !gestureMoved && event.type === "pointerup")
			void focusTap(event);
	}

	function fingerGap()
	{
		const [a, b] = [...fingers.values()];
		return Math.max(1, Math.hypot(a.x - b.x, a.y - b.y));
	}

	// A tap on the camera's picture: focus there when the camera can (points of interest),
	// else focus again as a whole (single-shot), else say it cannot (owner 2026-12-20)
	async function focusTap(event: PointerEvent)
	{
		const track = stream?.getVideoTracks()[0];
		if (!track || !video || video.videoWidth === 0)
			return;
		const box = video.getBoundingClientRect();
		const scale = Math.max(box.width / video.videoWidth, box.height / video.videoHeight);    // object-fit: cover
		const shownW = video.videoWidth * scale, shownH = video.videoHeight * scale;
		const left = (box.width - shownW) / 2, top = (box.height - shownH) / 2;
		const across = Math.min(1, Math.max(0, (event.clientX - box.left - left) / shownW));
		const x = mirrored ? 1 - across : across;
		const y = Math.min(1, Math.max(0, (event.clientY - box.top - top) / shownH));
		const caps = (track.getCapabilities?.() ?? {}) as { focusMode?: string[] };
		const modes = caps.focusMode ?? [];
		const points = "pointsOfInterest" in (navigator.mediaDevices.getSupportedConstraints() as object);
		const single = modes.includes("single-shot");
		if (!focuses(modes))
		{
			if (points)    // its brightness may still go by the place tapped, as in the APK
				void track.applyConstraints({ advanced: [{ pointsOfInterest: [{ x, y }] } as MediaTrackConstraintSet] }).catch(() => {});
			say(NO_FOCUS);
			return;
		}
		const wanted: Record<string, unknown> = {};
		if (points)
			wanted.pointsOfInterest = [{ x, y }];
		if (single)
			wanted.focusMode = "single-shot";
		try
		{
			await track.applyConstraints({ advanced: [wanted as MediaTrackConstraintSet] });
		}
		catch
		{
			say(NO_FOCUS);
			return;
		}
		focusAt = { x: event.clientX - box.left, y: event.clientY - box.top };
		clearTimeout(focusTimer);
		focusTimer = setTimeout(() =>
		{
			focusAt = null;
			if (single && modes.includes("continuous") && stream)
				void track.applyConstraints({ advanced: [{ focusMode: "continuous" } as MediaTrackConstraintSet] }).catch(() => {});
		}, 2500);
		say(points ? "Focusing where you tapped" : "Focusing again (this camera focuses the whole picture)");
	}

	function stopCamera()
	{
		if (nativeCamera && scanning)
		{
			void Scanner.stop().catch(() => {});
			void nativeCodes?.remove();
			nativeCodes = null;
			void nativeSwitched?.remove();
			nativeSwitched = null;
			void nativeNoFocus?.remove();
			nativeNoFocus = null;
			window.removeEventListener("scroll", placeSoon, true);
			window.removeEventListener("resize", placeSoon);
		}
		if (scanning)
			say("");    // the camera's hints and focus notes go with it
		scanning = false;
		focusAt = null;
		zoom = null;
		torch = null;
		fingers.clear();
		pinch = null;
		clearTimeout(focusTimer);
		clearTimeout(scanTimer);
		stream?.getTracks().forEach(track => track.stop());
		stream = null;
	}

	//==================================================================
	//  What the code holds, and the code kept
	//==================================================================
	//==================================================================
	//  Print (W5): copies on paper, as the desktop's Print...
	//==================================================================
	// a code's styled SVG (layout at scale 1), for the pages
	function codeSvg(code: QrCode): string
	{
		const g = document.createElement("canvas").getContext("2d")!;
		const measure = (words: string, font: string) =>
		{
			g.font = font;
			return g.measureText(words).width;
		};
		const sizes = (url: string): [number, number] | null =>
		{
			const image = ready.get(url);
			return image ? [image.naturalWidth, image.naturalHeight] : null;
		};
		const words = wordsOf();
		const at = artLayout(code, style, words, 1);
		const svg = svgCanvas(measure, iconOf, sizes);
		drawArt(svg, code, style, logo, words, at);
		return svg.document(at);
	}

	async function openPrint()
	{
		if (!made?.code)
			return;
		if (needsIcons())
			await ensureIcons();
		sheetCopies = null;
		printNote = "";
		printOpen = true;
		await layPages();
	}

	// Print several... from the Saved list: one copy of each code to start with
	async function openSheet()
	{
		if (savedList.length === 0)
			return;
		if (savedList.some(wantsIcons))
			await ensureIcons();
		sheetCopies = Object.fromEntries(savedList.map(c => [c.id, 1]));
		savedOpen = false;
		printNote = "";
		printOpen = true;
		await layPages();
	}

	// the codes and the pages for the choices made (a ticket drops a slower run)
	async function layPages()
	{
		if (sheetCopies)
		{
			await laySheet(sheetCopies);
			return;
		}
		const first = made;
		if (!first?.code)
			return;
		const ticket = ++printTicket;
		const p = printPrefs;
		savePrint($state.snapshot(p));
		const cell = pictureMm(first.code, style, wordsOf(), p.codeCm * 10);
		const laid = plan(p, cell);
		printText = planText(p, laid);
		const options = { level: first.code.level, mask: null, version: first.code.version, weights: prefs.weights };
		const codes = await codesFor(text, options, first, p.copies, p.differ);
		if (ticket !== printTicket)
			return;
		printBuilt = { codes, picture: codeSvg };
		printPlan = laid;
		printPagesMade = pageSvgs(codes, codeSvg, p, laid, "qrv");
		printPage = Math.min(printPage, Math.max(0, printPagesMade.length - 1));
	}

	// several saved codes, each as kept with its own style; the cell as large as the largest picture
	async function laySheet(copies: Record<string, number>)
	{
		const ticket = ++printTicket;
		const p = printPrefs;
		savePrint($state.snapshot(p));
		const chosen = savedList.map(saved => ({ saved, copies: Math.max(0, Math.min(500, Math.round(copies[saved.id] ?? 0))) }));
		const { items, skipped } = await sheetItems(chosen, prefs.weights, p.codeCm * 10, p.differ, iconOf);
		if (ticket !== printTicket)
			return;
		const codes = items.flatMap(i => i.codes);
		const owner = new Map<QrCode, (typeof items)[number]>();
		for (const item of items)
			for (const code of item.codes)
				owner.set(code, item);
		const picture = (code: QrCode) => owner.get(code)!.picture(code);
		const sizeOf = (code: QrCode) => owner.get(code)!.size;
		const all = { ...p, copies: Math.max(1, codes.length) };
		const laid = plan(all, sheetCell(items));
		printText = codes.length === 0 ? "Give a code one copy or more."
			: `${codes.length} cop${codes.length === 1 ? "y" : "ies"} of ${items.length} code${items.length === 1 ? "" : "s"}. `
				+ planText(all, laid).replace("Each picture", "Each cell (the largest picture)")
				+ (skipped.length ? ` Left out, they do not make: ${skipped.join(", ")}.` : "");
		printBuilt = { codes, picture, sizeOf };
		printPlan = laid;
		printPagesMade = codes.length === 0 ? [] : pageSvgs(codes, picture, all, laid, "qrv", sizeOf);
		printPage = Math.min(printPage, Math.max(0, printPagesMade.length - 1));
	}

	// − and + by each kept code in Print several: no typing (owner 2026-12-21); an empty box counts 0
	function stepSheet(id: string, by: number)
	{
		if (!sheetCopies)
			return;
		sheetCopies[id] = Math.max(0, Math.min(500, Math.round(sheetCopies[id] || 0) + by));
		printChanged();
	}

	function printChanged()
	{
		printPrefs = checkedPrint($state.snapshot(printPrefs));
		void layPages();
	}

	// pages' and PDFs' names with the date and time, several codes too (owner 2026-12-21)
	function printBase(): string
	{
		const one = exportNames().qr.replace(/\.png$/, "");
		return sheetCopies ? one.replace("SoftCalc-qr-", "SoftCalc-qr-codes-") : one;
	}

	async function printNow()
	{
		if (!printPlan || printPagesMade.length === 0)
			return;
		// the pages again with their own ids: the preview's stay in the sheet
		const built = printBuilt;
		if (!built)
			return;
		const prefsNow = sheetCopies ? { ...printPrefs, copies: built.codes.length } : printPrefs;
		const pages = pageSvgs(built.codes, built.picture, prefsNow, printPlan, "qrp", built.sizeOf);
		try
		{
			await printPages(pages, printPrefs.paper, printPrefs.landscape, printBase());
		}
		catch (error)
		{
			printNote = error instanceof Error ? error.message : String(error);
		}
	}

	async function savePages()
	{
		if (!printPlan || printPagesMade.length === 0)
			return;
		printNote = "Drawing the pages...";
		const base = printBase();
		const files = [];
		for (let i = 0; i < printPagesMade.length; i++)
		{
			const bytes = await pagePng(printPagesMade[i], printPlan.paper.w, printPlan.paper.h);
			files.push({ name: printPagesMade.length === 1 ? `${base}-page.png` : `${base}-page-${i + 1}.png`, type: "image/png", bytes });
		}
		const folder = await saveFiles(files);
		printNote = `Saved ${files.length} page${files.length === 1 ? "" : "s"} (300 dpi) to ${folder}`;
	}

	//==================================================================
	//  Full screen: the code as large as the screen allows, on white
	//==================================================================
	async function openFull()
	{
		if (!made?.code)
			return;
		fullOpen = true;
		await tick();
		void fullScreen(fullView ?? null, true);
		drawFull();
	}

	function drawFull()
	{
		const code = made?.code;
		if (!fullOpen || !fullCanvas || !code)
			return;
		const at = artLayout(code, style, isPlain(style) ? null : wordsOf(), 1);
		const ratio = window.devicePixelRatio || 1;
		const room = Math.min(window.innerWidth / at.whole.w, window.innerHeight / at.whole.h) * 0.94;
		const scale = Math.max(1, Math.floor(room * ratio));
		drawPicture(fullCanvas, scale);
		fullCanvas.style.width = `${fullCanvas.width / ratio}px`;
		fullCanvas.style.height = `${fullCanvas.height / ratio}px`;
	}

	function closeFull()
	{
		if (!fullOpen)
			return;
		fullOpen = false;
		void fullScreen(null, false);
	}

	// Join the Wi-Fi network read (owner 2026-12-21, W6, the APK): Android asks the owner in its own dialog
	async function joinNetwork()
	{
		const fields = editable?.form === "wifi" ? editable.values : null;
		if (!fields)
			return;
		const [ssid, password, security, hidden] = fields as [string, string, number, boolean];
		const type = security === 1 ? "WEP" : security === 2 ? "nopass" : /(^|;)T:SAE(;|$)/i.test(text.slice(5)) ? "SAE" : "WPA";
		try
		{
			const result = await joinWifi({ ssid, password, type, hidden });
			say(result === "added" ? `Saved ${ssid}: the phone joins it when it is in reach`
				: result === "known" ? `${ssid} was saved before: the phone joins it when it is in reach`
				: result === "settings" ? `Wi-Fi settings opened: pick ${ssid}` + (password ? " (Copy password first)" : "")
				: `${ssid} was not saved`, result === "refused");
		}
		catch (error)
		{
			say(error instanceof Error ? error.message : String(error), true);
		}
	}

	// Share (owner 2026-12-21): the text, the picture (as Save picture makes it) or both, to the app picked
	async function shareCode(withText: boolean, withPicture: boolean)
	{
		menu = null;
		let png: Uint8Array | undefined;
		if (withPicture && made?.code)
		{
			const big = document.createElement("canvas");
			drawPicture(big, 12);
			const blob = await new Promise<Blob | null>(resolve => big.toBlob(resolve, "image/png"));
			png = blob ? new Uint8Array(await blob.arrayBuffer()) : undefined;
		}
		try
		{
			const done = await share({ text: withText ? text : undefined, png, name: exportNames().qr });
			if (done === "unable")
				say(withPicture ? "This browser cannot share a picture: Save picture, then share the file" : "This browser cannot share: use Copy text", true);
		}
		catch (error)
		{
			say(error instanceof Error ? error.message : String(error), true);
		}
	}

	async function savePicture()
	{
		if (!made?.code)
			return;
		const big = document.createElement("canvas");
		drawPicture(big, 12);
		const blob = await new Promise<Blob | null>(resolve => big.toBlob(resolve, "image/png"));
		if (!blob)
			return;
		// one PNG: a phone's browser warns about a page saving several files at once (owner 2026-12-17)
		const name = exportNames().qr;
		const folder = await saveFiles([{ name, type: "image/png", bytes: new Uint8Array(await blob.arrayBuffer()) }]);
		say(`Saved the picture ${name} to ${folder}`);
	}

	// A contact or an event as a file the phone opens in its own app (Contacts, Calendar)
	async function saveFile()
	{
		if (!file)
			return;
		const folder = await saveFiles([{ name: file.name, type: file.type, bytes: new TextEncoder().encode(file.text) }]);
		say(`Saved ${file.name} to ${folder}: open it to add it`);
	}

	// The contact or event in Contacts or Calendar (the APK)
	async function openSaved()
	{
		if (!file)
			return;
		try
		{
			if (!await openFile(file.name, file.type, file.text))
				say("This browser cannot hand it to another app: Save it, then open the file", true);
		}
		catch (error)
		{
			say(error instanceof Error ? error.message : String(error), true);
		}
	}

	async function addDefinitions()
	{
		if (!defs)
			return;
		say(await calc.importFile("QR code", new TextEncoder().encode(defs)));
	}

	async function copy(value: string, secret = false)
	{
		const done = secret ? await copySecret(value) : await copyText(value);
		say(done ? (secret ? "Password copied (cleared from the clipboard in 30 s)" : "Copied") : "Could not copy", !done);
	}

	function startEdit()
	{
		if (!editForm || !editable)
			return;
		editing = { values: editForm.values, edit: editable };
		maker = editForm.maker;
	}

	// A form's text: into the box, drawn at once
	function madeText(value: string)
	{
		maker = null;
		stopCamera();
		text = value;
		typed();
		clearTimeout(drawTimer);
		void redraw();
	}

	// The box's name or formula written for another program (the engine's export_forms.py), in place
	async function convert(form: string, label: string)
	{
		menu = null;
		if (!text.trim())
			return;
		try
		{
			const answer = await calc.engine.send("export_form", { form, text: text.trim() });
			if (answer.error)
			{
				say(String(answer.error), true);
				return;
			}
			text = String(answer.text);
			typed();
			clearTimeout(drawTimer);
			await redraw();
			say(`Written for ${label}: ${info}`, infoBad);
		}
		catch (error)
		{
			say(error instanceof Error ? error.message : String(error), true);
		}
	}
</script>

<div class="qr" class:settling={!settled} class:pinned={prefs.open || styleOpen} style:--side="{sideHeight}px" role="dialog" aria-label="QR code" style:top="{room.top}px" style:height="{room.height}px"
	style:--room="{room.height}px">
	<div class="head" bind:this={head}>
		<span class="name">QR code</span>
		<div class="tools">
			<button use:tap={() => void camera()} disabled={scanning}>Camera</button>
			<button use:tap={() => void picture()}>Picture</button>
			<button use:tap={() => void clipboard()}>Clipboard</button>
		</div>
		<button class="bar" use:tap={onclose}>Done</button>
	</div>
	<div class="makes">
		<button use:tap={() => { maker = LINK; }}>Link</button>
		<button use:tap={() => { maker = WIFI; }}>Wi-Fi</button>
		<button use:tap={() => { maker = PROMPTPAY; }}>PromptPay</button>
		<button use:tap={() => { menu = "make"; }}>Make ▾</button>
		<button use:tap={() => void openSavedList()}>Saved</button>
		{#if changed && text}
			<button use:tap={updateHere} title="Update &quot;{savedList.find(c => c.id === openedId)?.name}&quot; in Saved">Update</button>
		{/if}
	</div>
	<div class="body">
		<div class="side" bind:offsetHeight={sideHeight}>
		{#if scanning}
			<div class="camera">
				<!-- svelte-ignore a11y_media_has_caption -->
				{#if nativeCamera}
				<div class="lens" bind:this={lens}></div>
				{:else}
				<div class="lens">
					<video bind:this={video} class:mirrored playsinline muted onpointerdown={fingerDown} onpointermove={fingerMove}
						onpointerup={fingerUp} onpointercancel={fingerUp}></video>
					{#if readBox}
						<span class="box" style:width="{readBox.width}%" style:height="{readBox.height}%"></span>
					{/if}
					<button class="torch" class:on={torch} disabled={torch === null} use:tap={() => void toggleTorch()}
						aria-label={torch === null ? "This camera has no light" : torch ? "Light off" : "Light on"}>
						<svg viewBox="0 0 24 24" width="22" height="22" fill="none" stroke="currentColor" stroke-width="1.8"
							stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
							<path d="M7 3h10l-2 6H9z" fill={torch ? "currentColor" : "none"} /><path d="M9 9h6v12H9z" /><path d="M12 13v2" />
							{#if torch === null}<path d="M4 4l16 16" />{/if}
						</svg>
					</button>
					{#if cameras.length > 1}
						<!-- two cameras: a tap changes; more: the browser's own list, a clear one over the button -->
						<button class="torch switch-camera" aria-label="Switch camera"
							use:tap={() => { if (cameras.length === 2) void switchCamera(cameras.find(c => c.id !== cameraId)!.id); }}>
							<svg viewBox="0 0 24 24" width="22" height="22" fill="none" stroke="currentColor" stroke-width="1.8"
								stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
								<path d="M4 12a8 8 0 0 1 13.95-5.35M18 3v3.65h-3.65M20 12a8 8 0 0 1-13.95 5.35M6 21v-3.65h3.65" />
							</svg>
						</button>
						{#if cameras.length > 2}
							<select class="camera-list" aria-label="Camera" value={cameraId}
								onchange={async e =>
								{
									const list = e.currentTarget;
									await switchCamera(list.value);
									list.value = cameraId;    // the one before, when the new one did not start
								}}>
								{#each cameras as c (c.id)}<option value={c.id}>{c.name}</option>{/each}
							</select>
						{/if}
					{/if}
					<button class="torch mirror" class:second={cameras.length < 2} class:on={mirrored} aria-label="Mirror the picture" aria-pressed={mirrored}
						use:tap={toggleMirror}>
						<svg viewBox="0 0 24 24" width="22" height="22" fill="none" stroke="currentColor" stroke-width="1.8"
							stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
							<path d="M12 3v18" /><path d="M8.5 7v10H3z" /><path d="M15.5 7v10H21z" fill={mirrored ? "currentColor" : "none"} />
						</svg>
					</button>
					{#if zoom !== null && zoom > 1.05}
						<span class="zoom">{zoom.toFixed(1)}x</span>
					{/if}
					{#if focusAt}
						<span class="ring" style:left="{focusAt.x}px" style:top="{focusAt.y}px"></span>
					{/if}
				</div>
				{/if}
				<div class="camera-row">
					<button class="pill" use:tap={stopCamera}>Stop camera</button>
					<label class="timing"><input type="checkbox" checked={timing} onchange={e => setTiming(e.currentTarget.checked)} /> Time scans</label>
				</div>
			</div>
		{/if}
		<div class="code" class:hidden={scanning || !made?.code} class:flash>
			<canvas bind:this={canvas} class:tall class:wide aria-label="The code" class:styled={!isPlain(style)} class:handled={styleOpen}
				onpointerdown={codeDown} onpointermove={codeMove} onpointerup={codeUp} onpointercancel={codeUp}></canvas>
		</div>
		</div>
		<div class="main">
		<p class="info" class:bad={infoBad}>{info}</p>

		{#if timing || scanLog.length > 0}
			<details class="scanlog" bind:open={logOpen}>
				<summary>Scan log ({scanLog.length})</summary>
				<div class="row">
					<button class="pill" use:tap={() => void copyLog()} disabled={scanLog.length === 0}>Copy log</button>
					<button class="pill" use:tap={() => void saveLogFile()} disabled={scanLog.length === 0}>Save log</button>
					<button class="pill" use:tap={clearLog} disabled={scanLog.length === 0}>Clear log</button>
				</div>
				<pre>{logText(scanLog.slice(-20))}</pre>
			</details>
		{/if}

		{#if found.length > 1}
			<div class="found">
				{#each found as code, i (i)}
					<button class:on={code === chosen} use:tap={() => pickFound(code)}>
						{i + 1} of {found.length}: {code.label}: {code.text.length > 50 ? code.text.slice(0, 50) + "..." : code.text}
					</button>
				{/each}
			</div>
		{/if}

		{#if what?.kind === "Wifi" && what.network}
			<div class="wifi">
				<span>Network <b>{what.network}</b></span>
				{#if what.password}
					<span>Password <b>{showPassword ? what.password : "•".repeat(Math.min(what.password.length, 12))}</b></span>
					<div class="row">
						<button class="pill" use:tap={() => { showPassword = !showPassword; }}>{showPassword ? "Hide" : "Show"}</button>
						<button class="pill" use:tap={() => void copy(what!.password!, true)}>Copy password</button>
					</div>
				{/if}
				{#if inApp()}
					<div class="row"><button class="pill strong" use:tap={() => void joinNetwork()}>Join network</button></div>
				{/if}
			</div>
		{/if}

		<div class="row">
			{#if open}<a class="pill strong" href={open.href} target="_blank" rel="noopener noreferrer">{open.label}</a>{/if}
			{#if file && canOpen}<button class="pill strong" use:tap={() => void openSaved()}>{openLabel}</button>{/if}
			{#if file}<button class="pill" class:strong={!canOpen} use:tap={() => void saveFile()}>{file.label}</button>{/if}
			{#if search}<a class="pill" href={search.href} target="_blank" rel="noopener noreferrer">{search.label}</a>{/if}
			{#if editForm}<button class="pill" use:tap={startEdit}>Edit</button>{/if}
			{#if defs}<button class="pill strong" use:tap={() => void addDefinitions()}>Add to definitions</button>{/if}
		</div>

		{#if line}
			<div class="switch">
				{#if line.result !== null}<button class:on={part === "result"} use:tap={() => choosePart("result")}>Result</button>{/if}
				<button class:on={part === "line"} use:tap={() => choosePart("line")}>Line</button>
				{#if line.result !== null}<button class:on={part === "both"} use:tap={() => choosePart("both")}>Line = result</button>{/if}
			</div>
		{/if}
		<textarea class="text" bind:this={box} bind:value={text} oninput={typed}
			onfocus={() => { leaveRead(true); setTimeout(() => box?.scrollIntoView({ block: "nearest" }), 300); }} rows="4" placeholder="Text for the QR code"
			autocapitalize="off" autocomplete="off" spellcheck="false" aria-label="Text"></textarea>
		<div class="row">
			<button class="pill" use:tap={() => { text = ""; openedId = null; typed(); }} disabled={!text}>Clear</button>
			<button class="pill" use:tap={() => void copy(text)} disabled={!text}>Copy text</button>
			<button class="pill" use:tap={() => { menu = "share"; }} disabled={!text}>Share ▾</button>
			<button class="pill" use:tap={() => oninsert(text)} disabled={!text}>To Input</button>
			<button class="pill" use:tap={() => void savePicture()} disabled={!made?.code}>Save picture</button>
			<button class="pill" use:tap={() => void openPrint()} disabled={!made?.code}>Print...</button>
			<button class="pill" use:tap={() => void openFull()} disabled={!made?.code}>Full screen</button>
			<button class="pill" use:tap={() => { menu = "convert"; }} disabled={!text.trim()}>Convert to ▾</button>
		</div>

		<details class="settings" open={prefs.open} ontoggle={e => { prefs.open = e.currentTarget.open; savePrefs(prefs); }}>
			<summary>Code: {summary}</summary>
			<div class="fold">
			<div class="choices">
			<div class="switch" role="radiogroup" aria-label="Type">
				<button role="radio" aria-checked={prefs.group === "qr"} class:on={prefs.group === "qr"} use:tap={() => chooseGroup("qr")}>QR</button>
				<button role="radio" aria-checked={prefs.group === "1d"} class:on={prefs.group === "1d"} use:tap={() => chooseGroup("1d")}>1D barcode</button>
				<button role="radio" aria-checked={prefs.group === "2d"} class:on={prefs.group === "2d"} use:tap={() => chooseGroup("2d")}>2D</button>
			</div>
			{#if prefs.group === "qr"}
				<div class="grid">
					<label for="qr-level">Level</label>
					<select id="qr-level" bind:value={prefs.level} onchange={setting}
						title="How much of the code can be lost and still read; a higher level makes a larger code">
						{#each LEVELS as [value, label] (value)}<option {value}>{label}</option>{/each}
					</select>
					<label for="qr-version">Version</label>
					<select id="qr-version" value={version ?? 0} onchange={e => { const v = Number(e.currentTarget.value); leaveRead(false); version = v === 0 ? null : v; void redraw(); }}
						title="The size in modules; a larger version holds more and leaves the rest as padding. It stays for the next text">
						<option value={0}>Auto (the smallest)</option>
						{#each Array.from({ length: 40 }, (_, i) => i + 1) as v (v)}<option value={v}>{v}  ({17 + 4 * v} x {17 + 4 * v})</option>{/each}
					</select>
					<label for="qr-mask">Mask</label>
					<select id="qr-mask" value={mask ?? -1} onchange={e => { const v = Number(e.currentTarget.value); chooseMask(v < 0 ? null : v); }}
						title="The pattern laid over the data; every mask reads, the size stays. Auto: the lowest penalty">
						<option value={-1}>Auto</option>
						{#each [0, 1, 2, 3, 4, 5, 6, 7] as m (m)}<option value={m}>{m}</option>{/each}
					</select>
				</div>
				<div class="weights">
					<span class="caption">Penalty weights</span>
					{#each [0, 1, 2, 3] as i (i)}
						<label>N{i + 1} <input type="number" inputmode="numeric" min="0" max="999" value={prefs.weights[i]}
							onchange={e => weight(i, e.currentTarget.value)} title={`How much this rule counts in the total (standard ${STANDARD_WEIGHTS[i]}); Auto picks by the total`} /></label>
					{/each}
					<button class="pill" use:tap={() => { prefs.weights = [...STANDARD_WEIGHTS]; setting(); }} title="The standard's weights: 3, 3, 40, 10">Standard</button>
				</div>
			{:else}
				<div class="grid">
					<label for="qr-kind">Kind</label>
					<select id="qr-kind" value={format} title="The barcode's kind; the text is checked for it"
						onchange={e => { if (prefs.group === "2d") prefs.kind2D = e.currentTarget.value; else prefs.kind1D = e.currentTarget.value; setting(); }}>
						{#each groupKinds as k (k.format)}<option value={k.format}>{k.name}</option>{/each}
					</select>
					{#if prefs.group === "1d" || format === "PDF_417"}
						<label for="qr-height">Height</label>
						<span class="unit">
							<input id="qr-height" type="number" inputmode="numeric" min={format === "PDF_417" ? 1 : 5} max={format === "PDF_417" ? 10 : 300}
								value={format === "PDF_417" ? prefs.rowHeight : prefs.barHeight} onchange={e => height(e.currentTarget.value)}
								title="A 1D code: the bars' height, a share of the code's width. PDF417: each row's height in modules" />
							{format === "PDF_417" ? "modules a row" : "% of the width"}
						</span>
					{/if}
					{#if format === "DATA_MATRIX"}
						<label for="qr-shape">Shape</label>
						<select id="qr-shape" value={prefs.square ? "square" : "auto"} onchange={e => { prefs.square = e.currentTarget.value === "square"; setting(); }}
							title="Square, or Auto: the smallest, which may be a rectangle for a short text">
							<option value="square">Square</option>
							<option value="auto">Auto (may be a rectangle)</option>
						</select>
					{/if}
				</div>
				<label class="check"><input type="checkbox" bind:checked={prefs.turned} onchange={setting} /> Turned a quarter (90°)</label>
			{/if}
			</div>
			{#if prefs.group === "qr" && made?.code && !made.code.format && made.scores.length === 8}
					<div class="table">
					<table class="scores" aria-label="Mask penalties: tap a row to use that mask">
						<thead><tr><th>Mask</th><th>Dark %</th><th>N1</th><th>N2</th><th>N3</th><th>N4</th><th>Total</th></tr></thead>
						<tbody>
							{#each made.scores as score (score.mask)}
								<tr class:on={score.mask === made.code.mask} use:tap={() => chooseMask(score.mask)}>
									<td>{score.mask}{score.mask === made.auto ? " auto" : ""}</td><td>{score.dark.toFixed(1)}</td>
									<td>{score.n1}</td><td>{score.n2}</td><td>{score.n3}</td><td>{score.n4}</td><td>{Math.round(score.total * 100) / 100}</td>
								</tr>
							{/each}
						</tbody>
					</table>
					<p class="hint">
						{#if made.code.mask === made.auto}
							Mask {made.code.mask}: the lowest penalty.
						{:else}
							Mask {made.code.mask}: worse than auto (mask {made.auto}) by {Math.round((made.scores[made.code.mask].total - made.scores[made.auto].total) * 100) / 100}.
							It reads all the same; a high penalty can make it slower to scan.
						{/if}
						N1 runs of 5 or more, N2 2x2 blocks, N3 finder-like runs, N4 dark away from 50%.
					</p>
					</div>
			{/if}
			</div>
		</details>

		<details class="settings" bind:open={styleOpen}>
			<summary>Style: {isPlain(style) ? "plain" : `${style.dots} dots, ${style.corners} corners${style.frame !== "none" ? `, ${style.frame} frame` : ""}${style.logo ? ", logo" : ""}${style.stickers.length ? `, ${style.stickers.length} decoration${style.stickers.length === 1 ? "" : "s"}` : ""}`}</summary>
			<div class="fold">
			<div class="choices">
				<span class="caption">Colour sets</span>
				<div class="sets">
					{#each PALETTES as set (set[0])}
						<button class="set" use:tap={() => restyle(applyPalette(style, set))} title={set[0]}>
							{#each [1, 2, 3, 4, 5] as i (i)}<i style:background={set[i]}></i>{/each}<span>{set[0]}</span>
						</button>
					{/each}
				</div>
				<span class="caption">Colour of (tap a part on the code, or here)</span>
				<div class="parts" role="radiogroup" aria-label="Part">
					{#each PARTS as [part, , label] (part)}
						<button role="radio" aria-checked={stylePart === part} class:on={stylePart === part} use:tap={() => { stylePart = part; chosenSticker = -1; paint(); }}>
							<i style:background={colourOf(part)}></i>{label}
						</button>
					{/each}
					{#if chosenSticker >= 0 && style.stickers[chosenSticker]?.icon}
						<button role="radio" aria-checked={stylePart === "sticker"} class:on={stylePart === "sticker"} use:tap={() => { stylePart = "sticker"; }}>
							<i style:background={colourOf("sticker")}></i>Decoration
						</button>
					{/if}
				</div>
				<div class="swatches">
					{#each SWATCHES as color (color)}
						<button class="swatch" class:on={colourOf(stylePart) === color} style:background={color} aria-label={color} use:tap={() => setColour(color)}></button>
					{/each}
					<label class="swatch other" title="Any colour">+<input type="color" value={colourOf(stylePart).toLowerCase()} oninput={e => setColour(e.currentTarget.value)} /></label>
				</div>
			</div>
			<div class="choices">
				<div class="grid">
					<label for="qr-dots">Dots</label>
					<select id="qr-dots" value={style.dots} onchange={e => restyle({ dots: e.currentTarget.value as QrStyle["dots"] })}>
						{#each SHAPES as shape (shape)}<option value={shape}>{shape}</option>{/each}
					</select>
					<label for="qr-corners">Corners</label>
					<select id="qr-corners" value={style.corners} onchange={e => restyle({ corners: e.currentTarget.value as QrStyle["corners"] })}>
						{#each SHAPES as shape (shape)}<option value={shape}>{shape}</option>{/each}
					</select>
					<label for="qr-frame">Frame</label>
					<select id="qr-frame" value={style.frame} onchange={e => restyle({ frame: e.currentTarget.value as QrStyle["frame"] })}>
						{#each FRAMES as kind (kind)}<option value={kind}>{kind}</option>{/each}
					</select>
					<label for="qr-space">Space</label>
					<select id="qr-space" value={style.space} onchange={e => restyle({ space: Number(e.currentTarget.value) })}
						title="Modules round the frame (without a frame, 2 fewer of ground)">
						{#each [2, 3, 4, 5, 6, 7, 8, 9, 10] as space (space)}<option value={space}>{space}</option>{/each}
					</select>
				</div>
				<span class="caption">Texts (two lines each)</span>
				<div class="grid">
					<label for="qr-top">Above</label>
					<textarea id="qr-top" rows="1" value={style.topCaption} disabled={style.topFromCode} placeholder="A text above the code"
						oninput={e => restyle({ topCaption: e.currentTarget.value })}></textarea>
					<label for="qr-caption">Below</label>
					<textarea id="qr-caption" rows="1" value={style.caption} disabled={style.captionFromCode} placeholder="A text under the code"
						oninput={e => restyle({ caption: e.currentTarget.value })}></textarea>
					<label for="qr-font">Font</label>
					<select id="qr-font" value={style.font} onchange={e => restyle({ font: e.currentTarget.value })}>
						{#each FONTS as [value, label] (value)}<option {value}>{label}</option>{/each}
					</select>
					<label for="qr-size">Size</label>
					<select id="qr-size" value={style.textPercent} onchange={e => restyle({ textPercent: Number(e.currentTarget.value) })}
						title="The letters' height, a share of the code's width; Auto: the largest that fits">
						<option value={0}>Auto</option>
						{#each [3, 4, 5, 6, 8, 10, 12, 15, 20] as size (size)}<option value={size}>{size}%</option>{/each}
					</select>
				</div>
				<div class="row">
					<label class="check"><input type="checkbox" checked={style.topFromCode} onchange={e => restyle({ topFromCode: e.currentTarget.checked })} />Above from the code</label>
					<label class="check"><input type="checkbox" checked={style.captionFromCode} onchange={e => restyle({ captionFromCode: e.currentTarget.checked })} />Below from the code</label>
					<label class="check"><input type="checkbox" checked={style.bold} onchange={e => restyle({ bold: e.currentTarget.checked })} />Bold</label>
					<label class="check"><input type="checkbox" checked={style.italic} onchange={e => restyle({ italic: e.currentTarget.checked })} />Italic</label>
					<label class="check"><input type="checkbox" checked={style.kindIcon} onchange={e => restyle({ kindIcon: e.currentTarget.checked })} />The kind's icon below</label>
				</div>
				<div class="row">
					<button class="pill" use:tap={() => logoInput.click()}>{style.logo ? "Change logo" : "Logo..."}</button>
					{#if style.logo}
						<button class="pill" use:tap={() => restyle({ logo: "" })}>No logo</button>
						<label class="check">Size
							<select value={style.logoPercent} onchange={e => restyle({ logoPercent: Number(e.currentTarget.value) })}>
								{#each [10, 15, 20, 25, 30] as size (size)}<option value={size}>{size}%</option>{/each}
							</select>
						</label>
					{/if}
					<input bind:this={logoInput} type="file" accept="image/*" hidden onchange={e => void pickLogo(e.currentTarget.files)} />
					<button class="pill" use:tap={() => restyle({ ...PLAIN })} disabled={isPlain(style)}>Plain</button>
				</div>
				{#if style.logo && prefs.group === "qr"}<p class="hint">A logo hides part of the code: at level Auto the code is made at H (30% can be lost){asRead ? "; a code as read keeps its own level" : ""}.</p>{/if}
				<details class="icons" bind:open={iconsOpen}>
					<summary>Decorations ({style.stickers.length})</summary>
					<div class="row">
						<div class="switch" role="radiogroup" aria-label="Icon weight">
							<button role="radio" aria-checked={iconWeight === "fill"} class:on={iconWeight === "fill"} use:tap={() => { iconWeight = "fill"; }}>Filled</button>
							<button role="radio" aria-checked={iconWeight === "regular"} class:on={iconWeight === "regular"} use:tap={() => { iconWeight = "regular"; }}>Line</button>
						</div>
						<button class="pill" use:tap={() => stickerInput.click()}>Picture...</button>
						<input bind:this={stickerInput} type="file" accept="image/*" hidden onchange={e => void pickSticker(e.currentTarget.files)} />
						{#if chosenSticker >= 0}
							<button class="pill" use:tap={() => changeSticker({ size: Math.max(0.04, style.stickers[chosenSticker].size / 1.25) })}>Smaller</button>
							<button class="pill" use:tap={() => changeSticker({ size: Math.min(0.6, style.stickers[chosenSticker].size * 1.25) })}>Bigger</button>
							<button class="pill" use:tap={removeSticker}>Remove</button>
						{/if}
						{#if style.stickers.length > 0}<button class="pill" use:tap={() => { chosenSticker = -1; restyle({ stickers: [] }); }}>Remove all</button>{/if}
					</div>
					<p class="hint">Tap an icon to add it; drag it on the code, pinch to size it. It stays off the code: more Space gives it room.</p>
					{#if icons}
						<div class="iconlist">
							{#each icons.NAMES as name (name)}
								{@const svg = icons.iconText(`${iconWeight}/${name}`)}
								{#if svg}
									<button class="iconpick" title={name} aria-label={name}
										use:tap={() => addSticker({ icon: `${iconWeight}/${name}`, image: "", color: "", size: 0.15 })}>
										<img alt="" src={"data:image/svg+xml;charset=utf-8," + encodeURIComponent(tinted(svg, "#6B7280"))} />
									</button>
								{/if}
							{/each}
						</div>
					{/if}
				</details>
				{#if styleWarn}<p class="hint warn">{styleWarn}</p>{/if}
			</div>
			</div>
		</details>
		</div>
	</div>
</div>

{#if menu}
	<div class="shade" role="presentation" onclick={() => { menu = null; }}></div>
	<div class="menu" role="menu" aria-label={menu === "make" ? "Make" : menu === "share" ? "Share" : "Convert to"}>
		<div class="menu-title">{menu === "make" ? "Make" : menu === "share" ? "Share to another app" : "Convert to (a name or formula)"}</div>
		{#if menu === "share"}
			<button role="menuitem" use:tap={() => void shareCode(true, false)}>The text{what?.password ? " (the password in it)" : ""}</button>
			<button role="menuitem" use:tap={() => void shareCode(false, true)} disabled={!made?.code}>The picture</button>
			<button role="menuitem" use:tap={() => void shareCode(true, true)} disabled={!made?.code}>The picture and the text</button>
		{:else if menu === "make"}
			{#each MAKERS as item (item.key)}
				<button role="menuitem" use:tap={() => { menu = null; maker = item; }}>{item.menu}</button>
			{/each}
		{:else}
			{#each FORMS as [form, label] (form)}
				<button role="menuitem" use:tap={() => void convert(form, label)}>{label}</button>
			{/each}
		{/if}
	</div>
{/if}

{#if printOpen}
	<div class="shade" role="presentation" onclick={closePrint}></div>
	<div class="menu saved print" role="dialog" aria-label="Print" onfocusin={keepInSight}>
		<div class="menu-title">{sheetCopies ? "Print several saved codes" : "Print copies of the code"}</div>
		{#if sheetCopies}
			<div class="sheet-list">
				{#each savedList as code (code.id)}
					<div class="stepper">
						<button class="pill" use:tap={() => stepSheet(code.id, -1)} aria-label="One less of {code.name}">−</button>
						<input type="number" min="0" max="500" step="1" bind:value={sheetCopies[code.id]} onchange={printChanged}
							aria-label="Copies of {code.name}" />
						<button class="pill" use:tap={() => stepSheet(code.id, 1)} aria-label="One more of {code.name}">+</button>
						<span>{code.name || "(no name)"}</span>
					</div>
				{/each}
			</div>
			<p class="hint">Copies of each (0 leaves it out). Each code prints with its own style, in this order.</p>
		{/if}
		<div class="form">
			{#if !sheetCopies}
				<label for="p-copies">Copies</label>
				<div class="stepper">
					<button class="pill" use:tap={() => { printPrefs.copies = Math.max(1, (printPrefs.copies || 0) - 1); printChanged(); }} aria-label="One copy less">−</button>
					<input id="p-copies" type="number" min="1" max="500" step="1" bind:value={printPrefs.copies} onchange={printChanged} />
					<button class="pill" use:tap={() => { printPrefs.copies = Math.min(500, (printPrefs.copies || 0) + 1); printChanged(); }} aria-label="One copy more">+</button>
				</div>
			{/if}
			<label for="p-size">Code size (cm)</label>
			<input id="p-size" type="number" min="1" max="25" step="0.5" bind:value={printPrefs.codeCm} onchange={printChanged}
				title="The code itself, its dark square: not its quiet zone, frame or texts" />
			<label for="p-gap">Gap (mm)</label>
			<input id="p-gap" type="number" min="0" max="100" step="1" bind:value={printPrefs.gapMm} onchange={printChanged} />
			<label for="p-paper">Paper</label>
			<select id="p-paper" bind:value={printPrefs.paper} onchange={printChanged}>
				{#each Object.keys(PAPERS) as paper (paper)}<option value={paper}>{paper}</option>{/each}
			</select>
			<span>Margins (mm)</span>
			<div class="margins">
				{#each ["Top", "Right", "Bottom", "Left"] as side, i (side)}
					<label>{side}<input type="number" min="0" max="100" step="1" bind:value={printPrefs.margins[i]} onchange={printChanged} /></label>
				{/each}
			</div>
			<label for="p-cut">Cutting</label>
			<select id="p-cut" bind:value={printPrefs.cut} onchange={printChanged}
				title="Guides to cut the pictures apart: dashed lines through the gaps, or marks at each picture's corners">
				<option value="none">None</option><option value="lines">Cut lines</option><option value="marks">Crop marks</option>
			</select>
		</div>
		<div class="row">
			<div class="switch" role="radiogroup" aria-label="Orientation">
				<button role="radio" aria-checked={!printPrefs.landscape} class:on={!printPrefs.landscape} use:tap={() => { printPrefs.landscape = false; printChanged(); }}>Portrait</button>
				<button role="radio" aria-checked={printPrefs.landscape} class:on={printPrefs.landscape} use:tap={() => { printPrefs.landscape = true; printChanged(); }}>Landscape</button>
			</div>
			<label class="check"><input type="checkbox" bind:checked={printPrefs.centre} onchange={printChanged} /> Centre on the page</label>
			{#if sheetCopies ? savedList.some(c => !c.format) : prefs.group === "qr"}
				<label class="check"><input type="checkbox" bind:checked={printPrefs.differ} onchange={printChanged} /> Each copy looks different (another mask)</label>
			{/if}
		</div>
		<p class="hint">{printText}</p>
		{#if printPagesMade.length > 0}
			<div class="sheet-preview" style:aspect-ratio="{printPlan?.paper.w ?? 210} / {printPlan?.paper.h ?? 297}">{@html printPagesMade[printPage]}</div>
			{#if printPagesMade.length > 1}
				<div class="row pager">
					<button class="pill" use:tap={() => { printPage = Math.max(0, printPage - 1); }} disabled={printPage === 0}>‹</button>
					<span>Page {printPage + 1} of {printPagesMade.length}</span>
					<button class="pill" use:tap={() => { printPage = Math.min(printPagesMade.length - 1, printPage + 1); }} disabled={printPage >= printPagesMade.length - 1}>›</button>
				</div>
			{/if}
		{/if}
		<div class="row">
			<button class="pill strong" use:tap={() => void printNow()} disabled={printPagesMade.length === 0}>Print or PDF...</button>
			<button class="pill" use:tap={() => void savePages()} disabled={printPagesMade.length === 0}>Save pages as PNG</button>
			<button class="pill" use:tap={closePrint}>Close</button>
		</div>
		{#if printNote}<p class="hint">{printNote}</p>{/if}
	</div>
{/if}

{#if fullOpen}
	<div class="full" bind:this={fullView} role="button" tabindex="0" aria-label="Close full screen"
		onclick={closeFull} onkeydown={e => { if (["Escape", "Enter", " "].includes(e.key)) closeFull(); }}>
		<canvas bind:this={fullCanvas}></canvas>
	</div>
{/if}

{#if savedOpen}
	<div class="shade" role="presentation" onclick={() => { savedOpen = false; }}></div>
	<div class="menu saved" role="dialog" aria-label="Saved codes" onfocusin={keepInSight}>
		<div class="menu-title">Saved codes ({savedList.length})</div>
		{#if previewId && savedList.some(c => c.id === previewId)}
			{@const picked = savedList.find(c => c.id === previewId)!}
			<div class="preview">
				<div class="preview-pic">{#if previewSvg}{@html previewSvg}{:else}<span class="hint">Drawing...</span>{/if}</div>
				<textarea readonly rows="2" aria-label="Text of {picked.name}">{picked.text}</textarea>
				<div class="row">
					<button class="pill strong" use:tap={() => openCode(picked)}>Open "{picked.name || "(no name)"}" to edit</button>
					<button class="pill" use:tap={() => { previewId = null; }}>Close</button>
				</div>
			</div>
		{/if}
		<div class="row">
			<button class="pill strong" use:tap={() => saveNew()} disabled={!text}>Save as new</button>
			{#if openedId && savedList.some(c => c.id === openedId)}
				<button class="pill" use:tap={() => update()} disabled={!text}>Update "{savedList.find(c => c.id === openedId)?.name}"</button>
			{/if}
			<button class="pill" use:tap={() => void exportCodes()} disabled={savedList.length === 0}>Export</button>
			<button class="pill" use:tap={() => void openSheet()} disabled={savedList.length === 0}>Print several...</button>
			<button class="pill" use:tap={() => void importCodes()}>Import</button>
		</div>
		{#if ask}
			<div class="ask">
				<p>{ask.words}</p>
				<div class="row">
					<button class="pill strong" use:tap={() => { const a = ask!; if (a.act === "new") saveNew(true); else if (a.act === "update") update(true); else if (a.code) void deleteCode(a.code, true); }}>
						{ask.act === "delete" ? "Delete" : "Save"}</button>
					<button class="pill" use:tap={() => { ask = null; }}>Cancel</button>
				</div>
			</div>
		{/if}
		{#if savedNote}<p class="hint">{savedNote}</p>{/if}
		{#if savedList.length > 5}<input class="search" type="search" placeholder="Search names and texts" bind:value={savedQuery} />{/if}
		{#each savedShown as code (code.id)}
			<div class="kept" class:on={code.id === (previewId ?? openedId)}>
				{#if renaming === code.id}
					<input class="rename" value={code.name} aria-label="Name" onkeydown={e => { if (e.key === "Enter") void renameCode(code, e.currentTarget.value); if (e.key === "Escape") renaming = null; }}
						onblur={e => void renameCode(code, e.currentTarget.value)} />
				{:else}
					<button class="open" use:tap={() => void previewCode(code)}>
						<span class="name">{code.name || "(no name)"}</span>
						<span class="sub">{code.format ? barcodeKind(code.format)?.name : "QR"}{isPlain(code.style) ? "" : ", styled"} · {new Date(code.modified).toLocaleDateString()}</span>
					</button>
				{/if}
				<button class="pill" use:tap={() => { renaming = code.id; }}>Rename</button>
				<button class="pill" use:tap={() => void duplicateCode(code)} title="Duplicate">Copy</button>
				<button class="pill" use:tap={() => void deleteCode(code)}>Delete</button>
			</div>
		{:else}
			<p class="hint">{savedList.length === 0 ? "Nothing kept yet: Save as new keeps the code shown, with its style." : "None match."}</p>
		{/each}
	</div>
{/if}

{#if maker}
	<QrMakeSheet {maker} start={editing?.values ?? placeStart} edit={editing?.edit ?? null} onmake={value => { editing = null; placeStart = null; madeText(value); }}
		onclose={() => { maker = null; editing = null; placeStart = null; }} />
{/if}

<style>
	.qr
	{
		position: fixed; left: 0; right: 0; z-index: 40; display: flex; flex-direction: column;
		background: var(--page); color: var(--ink);
	}
	.qr.settling { pointer-events: none; }
	.head
	{
		display: flex; align-items: center; justify-content: space-between; padding: 4px 6px;
		padding-top: max(4px, env(safe-area-inset-top)); border-bottom: 1px solid var(--line);
	}
	.name { margin: 0 10px; font-size: 20px; font-weight: 500; flex: none; }
	.tools { flex: 1; min-width: 0; display: flex; gap: 6px; overflow-x: auto; }
	.makes { display: flex; gap: 6px; overflow-x: auto; padding: 6px 12px; border-bottom: 1px solid var(--line); flex: none; }
	.shade { position: fixed; inset: 0; z-index: 50; background: rgba(0, 0, 0, 0.35); }
	.menu
	{
		position: fixed; left: 0; right: 0; bottom: var(--qr-under, 0px); z-index: 51; max-height: calc(var(--qr-room, 100vh) * 0.75);
		overflow-y: auto; max-width: 640px;
		margin: 0 auto; background: var(--page); color: var(--ink); border-radius: 14px 14px 0 0;
		padding: 6px 0 max(8px, env(safe-area-inset-bottom)); box-shadow: 0 -4px 16px rgba(0, 0, 0, 0.25);
		display: flex; flex-direction: column;
	}
	.menu-title { padding: 8px 18px; font-size: 14px; opacity: 0.7; }
	.menu button
	{
		text-align: left; padding: 12px 18px; border: none; background: none; color: var(--ink); font: inherit;
		font-size: 16px; cursor: pointer; touch-action: manipulation;
	}
	.tools button, .makes button, .pill, .switch button
	{
		height: 34px; padding: 0 14px; border: 1px solid var(--line); border-radius: 17px; background: none; flex: none;
		color: var(--ink); font: inherit; font-size: 15px; cursor: pointer; touch-action: manipulation;
		display: inline-flex; align-items: center; text-decoration: none;
	}
	.tools button:disabled, .pill:disabled { opacity: 0.4; }
	.pill.strong { border-color: var(--select); color: var(--select); font-weight: 600; }
	.bar
	{
		min-width: 44px; height: 40px; border: none; border-radius: 20px; background: none; color: var(--select);
		font: inherit; font-size: 16px; padding: 0 12px; cursor: pointer; touch-action: manipulation;
	}
	.body
	{
		flex: 1; min-height: 0; overflow-y: auto; display: flex; flex-direction: column; gap: 8px;
		padding: 10px 12px max(10px, env(safe-area-inset-bottom));
	}
	.side, .main { display: flex; flex-direction: column; gap: 8px; min-width: 0; }
	.code { display: flex; justify-content: center; }
	.code.flash canvas { outline: 4px solid var(--select); }
	/* dark page: a wider white margin round the code, on screen only, so a camera finds its edge (owner 2026-12-20) */
	:global(.dark) .code canvas { background: #fff; padding: 16px; box-sizing: border-box; }
	.code.hidden { display: none; }
	.code canvas
	{
		width: min(100%, 340px, calc(var(--room) * 0.45)); height: auto; image-rendering: pixelated; border-radius: 4px;
	}
	.camera { display: flex; flex-direction: column; align-items: center; gap: 8px; }
	/* the camera as a square the page's width, cut from the picture's middle: big enough to see a blur (owner 2026-12-20) */
	.camera { align-self: stretch; }
	.camera video
	{
		display: block; width: 100%; height: 100%; object-fit: cover; background: #000; touch-action: none;
	}
	.lens { position: relative; width: 100%; aspect-ratio: 1; overflow: hidden; border-radius: 8px; background: #000; }
	.box
	{
		position: absolute; left: 50%; top: 50%; transform: translate(-50%, -50%); border: 2px solid rgba(255, 255, 255, 0.8); border-radius: 6px;
		box-shadow: 0 0 0 1px rgba(0, 0, 0, 0.4); pointer-events: none;
	}
	.torch
	{
		position: absolute; left: 8px; top: 8px; width: 40px; height: 40px; border: none; border-radius: 20px;
		background: rgba(0, 0, 0, 0.55); color: #fff; display: grid; place-items: center; padding: 0;
	}
	.torch.on { color: #ffd54a; }
	.switch-camera, .camera-list, .mirror.second { left: 56px; }
	.mirror { left: 104px; }
	.camera-list { position: absolute; top: 8px; width: 40px; height: 40px; opacity: 0; cursor: pointer; font-size: 16px; }
	.camera video.mirrored { transform: scaleX(-1); }
	.torch:disabled { opacity: 0.6; }
	.camera-row { display: flex; align-items: center; gap: 12px; }
	.timing { display: flex; align-items: center; gap: 4px; font-size: 14px; }
	.scanlog summary { cursor: pointer; font-size: 14px; }
	.scanlog .row { display: flex; gap: 8px; flex-wrap: wrap; margin: 6px 0; }
	.scanlog pre { margin: 0; font-size: 11px; max-height: 40vh; overflow: auto; white-space: pre; }
	.zoom
	{
		position: absolute; right: 8px; top: 8px; padding: 2px 8px; border-radius: 10px; font-size: 13px;
		background: rgba(0, 0, 0, 0.55); color: #fff; pointer-events: none;
	}
	.ring
	{
		position: absolute; width: 56px; height: 56px; margin: -28px 0 0 -28px; border: 2px solid #fff;
		border-radius: 50%; box-shadow: 0 0 0 1px rgba(0, 0, 0, 0.5); pointer-events: none;
	}
	.info { margin: 0; font-size: 14px; color: var(--faint); overflow-wrap: anywhere; }
	.info.bad { color: var(--error); }
	.found { display: flex; flex-direction: column; gap: 4px; }
	.found button
	{
		text-align: left; padding: 8px 10px; border: 1px solid var(--line); border-radius: 8px; background: none;
		color: var(--ink); font: inherit; font-size: 14px; cursor: pointer; overflow-wrap: anywhere;
	}
	.found button.on { border-color: var(--select); }
	.wifi { display: flex; flex-direction: column; gap: 4px; font-size: 15px; }
	.wifi b { overflow-wrap: anywhere; }
	.row { display: flex; flex-wrap: wrap; gap: 6px; }
	.row:empty { display: none; }
	.switch { display: flex; gap: 6px; flex-wrap: wrap; }
	.switch button.on { border-color: var(--select); color: var(--select); }
	/* turned sideways: the code on the left, what it holds on the right (owner 2026-12-17) */
	@media (orientation: landscape) and (min-width: 560px)
	{
		.body { flex-direction: row; align-items: flex-start; gap: 16px; }
		.side { flex: none; position: sticky; top: 0; }
		.side:not(:has(.camera, .code:not(.hidden))) { display: none; }
		.main { flex: 1; }
		/* the room under the two bars at the top: a phone turned sideways is short (owner 2026-12-20) */
		.code canvas { width: min(340px, calc(var(--room) - 150px), 45vw); }
		.lens { width: min(45vw, calc(var(--room) - 110px)); }
		.code canvas.tall { width: auto; height: min(520px, calc(var(--room) - 150px)); }
		.code canvas.wide { width: min(520px, 45vw); }
	}
	.code canvas.tall { width: auto; height: min(340px, calc(var(--room) * 0.45)); max-width: 100%; }
	.code canvas.wide { width: min(100%, 520px); }
	.settings { border: 1px solid var(--line); border-radius: 8px; padding: 0 10px; }
	.settings[open] { padding-bottom: 10px; }
	.settings summary { padding: 10px 0; font-size: 15px; cursor: pointer; overflow-wrap: anywhere; }
	.settings[open] summary { margin-bottom: 4px; }
	.fold, .choices, .table { display: flex; flex-direction: column; gap: 8px; min-width: 0; }
	.grid
	{
		display: grid; grid-template-columns: auto minmax(0, 300px); justify-content: start; gap: 8px 10px; align-items: center;
		font-size: 15px;
	}
	.grid select, .grid input, .weights input
	{
		font: inherit; font-size: 15px; height: 34px; padding: 0 8px; border: 1px solid var(--line); border-radius: 8px;
		background: var(--page); color: var(--ink); min-width: 0;
	}
	.unit { display: flex; align-items: center; gap: 8px; }
	.unit input { width: 80px; }
	.scores { width: 100%; max-width: 440px; border-collapse: collapse; font-size: 14px; font-variant-numeric: tabular-nums; }
	.scores th, .scores td { padding: 5px 6px; text-align: right; border-bottom: 1px solid var(--line); }
	.scores th:first-child, .scores td:first-child { text-align: left; white-space: nowrap; }
	.scores th { font-weight: 500; color: var(--faint); }
	.scores tbody tr { cursor: pointer; }
	.scores tr.on td { color: var(--select); font-weight: 600; }
	.hint { margin: 0; font-size: 13px; color: var(--faint); }
	.weights { display: flex; flex-wrap: wrap; align-items: center; gap: 6px 10px; font-size: 15px; }
	.weights .caption { flex-basis: 100%; }
	.weights label { display: inline-flex; align-items: center; gap: 4px; }
	.weights input { width: 3em; padding: 0 4px; }
	.check { display: flex; align-items: center; gap: 8px; font-size: 15px; }
	.check input { width: 20px; height: 20px; }
	.code canvas.styled { image-rendering: auto; }
	:global(.dark) .code canvas.styled { background: none; padding: 0; }
	.caption { font-size: 14px; color: var(--faint); }
	.sets, .parts, .swatches { display: flex; flex-wrap: wrap; gap: 6px; }
	.set, .parts button
	{
		display: inline-flex; align-items: center; gap: 2px; min-height: 34px; padding: 0 8px; border: 1px solid var(--line);
		border-radius: 8px; background: var(--page); color: var(--ink); font: inherit; font-size: 14px;
	}
	.set i { width: 10px; height: 20px; border-radius: 2px; }
	.set span { margin-left: 4px; }
	.parts i { width: 16px; height: 16px; border-radius: 50%; border: 1px solid var(--line); margin-right: 4px; }
	.parts button.on { border-color: var(--select); color: var(--select); font-weight: 600; }
	.swatch
	{
		width: 34px; height: 34px; border-radius: 50%; border: 1px solid var(--line); padding: 0; position: relative;
		display: inline-flex; align-items: center; justify-content: center; font-size: 18px; color: var(--ink); background: var(--page);
	}
	.swatch.on { outline: 3px solid var(--select); outline-offset: 1px; }
	.swatch.other input { position: absolute; inset: 0; opacity: 0; width: 100%; height: 100%; cursor: pointer; }
	.code canvas.handled { touch-action: none; }
	.menu.saved { padding: 10px 12px max(12px, env(safe-area-inset-bottom)); gap: 8px; }
	.menu.print { max-height: calc(var(--qr-room, 100vh) * 0.92); overflow-y: auto; }
	/* the sheet scrolls, its parts keep their height: in a short sheet (a phone, a tablet's keyboard up)
	   the copies list had shrunk to nothing (owner 2026-12-21) */
	.menu.print > * { flex: none; }
	.print .form { display: grid; grid-template-columns: auto 1fr; gap: 6px 10px; align-items: center; }
	.print .form input, .print .form select, .print .sheet-list input
	{
		font: inherit; font-size: 16px; height: 36px; padding: 0 8px; border: 1px solid var(--line); border-radius: 8px;
		background: var(--page); color: var(--ink); min-width: 0; max-width: 140px;
	}
	.print .margins { display: flex; flex-wrap: wrap; gap: 6px; }
	.print .margins label { display: flex; flex-direction: column; font-size: 13px; color: var(--faint); }
	.print .margins input { width: 64px; }
	.print .check { display: flex; align-items: center; gap: 6px; font-size: 15px; }
	.print .sheet-list { display: flex; flex-direction: column; gap: 4px; max-height: 30vh; overflow-y: auto; }
	.print .stepper { display: flex; align-items: center; gap: 6px; font-size: 15px; }
	.print .stepper input { width: 64px; text-align: center; }
	.menu.saved .stepper button.pill
	{
		width: 40px; padding: 0; font-size: 22px; line-height: 1; flex: none;
		display: inline-flex; align-items: center; justify-content: center;
	}
	.menu.saved .preview
	{
		position: sticky; top: -10px; z-index: 1; margin: -10px -12px 0; padding: 10px 12px 8px; background: var(--page);
		border-bottom: 1px solid var(--line); display: flex; flex-direction: column; gap: 6px; flex: none;
	}
	.menu.saved .preview-pic { height: min(30vh, calc(var(--qr-room, 100vh) * 0.3)); display: flex; justify-content: center; align-items: center; }
	.menu.saved .preview-pic :global(svg) { height: 100%; width: auto; max-width: 100%; }
	.menu.saved .preview textarea
	{
		resize: none; flex: none; height: 3.4em; font: inherit; font-size: 14px; padding: 4px 8px; border: 1px solid var(--line); border-radius: 8px;
		background: transparent; color: inherit;
	}
	.print .pager { align-items: center; justify-content: center; }
	.sheet-preview { width: min(100%, 360px); margin: 0 auto; background: #fff; box-shadow: 0 0 0 1px var(--line); }
	.sheet-preview :global(svg) { display: block; width: 100%; height: 100%; }
	.full
	{
		position: fixed; inset: 0; z-index: 100; background: #fff; display: flex; align-items: center; justify-content: center;
		touch-action: manipulation;
	}
	.menu.saved .menu-title { padding: 0 2px; }
	.menu.saved .row { display: flex; flex-wrap: wrap; gap: 6px; }
	.menu.saved button.pill
	{
		height: 34px; padding: 0 12px; border: 1px solid var(--line); border-radius: 17px; font-size: 15px; text-align: center;
	}
	.menu.saved button.pill.strong { border-color: var(--select); color: var(--select); }
	.menu.saved .kept button.pill { padding: 0 10px; font-size: 14px; }
	.ask { border: 1px solid var(--select); border-radius: 10px; padding: 8px 10px; }
	.ask p { margin: 0 0 6px; font-size: 15px; }
	.search, .rename
	{
		font: inherit; font-size: 16px; height: 38px; padding: 0 10px; border: 1px solid var(--line); border-radius: 8px;
		background: var(--page); color: var(--ink); min-width: 0;
	}
	.kept { display: flex; align-items: center; gap: 6px; padding: 6px 0; border-top: 1px solid var(--line); }
	.kept .open, .kept .rename { flex: 1 1 auto; min-width: 0; }
	.menu.saved .kept .open
	{
		display: flex; flex-direction: column; align-items: flex-start; text-align: left; border: none; background: none;
		color: var(--ink); font: inherit; padding: 4px 0;
	}
	.kept.on .name { color: var(--select); }
	.kept .name { font-size: 16px; font-weight: 600; overflow-wrap: anywhere; }
	.kept .sub { font-size: 13px; color: var(--faint); }
	.grid textarea
	{
		font: inherit; font-size: 15px; padding: 6px 8px; border: 1px solid var(--line); border-radius: 8px; resize: vertical;
		background: var(--page); color: var(--ink); min-width: 0; min-height: 34px; box-sizing: border-box; field-sizing: content; max-height: 4.5em;
	}
	.icons summary { font-size: 15px; padding: 4px 0; }
	.iconlist { display: grid; grid-template-columns: repeat(auto-fill, minmax(44px, 1fr)); gap: 4px; max-width: 520px; }
	.iconpick { height: 44px; border: 1px solid var(--line); border-radius: 8px; background: var(--page); padding: 8px; }
	.iconpick img { width: 100%; height: 100%; display: block; }
	.warn { color: var(--bad, #b91c1c); }
	/* a wide column: the choices beside the mask table */
	.main { container-type: inline-size; }
	@container (min-width: 760px)
	{
		.fold { flex-direction: row; align-items: flex-start; gap: 24px; }
		.table { flex: 0 1 440px; }
	}
	/* upright with the Code or Style fold open: the code at half the width and the text box pinned at the top */
	@media not ((orientation: landscape) and (min-width: 560px))
	{
		.pinned .body { padding-top: 0; }
		.pinned .side { position: sticky; top: 0; z-index: 2; background: var(--page); padding-top: 8px; }
		.pinned .code canvas, .pinned .code canvas.wide { width: 50vw; height: auto; }
		.pinned .code canvas.tall { width: auto; height: 50vw; }
		.pinned textarea.text    /* the code's text only, not the Style fold's texts (owner 2026-12-21) */
		{
			position: sticky; top: var(--side); z-index: 2; min-height: 0; resize: none; field-sizing: content;
			box-sizing: border-box; max-height: calc(2lh + 18px); overflow-y: auto; box-shadow: 0 6px 6px -4px var(--page);
		}
	}
	textarea
	{
		font: inherit; font-size: 16px; padding: 8px 10px; border: 1px solid var(--line); border-radius: 8px;
		background: var(--page); color: var(--ink); resize: vertical; min-height: 80px;
	}
</style>
