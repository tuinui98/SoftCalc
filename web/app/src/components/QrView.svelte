<!-- QrView.svelte - ⋮ > QR code: a text as a QR code, and codes read from the camera or a picture
     (owner 2026-12-16: web QR plan, round W1; the desktop's QR & Barcode window).
     The code is drawn from the text box as it is typed (level M, else L, as the desktop). Opened
     from a History line, Result / Line / Line = result choose what goes in. Camera reads codes
     from the back camera until one is found; Picture reads a picture file; Clipboard takes the
     clipboard's text or picture where the browser lets it. A code read shows what it holds, with
     its own button (Open link, Call, Message, E-mail, Map), the Wi-Fi password to copy, or Add to
     definitions for a `:qr defs` text; several codes in a picture are listed to choose from.
     Nothing is opened or joined by reading. Save keeps PNG and SVG; Copy the text. -->
<script lang="ts">
	import { onDestroy, onMount, tick } from "svelte";
	import type { Calculator } from "../lib/calc";
	import { copySecret, copyText } from "../lib/clipboard";
	import { openFile, readClipboard, vibrate } from "../lib/handset";
	import { exportNames } from "../lib/transfer";
	import { inApp, pickFiles, saveFiles } from "../lib/files";
	import { tapOn } from "../lib/repeat";
	import { AUTO, draw, make, read, type QrMade } from "../lib/qr/code";
	import { brief, kind, type QrFound } from "../lib/qr/kind";
	import { definitions, fileOf, opener, type QrStart } from "../lib/qr/actions";
	import { FORMS, LINK, MAKERS, PROMPTPAY, WIFI, makerFor, type FieldValue, type Maker } from "../lib/qr/makers";
	import { readFields, type QrEdit } from "../lib/qr/fields";
	import QrMakeSheet from "./QrMakeSheet.svelte";

	let { calc, start, onclose, oninsert }: {
		calc: Calculator;
		start: QrStart;
		onclose: () => void;
		oninsert: (text: string) => void;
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
	let readFrom = $state("");
	let showPassword = $state(false);
	let scanning = $state(false);
	let canvas: HTMLCanvasElement;
	let video: HTMLVideoElement | undefined = $state();
	let stream: MediaStream | null = null;
	let scanTimer: ReturnType<typeof setTimeout> | undefined;
	let drawTimer: ReturnType<typeof setTimeout> | undefined;
	let drawing = 0;
	let maker: Maker | null = $state(null);    // the form open (Link, Wi-Fi, PromptPay, Make's kinds)
	let menu: "make" | "convert" | null = $state(null);
	let editing: { values: FieldValue[]; edit: QrEdit } | null = $state(null);    // Edit: the form filled in

	const what = $derived(chosen ?? (text ? kind(text) : null));
	const open = $derived(what ? opener(what) : null);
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
	const editForm = $derived(editable ? makerFor(editable) : null);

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
		if (view)
			room = { top: view.offsetTop, height: view.height };
	}

	onMount(() =>
	{
		window.visualViewport?.addEventListener("resize", fitView);
		window.visualViewport?.addEventListener("scroll", fitView);
	});

	onDestroy(() =>
	{
		window.visualViewport?.removeEventListener("resize", fitView);
		window.visualViewport?.removeEventListener("scroll", fitView);
		stopCamera();
		clearTimeout(drawTimer);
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
		let result: QrMade;
		try
		{
			result = await make(now, AUTO);
		}
		catch (error)
		{
			say(`Could not load the QR library: ${String(error)}`, true);
			return;
		}
		if (ticket !== drawing)
			return;    // the text changed meanwhile
		made = result;
		if (!result.code)
		{
			canvas.width = canvas.height = 0;
			say(result.error ?? "", true);
			return;
		}
		draw(canvas, result.code, 8);
		const c = result.code;
		const holds = what ? what.label : "text";
		const who = brief(now);
		const head = readFrom ? `Read ${readFrom}: ${holds}` : holds[0].toUpperCase() + holds.slice(1);
		say(`${head}${who ? ` (${who})` : ""}. Version ${c.version}, level ${c.level}, mask ${c.mask}, ${c.bytes} byte${c.bytes === 1 ? "" : "s"}`
			+ (c.version > 10 ? ". A large code: an older phone may not read it; a shorter text helps" : ""));
	}

	function typed()
	{
		found = [];    // a new text: the list of codes read before goes too
		chosen = null;
		readFrom = "";
		showPassword = false;
		clearTimeout(drawTimer);
		drawTimer = setTimeout(() => void redraw(), 250);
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
		chosen = code;
		readFrom = from;
		showPassword = false;
		text = code.text;
		void redraw();
	}

	async function picture()
	{
		const files = await pickFiles("image/*");
		if (files.length === 0)
			return;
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
		if (!navigator.mediaDevices?.getUserMedia)
		{
			say("This browser has no camera for pages (it needs https)", true);
			return;
		}
		try
		{
			stream = await navigator.mediaDevices.getUserMedia({ video: { facingMode: "environment" }, audio: false });
		}
		catch (error)
		{
			say(`The camera did not start: ${(error as Error).name === "NotAllowedError" ? "not allowed" : String(error)}`, true);
			return;
		}
		scanning = true;
		say("Point the camera at a code");
		await tick();
		if (!video)
			return;
		video.srcObject = stream;
		await video.play().catch(() => {});
		scan();
	}

	// A frame every quarter second until a code is found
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
			const frame = document.createElement("canvas");
			frame.width = video.videoWidth;
			frame.height = video.videoHeight;
			const g = frame.getContext("2d", { willReadFrequently: true })!;
			g.drawImage(video, 0, 0);
			const codes = await read(g.getImageData(0, 0, frame.width, frame.height)).catch(() => []);
			if (!scanning)
				return;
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
		}, 250);
	}

	function stopCamera()
	{
		scanning = false;
		clearTimeout(scanTimer);
		stream?.getTracks().forEach(track => track.stop());
		stream = null;
	}

	//==================================================================
	//  What the code holds, and the code kept
	//==================================================================
	async function savePicture()
	{
		if (!made?.code)
			return;
		const big = document.createElement("canvas");
		draw(big, made.code, 12);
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

<div class="qr" role="dialog" aria-label="QR code" style:top="{room.top}px" style:height="{room.height}px"
	style:--room="{room.height}px">
	<div class="head">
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
	</div>
	<div class="body">
		<div class="side">
		{#if scanning}
			<div class="camera">
				<!-- svelte-ignore a11y_media_has_caption -->
				<video bind:this={video} playsinline muted></video>
				<button class="pill" use:tap={stopCamera}>Stop camera</button>
			</div>
		{/if}
		<div class="code" class:hidden={scanning || !made?.code} class:flash>
			<canvas bind:this={canvas} aria-label="The QR code"></canvas>
		</div>
		</div>
		<div class="main">
		<p class="info" class:bad={infoBad}>{info}</p>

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
			</div>
		{/if}

		<div class="row">
			{#if open}<a class="pill strong" href={open.href} target="_blank" rel="noopener noreferrer">{open.label}</a>{/if}
			{#if file && canOpen}<button class="pill strong" use:tap={() => void openSaved()}>{openLabel}</button>{/if}
			{#if file}<button class="pill" class:strong={!canOpen} use:tap={() => void saveFile()}>{file.label}</button>{/if}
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
		<textarea bind:this={box} bind:value={text} oninput={typed}
			onfocus={() => setTimeout(() => box?.scrollIntoView({ block: "nearest" }), 300)} rows="4" placeholder="Text for the QR code"
			autocapitalize="off" autocomplete="off" spellcheck="false" aria-label="Text"></textarea>
		<div class="row">
			<button class="pill" use:tap={() => { text = ""; typed(); }} disabled={!text}>Clear</button>
			<button class="pill" use:tap={() => void copy(text)} disabled={!text}>Copy text</button>
			<button class="pill" use:tap={() => oninsert(text)} disabled={!text}>To Input</button>
			<button class="pill" use:tap={() => void savePicture()} disabled={!made?.code}>Save picture</button>
			<button class="pill" use:tap={() => { menu = "convert"; }} disabled={!text.trim()}>Convert to ▾</button>
		</div>
		</div>
	</div>
</div>

{#if menu}
	<div class="shade" role="presentation" onclick={() => { menu = null; }}></div>
	<div class="menu" role="menu" aria-label={menu === "make" ? "Make" : "Convert to"}>
		<div class="menu-title">{menu === "make" ? "Make" : "Convert to (a name or formula)"}</div>
		{#if menu === "make"}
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

{#if maker}
	<QrMakeSheet {maker} start={editing?.values ?? null} edit={editing?.edit ?? null} onmake={value => { editing = null; madeText(value); }}
		onclose={() => { maker = null; editing = null; }} />
{/if}

<style>
	.qr
	{
		position: fixed; left: 0; right: 0; z-index: 40; display: flex; flex-direction: column;
		background: var(--page); color: var(--ink);
	}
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
		position: fixed; left: 0; right: 0; bottom: 0; z-index: 51; max-height: 75%; overflow-y: auto; max-width: 640px;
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
	.code.hidden { display: none; }
	.code canvas
	{
		width: min(100%, 340px, calc(var(--room) * 0.45)); height: auto; image-rendering: pixelated; border-radius: 4px;
	}
	.camera { display: flex; flex-direction: column; align-items: center; gap: 8px; }
	.camera video { width: min(100%, 420px); max-height: 50dvh; border-radius: 8px; background: #000; }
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
		.code canvas { width: min(340px, calc(var(--room) * 0.72), 45vw); }
		.camera video { width: min(420px, 45vw); max-height: calc(var(--room) * 0.72); }
	}
	textarea
	{
		font: inherit; font-size: 16px; padding: 8px 10px; border: 1px solid var(--line); border-radius: 8px;
		background: var(--page); color: var(--ink); resize: vertical; min-height: 80px;
	}
</style>
