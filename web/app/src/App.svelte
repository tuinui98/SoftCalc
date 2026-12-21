<!-- App.svelte - SoftCalc web app, main screen (Svelte, owner's choice 2026-11-18).
     Keys: Basic and Sci are two pages; a swipe left or right on the keys flips between them and the
     keys follow the finger, a swipe up opens the menu, "Sci ▸" / "◂ Basic" flip too. The system's
     own gestures and Back are left alone. Menus and Settings are bottom sheets. Wide screens show
     Sci beside Basic; a phone on its side puts History left and the keys right. -->
<script lang="ts">
	import { onMount, tick } from "svelte";
	import Keypad from "./components/Keypad.svelte";
	import TimersView from "./components/TimersView.svelte";
	import * as clocks from "./lib/timers";
	import CompoundView from "./components/CompoundView.svelte";
	import RandomView from "./components/RandomView.svelte";
	import GraphView from "./components/GraphView.svelte";
	import QrView from "./components/QrView.svelte";
	import { sharedStart, type QrStart } from "./lib/qr/actions";
	import { FORMS } from "./lib/qr/makers";
	import HelpView from "./components/HelpView.svelte";
	import AboutView from "./components/AboutView.svelte";
	import NamesSheet from "./components/NamesSheet.svelte";
	import Sheet from "./components/Sheet.svelte";
	import { Calculator, CRYPTO_GROUP, cryptoTargets, functionItems, stepDecimals, SUBMENU, submenuItems } from "./lib/calc";
	import { hintLines, sampleWidth } from "./lib/hintlines";
	import { MAX_SHOWN, parseTable, shownCells, tableTsv } from "./lib/table";
	import { copyText } from "./lib/clipboard";
	import type { Engine } from "./lib/engine";
	import { BASIC, SCIENTIFIC, type Key } from "./lib/keys";
	import { applyTheme, loadHints, loadTextSize, loadTheme, saveHints, saveTextSize, saveTheme, TEXT_SIZES, WIDE } from "./lib/page";
	import { closeOnTouch, holdToRepeat } from "./lib/repeat";
	import type { Store } from "./lib/store";
	import { swipeOn } from "./lib/swipe";
	import { keyTaps } from "./lib/keytap";
	import { inApp, pickFiles, saveFiles, type OutFile } from "./lib/files";
	import { isScanLink, startTiming, timeMark } from "./lib/launch";
	import { onShared, vibratePattern } from "./lib/handset";
	import { EXIT_MS, exitGuard } from "./lib/exitguard";
	import { exportNames, historyText, pcfBytes, withGraph } from "./lib/transfer";

	let { engine, store, kept, scan = false }: { engine: Engine; store: Store; kept: boolean; scan?: boolean } = $props();
	// The engine and the store are given once at start and never change
	// svelte-ignore state_referenced_locally
	const calc = new Calculator(engine, store);
	// ?word in Input opens Help at it; a bare ? opens Help (owner 2026-11-26)
	// :exit (owner 2026-11-30): the Android app closes as a second Back closes it; a browser tab stays
	calc.onexit = () =>
	{
		if (!inApp())
			return false;
		void import("@capacitor/app").then(({ App: Native }) => Native.exitApp());
		return true;
	};
	calc.onhelp = query =>
	{
		helpQuery = query.length > 0 ? query : null;
		if (query.length === 0)
			helpTopic = null;
		helpOpen = true;
	};
	// A timer or alarm is done: the sound as Timers' option says (owner 2026-11-28), and a buzz on a phone
	// A :qr line: its text drawn; :qr alone the clipboard's text or picture; :qr wifi alone its form (round W2)
	calc.onqr = action =>
	{
		if (typeof action.text === "string")
			qrStart = { text: action.text };
		else if (action.clipboard)
			qrStart = { read: "clipboard" };
		else if (action.make === "wifi")
			qrStart = { make: "wifi" };
	};

	calc.ondone = (countdown, late) =>
	{
		if (late)
			return;
		if (calc.timers.sound === "once")
			beep();
		else if (calc.timers.sound === "repeat")
		{
			soundUntil = Date.now() + 60_000;
			sounding = true;
		}
		vibratePattern([300, 150, 300, 150, 300]);
	};
	let audio: AudioContext | null = null;
	let nextBeep = 0;
	function beep()
	{
		try
		{
			audio ??= new AudioContext();
			const tone = audio.createOscillator();
			const gain = audio.createGain();
			tone.frequency.value = 880;
			gain.gain.setValueAtTime(0.25, audio.currentTime);
			gain.gain.exponentialRampToValueAtTime(0.001, audio.currentTime + 0.4);
			tone.connect(gain).connect(audio.destination);
			tone.start();
			tone.stop(audio.currentTime + 0.4);
		}
		catch
		{
			// no audio here: the History line and the buzz still tell
		}
	}
	function quiet()
	{
		soundUntil = 0;
		sounding = false;
	}
	function timerTick()
	{
		const now = Date.now();
		calc.tick(now);
		readout = clocks.readout(calc.timers, now);
		if (sounding && now >= soundUntil)
			sounding = false;
		if (sounding && now >= nextBeep)
		{
			beep();
			nextBeep = now + 2000;
		}
	}
	// F8 start / stop, Shift+F8 lap, Ctrl+F8 pause / go on, Ctrl+Shift+F8 reset (the desktop's keys)
	function timerKey(event: KeyboardEvent)
	{
		quiet();
		if (event.key !== "F8")
			return;
		const does = event.ctrlKey && event.shiftKey ? "reset" : event.ctrlKey ? (clocks.running(calc.timers) ? "pause" : "go")
			: event.shiftKey ? "lap" : "toggle";
		event.preventDefault();
		void calc.stopwatch(does);
	}
	calc.showHints = loadHints();
	const snap = () => ({
		text: calc.text, hint: calc.hint, entries: [...calc.entries], highlight: calc.highlight, settings: { ...calc.settings },
		second: calc.second, status: calc.status, loading: calc.loading, startTimes: calc.startTimes, definitions: calc.definitions, graph: [...calc.graph],
		formatsOn: calc.formatsOn,
	});
	let view = $state(snap());
	let input: HTMLInputElement;
	let historyBox: HTMLElement;
	let pagesBox: HTMLElement;
	let basicPageBox: HTMLElement | undefined = $state();
	let sciPageBox: HTMLElement | undefined = $state();
	let backBox: HTMLElement;
	let systemKeys = $state(false);
	let settingsOpen = $state(false);
	let theme = $state(loadTheme());
	let showHints = $state(calc.showHints);
	let textSize = $state(loadTextSize());
	let namesOpen = $state(false);
	let aboutOpen = $state(false);    // ⋮ > About (owner 2026-11-29)
	let helpOpen = $state(false);
	let graphOpen = $state(false);
	let compoundOpen = $state(false);
	let timersOpen = $state(false);
	// svelte-ignore state_referenced_locally
	let qrStart: QrStart | null = $state(scan ? { read: "camera", quick: true } : null);    // the Scan QR shortcut opens the camera    // the QR view, open when set (owner 2026-12-16, web QR W1)
	let readout = $state("");    // stopwatch, timers, alarms at the right of the hint line (owner 2026-11-28)
	let soundUntil = 0;          // a repeating sound goes on until then (or a key, a tap)
	let sounding = $state(false);
	let randomOpen = $state(false);
	let randomInner = $state(false);    // a menu open on the Random page
	let randomView: RandomView | undefined = $state();
	let graphInner = $state(false);    // a menu or the editor open on the Graph
	let graphView: GraphView | undefined = $state();
	let qrInner = $state(0);
	let timersInner = $state(0);    // a countdown's page and its menu or edit, or an edit in the lists
	let timersView: TimersView | undefined = $state();    // layers open in the QR view (Saved, Print several over it, a form...)
	let qrView: QrView | undefined = $state();
	let helpTopic: string | null = $state(null);
	let helpQuery: string | null = $state(null);    // ?word typed in Input (owner 2026-11-26)
	let hintOpen = $state(false);    // a long hint is cut to one line; a tap shows all of it (owner 2026-11-18)
	// Owner 2026-11-26: a hint line too narrow for MIN_CHARS characters takes two lines, kept while
	// the width stays; never switched by the text (hintlines.ts)
	let hintBox: HTMLElement | undefined = $state();
	let hintTwo = $state(false);

	function fitHint()
	{
		if (!hintBox)
		{
			return;
		}
		const style = getComputedStyle(hintBox);
		const room = hintBox.clientWidth - parseFloat(style.paddingLeft) - parseFloat(style.paddingRight);
		hintTwo = hintLines(sampleWidth(hintBox), room) === 2;
	}

	$effect(() =>
	{
		if (!hintBox)
		{
			return;
		}
		fitHint();
		const watcher = new ResizeObserver(() => fitHint());    // a narrower window may need the second line
		watcher.observe(hintBox);
		return () => watcher.disconnect();
	});
	let wide = $state(matchMedia(WIDE).matches);
	let sheet: { title: string; items: string[]; done: (item: string | null) => void; back: () => void } | null = $state(null);
	let sheetLevel = $state(1);    // how deep the list shown is: ⋮, Functions, a group, a submenu

	//==================================================================
	//  Pages: the shown one moves by dx; the other one sits next to it,
	//  on the side the finger comes from (dir), and follows
	//==================================================================
	let sci = $state(false);
	let dx = $state(0);
	let dir = $state(1);           // +1: the other page is on the left; -1: on the right
	let sliding = $state(false);   // CSS transition on (a finished swipe, or a tap on Sci / Basic)
	let pageWidth = $state(1);    // state: the other page's place depends on it (owner 2026-11-18: glitch on the first swipe)

	const shown = $derived(`transform: translateX(${dx}px)`);
	const other = $derived(`transform: translateX(${dx + (dir > 0 ? -pageWidth : pageWidth)}px)`);
	const otherVisible = $derived(dx !== 0 || sliding);

	function dragMove(offset: number)
	{
		sliding = false;
		pageWidth = pagesBox.clientWidth || 1;
		dx = offset;
		if (offset !== 0)
		{
			dir = offset > 0 ? 1 : -1;
		}
	}

	// From where the pages are now, flip (or settle back) with the CSS transition
	async function settle(flip: boolean)
	{
		if (flip)
		{
			// The incoming page becomes the shown one, at the same place on the screen
			sci = !sci;
			dx = dx - dir * pageWidth;
			dir = -dir;
		}
		await tick();
		startSlide();
	}

	// The start place is drawn first (reading the size makes the browser apply it), then the
	// transition takes the pages to dx 0. No requestAnimationFrame: it may not run at all.
	function startSlide()
	{
		void pagesBox.offsetWidth;
		sliding = true;
		dx = 0;
		const slide = ++slideCount;
		setTimeout(() => { if (slide === slideCount) sliding = false; }, 400);    // in case no transitionend comes
	}
	let slideCount = 0;

	function dragEnd(offset: number, velocity: number)
	{
		const far = Math.abs(offset) > pageWidth * 0.3;
		const flick = Math.abs(offset) > 40 && Math.abs(velocity) > 0.6 && Math.sign(velocity) === Math.sign(offset);
		settle(offset !== 0 && (far || flick));
	}

	// A tap on "Sci ▸" (Sci comes from the left) or "◂ Basic" (Basic comes from the right)
	async function flipTo(toSci: boolean)
	{
		if (sci === toSci)
		{
			return;
		}
		pageWidth = pagesBox.clientWidth || 1;
		sliding = false;
		// The incoming page starts beside the old one (which is still in place), then both slide
		sci = toSci;
		dx = toSci ? -pageWidth : pageWidth;
		dir = toSci ? -1 : 1;
		await tick();
		startSlide();
	}

	// Only the page's own slide counts: a key's press effect also ends with a transitionend that
	// bubbles up, and stopping the slide on it made the pages jump on a phone (owner 2026-11-18)
	function slid(event: TransitionEvent)
	{
		if (event.target === event.currentTarget && event.propertyName === "transform")
		{
			sliding = false;
		}
	}

	//==================================================================
	//  Sheets
	//==================================================================
	// A list to pick from at a level; Back answers BACK, so the list before it shows again (owner 2026-12-21)
	const BACK = "\u0000back";
	function pick(title: string, items: string[], level = 1): Promise<string | null>
	{
		return new Promise(resolve =>
		{
			sheetLevel = level;
			sheet = { title, items, done: item => { sheet = null; resolve(item); }, back: () => { sheet = null; resolve(BACK); } };
		});
	}

	// Lists one after another: each step gives its list from the answers so far, and its answer or null when it
	// is the last; Back goes to the step before, and from the first answers BACK (to the list that opened them)
	type Step = (answers: string[]) => { title: string; items: string[] } | null;
	async function pickSteps(steps: Step[], base: number): Promise<string[] | typeof BACK | null>
	{
		const answers: string[] = [];
		for (let i = 0; i < steps.length;)
		{
			const list = steps[i](answers);
			if (!list)
				break;
			const got = await pick(list.title, list.items, base + i + 1);
			if (got === BACK)
			{
				if (i === 0)
					return BACK;
				answers.pop();
				i--;
				continue;
			}
			if (got === null)
				return null;
			answers.push(got);
			i++;
		}
		return answers;
	}

	const YOURS = "Your functions";

	// base: the levels under it (1 from the ⋮ menu); true when Back left its first list
	async function openFunctions(base = 0): Promise<boolean>
	{
		const mine = calc.definitions.functions.map(fn => fn.name);
		const got = await pickSteps([
			() => ({ title: "Functions", items: [...(mine.length > 0 ? [YOURS] : []), ...Object.keys(calc.catalog.functions)] }),
			([group]) => ({ title: group, items: group === YOURS ? mine : functionItems(calc.catalog, group) }),
			([group, name]) =>
			{
				const inner = submenuItems(calc.catalog, group, name);
				return inner ? { title: `${group}: ${name.slice(0, -SUBMENU.length)}`, items: inner } : null;
			},
		], base);
		if (got === BACK)
			return true;
		const name = got?.[got.length - 1];
		if (got && got.length >= 2 && name) await calc.insertFunction(name);
		focusInput();
		return false;
	}

	// Currency: the common ones first, then the coins (prices from CoinGecko), then the other ECB codes
	function currencyCodes(): string[]
	{
		const common = calc.catalog.conversions.Currency ?? [];
		const all = ((calc.catalog as unknown as { currencies?: string[] }).currencies ?? []).filter(code => !common.includes(code));
		return [...common, "BTC", "ETH", "TRX", "USDT", ...all];
	}

	async function openConversions(base = 0): Promise<boolean>
	{
		const groups = Object.keys(calc.catalog.conversions);
		const zones = groups.indexOf("Time zone");
		if (calc.catalog.crypto)
			groups.splice(zones < 0 ? groups.length : zones, 0, CRYPTO_GROUP);
		const unitsOf = (group: string) => group === "Currency" ? currencyCodes() : calc.catalog.conversions[group] ?? [];
		const got = await pickSteps([
			() => ({ title: "Conversions", items: groups }),
			([group]) => group === CRYPTO_GROUP ? { title: CRYPTO_GROUP, items: Object.keys(calc.catalog.crypto ?? {}) }
				: { title: `${group}: from`, items: unitsOf(group) },
			([group, second]) => group === CRYPTO_GROUP ? { title: `${second}: from`, items: calc.catalog.crypto?.[second] ?? [] }
				: { title: `${second} to`, items: unitsOf(group).filter(unit => unit !== second) },
			([group, coin, from]) => group === CRYPTO_GROUP ? { title: `${from} to`, items: cryptoTargets(calc.catalog, coin, from) } : null,
		], base);
		if (got === BACK)
			return true;
		if (got && got[0] === CRYPTO_GROUP && got.length === 4)
			await calc.insertConversion(got[2], got[3]);
		else if (got && got[0] !== CRYPTO_GROUP && got.length === 3)
			await calc.insertConversion(got[1], got[2]);
		focusInput();
		return false;
	}

	async function openMore()
	{
		const choice = await pick("SoftCalc", ["Functions", "Conversions", "Variables", "Graph", "Compound", "Random", "Timers", "QR code", "Settings", "Export", "Import", "Help", "About", "Clear History"]);
		// Back in a list it opened comes back here
		if (choice === "Functions") { if (await openFunctions(1)) await openMore(); }
		else if (choice === "Conversions") { if (await openConversions(1)) await openMore(); }
		else if (choice === "Variables") namesOpen = true;
		else if (choice === "Settings") settingsOpen = true;
		else if (choice === "Graph") graphOpen = true;
		else if (choice === "Compound") compoundOpen = true;
		else if (choice === "Random") randomOpen = true;
		else if (choice === "Timers") timersOpen = true;
		else if (choice === "QR code") qrStart = {};
		else if (choice === "Help") { helpTopic = null; helpOpen = true; }
		else if (choice === "About") { aboutOpen = true; }
		else if (choice === "Export") { if (await exportFiles()) await openMore(); }
		else if (choice === "Import") await importFiles();
		else if (choice === "Clear History") calc.clearHistory();
	}

	//==================================================================
	//  Export and Import: the desktop's history.jsonl, .pcf and decks zip (owner 2026-11-19, 2026-11-23)
	//==================================================================
	const HISTORY_ITEM = "History";
	const NAMES_ITEM = "Variables and functions";
	const DECKS_ITEM = "My card decks";
	const ALL_ITEM = "All";

	// true when Back left the list (to the ⋮ menu)
	async function exportFiles(): Promise<boolean>
	{
		const what = await pick("Export", [HISTORY_ITEM, NAMES_ITEM, DECKS_ITEM, ALL_ITEM], 2);
		if (what === BACK)
		{
			return true;
		}
		if (!what)
		{
			return false;
		}
		try
		{
			const files: OutFile[] = [];
			const names = exportNames();
			if (what === HISTORY_ITEM || what === ALL_ITEM)
			{
				// The .pcf's octet-stream downloads in Chrome on Android, its ndjson did not (owner 2026-11-19)
				files.push({ name: names.history, type: "application/octet-stream",
					bytes: new TextEncoder().encode(historyText(calc.historyLines())) });
			}
			if (what === NAMES_ITEM || what === ALL_ITEM)
			{
				files.push({ name: names.definitions, type: "application/octet-stream", bytes: pcfBytes(withGraph(await calc.definitionsText(), calc.graph)) });
			}
			const decks = what === DECKS_ITEM || what === ALL_ITEM ? calc.decksFile() : null;
			if (decks)
			{
				files.push({ name: names.decks, type: "application/zip", bytes: decks });
			}
			else if (what === DECKS_ITEM)
			{
				calc.say("No card decks of your own to export: Random > Cards > New deck makes one");
				focusInput();
				return false;
			}
			const where = await saveFiles(files);
			calc.say(files.length === 1 ? `Saved to ${where}: ${files[0].name}` : `Saved ${files.length} files to ${where}`);
		}
		catch (error)
		{
			calc.say("Not exported: " + (error instanceof Error ? error.message : String(error)));
		}
		focusInput();
		return false;
	}

	async function importFiles()
	{
		const files = await pickFiles();
		for (const file of files)
		{
			try
			{
				await calc.importFile(file.name, new Uint8Array(await file.arrayBuffer()));
			}
			catch (error)
			{
				calc.say(`${file.name}: not imported: ` + (error instanceof Error ? error.message : String(error)));
			}
		}
		focusInput();
	}

	//==================================================================
	//  Calculator
	//==================================================================
	onMount(() =>
	{
		applyTheme(theme);
		calc.syncNotifications();    // the app: Android rings while it is away (owner 2026-11-29)
		const unsubscribe = calc.subscribe(async () =>
		{
			const before = view.entries.length;
			if (calc.hint !== view.hint)
			{
				hintOpen = false;
			}
			view = snap();
			await tick();
			input.value = calc.text;
			input.setSelectionRange(calc.caret, calc.selectedTo);    // 2nd keeps a selection (owner 2026-11-28)
			if (view.entries.length !== before)
			{
				historyBox.scrollTo({ top: historyBox.scrollHeight });
			}
		});
		const media = matchMedia(WIDE);
		const onWide = () => { wide = media.matches; dx = 0; sliding = false; };
		media.addEventListener("change", onWide);
		const unswipe = swipeOn(pagesBox, {
			move: offset => { if (!wide) dragMove(offset); },
			end: (offset, velocity) => { if (!wide) dragEnd(offset, velocity); },
			up: () => { openMore(); },
		});
		const unhold = holdToRepeat(backBox, () => { focusInput(); calc.backspace(); });
		// The key is the one on the page being shown, where it will be when the slide ends
		const untap = keyTaps(pagesBox, () => (wide ? pagesBox : sci ? sciPageBox : basicPageBox) ?? pagesBox,
			id => { const key = [...BASIC, ...SCIENTIFIC].find(item => item.id === id); if (key) void press(key); });
		const sizer = new ResizeObserver(() => { pageWidth = pagesBox.clientWidth || 1; });
		sizer.observe(pagesBox);
		const ticker = setInterval(timerTick, 100);
		// owner 2026-12-02: a browser tab closed with a timer or alarm set asks first (the browser's own question), as
		// they would not ring; the Android app rings them anyway
		const leaving = (event: BeforeUnloadEvent) =>
		{
			if (!inApp() && calc.timers.countdowns.length > 0)
			{
				event.preventDefault();
				event.returnValue = "";
			}
		};
		addEventListener("beforeunload", leaving);
		return () =>
		{
			clearInterval(ticker);
			removeEventListener("beforeunload", leaving);
			unsubscribe(); unswipe(); unhold(); untap(); sizer.disconnect();
			media.removeEventListener("change", onWide);
		};
	});

	// The bar on top of Input while the engine loads (owner 2026-11-19): after each step, how far it
	// goes and in how many ms, about a phone's time for the next step. It slows as it nears the mark,
	// and a quicker step only makes it jump on to the next one.
	const LOAD_BAR: Record<string, [number, number]> = {
		page: [0.15, 600], worker: [0.65, 2500], python: [0.75, 300], unpack: [0.92, 800], import: [1, 400], done: [1, 150],
	};
	let barMoving = $state(false);    // first drawn empty, so its first move shows
	onMount(() => { requestAnimationFrame(() => requestAnimationFrame(() => { barMoving = true; })); });

	// The Scan QR shortcut while the app runs (owner 2026-12-21): the QR view's camera, opened again if it was open
	onMount(() =>
	{
		if (!inApp())
			return;
		let handle: { remove(): Promise<void> } | null = null;
		let launched = scan;    // Capacitor also hands the launch link over: the camera is opening already
		// a text another app shared: a place into the Place form, else into a QR code (owner 2026-12-21, W6)
		void onShared(async shared =>
		{
			qrStart = null;
			await tick();
			qrStart = sharedStart(shared);
		});
		void import("@capacitor/app").then(async ({ App: Native }) =>
		{
			handle = await Native.addListener("appUrlOpen", async ({ url }) =>
			{
				if (!isScanLink(url))
					return;
				if (launched)
				{
					launched = false;
					return;
				}
				startTiming();
				timeMark("link");
				qrStart = null;
				await tick();
				qrStart = { read: "camera", quick: true };
			});
		});
		return () => void handle?.remove();
	});
	const bar = $derived(barMoving ? LOAD_BAR[view.loading] ?? [1, 150] : [0, 0]);

	const status = $derived(view.second ? "2nd"
		: kept ? view.status : view.status + " (this browser does not keep History)");

	// Every key, ⌫, a History tap and a menu pick bring the focus back to Input, so the caret
	// shows and the next key needs no tap on Input first (owner 2026-11-18). Only when it is not
	// already there: with the system keyboard on, refocusing would bring back a keyboard the
	// user just put away.
	function focusInput()
	{
		if (document.activeElement !== input)
		{
			input.focus({ preventScroll: true });
		}
	}

	async function press(key: Key)
	{
		focusInput();
		calc.select(input.selectionStart ?? calc.caret, input.selectionEnd ?? calc.caret);    // a key may go around it (wrap.ts)
		try
		{
			const menu = await calc.press(calc.resolve(key));
			if (menu === "func") await openFunctions();
			else if (menu === "units") await openConversions();
		}
		finally
		{
			if (key.id !== "2nd")
			{
				calc.clearSelection();    // 2nd keeps it for the key after (owner 2026-11-28)
			}
		}
		focusInput();
	}

	function onInput(event: Event)
	{
		const box = event.target as HTMLInputElement;
		calc.typed(box.value, box.selectionStart ?? box.value.length);
	}

	function onKey(event: KeyboardEvent)
	{
		if (event.key === "Enter") { event.preventDefault(); calc.submit(); }
		else if (event.key === "ArrowUp") { event.preventDefault(); calc.walk(true); }
		else if (event.key === "ArrowDown") { event.preventDefault(); calc.walk(false); }
		else if (event.key === "Escape") { if (!calc.dropAutoAnswer()) calc.cancelWalk(); }
	}

	async function toggleKeyboard()
	{
		systemKeys = !systemKeys;
		await tick();
		input.blur();
		input.focus();
	}

	const outside = (box: HTMLElement) => ({ destroy: closeOnTouch(box, () => { settingsOpen = false; }) });

	//==================================================================
	//  History line menu: a long press (or a right click) on a line
	//==================================================================
	async function openEntryMenu(index: number)
	{
		const entry = calc.entries[index];
		if (!entry || entry.kind === "notice")
		{
			return;
		}
		// Only a calculated line has a result worth using again (not "Variable Added" or an error)
		const result = entry.kind === "result";
		const table = result ? parseTable(entry.text) : null;
		// the line's name or formula for another program (the desktop's Copy as and QR code as; web QR W2)
		const formable = !entry.input.startsWith(":") && entry.input.trim().length > 0;
		const choice = await pick(entry.input, [...(result ? ["Insert result"] : []), "Insert line",
			...(result ? ["Copy result"] : []), ...(table ? ["Copy as table"] : []), "Copy line", "QR code",
			...(formable ? ["Copy as...", "QR code as..."] : []), "Delete line"]);
		if (choice === "Insert result" || choice === "Insert line")
		{
			calc.insertText(choice === "Insert result" ? entry.text : entry.input, choice === "Insert result");
		}
		else if (choice === "Copy result" || choice === "Copy line" || choice === "Copy as table")
		{
			const text = choice === "Copy as table" && table ? tableTsv(table) : choice === "Copy result" ? entry.text : entry.input;
			const done = await copyText(text);
			calc.say(done ? "Copied" : "Could not copy");
		}
		else if (choice === "QR code")
		{
			// the desktop's Send via QR code: the result, or the line as typed (a `:` line as shown)
			qrStart = { line: { input: entry.input.startsWith(":") ? entry.display : entry.input, result: result ? entry.text : null } };
			return;
		}
		else if (choice === "Copy as..." || choice === "QR code as...")
		{
			const label = await pick(choice === "Copy as..." ? "Copy as" : "QR code as", FORMS.map(([, name]) => name), 2);
			if (label === BACK)
			{
				await openEntryMenu(index);    // Back: the line's menu again
				return;
			}
			const form = FORMS.find(([, name]) => name === label)?.[0];
			if (form)
			{
				const answer = await calc.engine.send("export_form", { form, text: entry.input.trim() }).catch((error): Record<string, unknown> => ({ error: String(error) }));
				if (answer.error)
					calc.say(String(answer.error));
				else if (choice === "QR code as...")
				{
					qrStart = { text: String(answer.text) };
					return;
				}
				else
					calc.say(await copyText(String(answer.text)) ? `Copied as ${label}` : "Could not copy");
			}
		}
		else if (choice === "Delete line")
		{
			await calc.deleteEntry(index);
		}
		focusInput();
	}

	// Fires after 500 ms without the finger moving; the tap that follows the lift is dropped,
	// so the line is not also recalled. The browser's own long-press menu is kept away.
	function longPress(line: HTMLElement, index: number)
	{
		let timer: ReturnType<typeof setTimeout> | undefined;
		let start = { x: 0, y: 0 };
		let fired = false;
		const stop = () => { clearTimeout(timer); timer = undefined; };
		const fire = () =>
		{
			stop();
			fired = true;
			setTimeout(() => { fired = false; }, 600);
			openEntryMenu(index);
		};
		const down = (event: PointerEvent) =>
		{
			start = { x: event.clientX, y: event.clientY };
			stop();
			timer = setTimeout(fire, 500);
		};
		const move = (event: PointerEvent) =>
		{
			if (Math.hypot(event.clientX - start.x, event.clientY - start.y) > 10)
			{
				stop();    // a scroll, not a press
			}
		};
		const menu = (event: Event) =>
		{
			event.preventDefault();
			if (!fired)
			{
				fire();
			}
		};
		const click = (event: MouseEvent) =>
		{
			if (fired)
			{
				event.stopImmediatePropagation();
				event.preventDefault();
			}
		};
		line.addEventListener("pointerdown", down);
		line.addEventListener("pointermove", move);
		for (const name of ["pointerup", "pointercancel", "pointerleave"])
		{
			line.addEventListener(name, stop);
		}
		line.addEventListener("contextmenu", menu);
		line.addEventListener("click", click, true);
		return {
			update(next: number) { index = next; },
			destroy() { stop(); },
		};
	}

	//==================================================================
	//  System Back closes the top layer first (menu, Variables, Settings),
	//  then leaves the app. Help, Variables and Settings go back to the ⋮
	//  menu that opened them; in Help a topic goes to the topics list first.
	//  Each level has one history entry. Entries are pushed only after a
	//  tap opened that level: Chrome on Android skips an entry pushed
	//  without one (from popstate), and Back then leaves the app (owner
	//  2026-11-18). Back only takes a level off; closing in the app takes
	//  its entries off too. The check waits a moment, so a menu that opens
	//  the next one (Functions, then a group) keeps its entry.
	//==================================================================
	function layerDepth(): number
	{
		// Help, Variables, Graph and Settings stand on the ⋮ menu that opened them
		if (helpOpen)
		{
			return helpTopic ? 3 : 2;
		}
		if (graphOpen)
		{
			return graphInner ? 3 : 2;
		}
		if (randomOpen)
		{
			return randomInner ? 3 : 2;
		}
		if (timersOpen)
		{
			return 2 + timersInner;
		}
		if (settingsOpen || namesOpen || compoundOpen)
		{
			return 2;
		}
		if (qrStart)    // Back goes to the main screen (owner 2026-12-14; QR opens from Input and History too), its layers first
		{
			return 1 + qrInner;
		}
		if (aboutOpen)
		{
			return 1;
		}
		return sheet !== null ? sheetLevel : 0;
	}
	const depth = $derived(layerDepth());
	let pushed = 0;
	let skipPop = false;

	$effect(() =>
	{
		void depth;
		setTimeout(() =>
		{
			const wanted = layerDepth();
			while (pushed < wanted)
			{
				history.pushState({ softcalcLayer: pushed + 1 }, "");
				pushed++;
			}
			if (pushed > wanted)
			{
				skipPop = true;
				history.go(wanted - pushed);
				pushed = wanted;
			}
		}, 0);
	});

	// The browser: on the main screen one more history entry, below the levels', takes the
	// first Back, which shows the note (exitguard.ts); the next Back leaves the page. It is
	// pushed when a finger lifts or a key goes down, so Chrome counts it as the user's.
	let guarded = false;
	let exitNote = $state(false);
	let exitTimer: ReturnType<typeof setTimeout> | undefined;
	exitGuard.onshow = () =>
	{
		exitNote = true;
		clearTimeout(exitTimer);
		exitTimer = setTimeout(() => { exitNote = false; }, EXIT_MS);
	};

	function guardExit()
	{
		exitGuard.reset();
		if (!inApp() && !guarded && pushed === 0 && layerDepth() === 0)
		{
			history.pushState({ softcalcGuard: true }, "");
			guarded = true;
		}
	}

	function onBack()
	{
		if (skipPop)
		{
			skipPop = false;
			return;
		}
		if (guarded && pushed === 0 && layerDepth() === 0)
		{
			guarded = false;
			exitGuard.press();
			return;
		}
		pushed = Math.max(0, pushed - 1);
		if (sheet) sheet.back();
		else if (helpOpen && helpTopic) helpTopic = null;
		else if (graphOpen && graphInner) graphView?.closeInner();
		else if (randomOpen && randomInner) randomView?.closeInner();
		else if (qrStart && qrInner > 0) qrView?.closeInner();
		else if (timersOpen && timersInner > 0) timersView?.closeInner();
		else if (aboutOpen || qrStart)
		{
			aboutOpen = false;
			qrStart = null;
			focusInput();
		}
		else if (helpOpen || namesOpen || settingsOpen || graphOpen || compoundOpen || randomOpen || timersOpen)
		{
			timersOpen = false;
			randomOpen = false;
			helpOpen = false;
			namesOpen = false;
			settingsOpen = false;
			graphOpen = false;
			compoundOpen = false;
			void openMore();
		}
	}

	function setTextSize(size: number)
	{
		textSize = size;
		saveTextSize(size);
	}

	const decimalsShown = $derived(view.settings.decimals === null || view.settings.decimals === undefined
		? "all" : String(view.settings.decimals));

	function setHints(on: boolean)
	{
		showHints = on;
		saveHints(on);
		calc.setShowHints(on);
	}

	function setTheme(value: string)
	{
		theme = value;
		saveTheme(value);
		applyTheme(value);
	}
</script>

{#snippet basicPage()}
	<button class="sci-tab" onpointerdown={event => event.preventDefault()}
		onclick={() => { focusInput(); flipTo(true); }}>Sci ▸</button>
	<Keypad keys={BASIC} second={view.second} base={view.settings.base}
		angle={view.settings.angle} onpress={press} />
{/snippet}

{#snippet sciPage()}
	<button class="sci-tab" onpointerdown={event => event.preventDefault()}
		onclick={() => { focusInput(); flipTo(false); }}>◂ Basic</button>
	<!-- Enter without swiping back (owner 2026-11-27): over log, as wide as its column; the side-by-side pads have = -->
	<button class="sci-enter" aria-label="Calculate" onpointerdown={event => event.preventDefault()}
		onclick={() => { focusInput(); void calc.press("="); }}>=</button>
	<Keypad keys={SCIENTIFIC} sci second={view.second} base={view.settings.base}
		angle={view.settings.angle} onpress={press} />
{/snippet}

<svelte:window onpopstate={onBack} onpointerup={guardExit} onkeydown={event => { guardExit(); timerKey(event); }}
	onpointerdown={quiet} />

{#if exitNote}
	<div class="exit-note" role="status">Press Back again to exit</div>
{/if}
<div class="app" style="--text-scale: {textSize / 100}">
	<header>
		<h1>SoftCalc</h1>
		<button class="bar-button" class:on={systemKeys} onclick={toggleKeyboard} aria-label="System keyboard">⌨</button>
		<button class="bar-button" onclick={openMore} aria-label="More">⋮</button>
	</header>

	<div class="calc">
		<div bind:this={historyBox} class="history">
			{#if view.entries.length === 0}<div class="empty-history">Type with the keys; tap a line to use it again.
				Swipe the keys left or right for Sci, up for the menu.</div>{/if}
			{#each view.entries as entry, index}
				{@const table = entry.kind === "result" ? parseTable(entry.text) : null}
				<div class="entry {entry.kind}" class:selected={index === view.highlight} role="button" tabindex="-1"
					use:longPress={index}
					onclick={() => { calc.tapEntry(index); focusInput(); }} onkeydown={() => {}}>
					<div class="top"><span>{entry.input}</span>
						{#if entry.display !== entry.input}<span class="sub">{entry.display}</span>{/if}</div>
					{#if table}
						<!-- a matrix as a table, cells shortened (matrix round 2 D) -->
						<div class="result matrix-wrap">
							<table class="matrix"><tbody>
								{#each shownCells(table, decimalsShown === "all") as row}
									<tr>{#each row as cell}<td>{cell}</td>{/each}{#if table.cols > MAX_SHOWN}<td>…</td>{/if}</tr>
								{/each}
								{#if table.rows > MAX_SHOWN}<tr>{#each shownCells(table, false)[0] as _}<td>⋮</td>{/each}</tr>{/if}
							</tbody></table>
							<span class="size">{table.size}</span>
						</div>
					{:else}
						<div class="result">{entry.text}</div>
					{/if}
					{#if entry.note}<div class="note">{entry.note}</div>{/if}
				</div>
			{/each}
		</div>
		<div class="hint">{status}</div>
		<div class="input-row">
			{#if view.loading !== "failed"}
				<div class="load-bar" class:gone={view.loading === "done"} style:--to={bar[0]} style:--ms="{bar[1]}ms"></div>
			{/if}
			<input bind:this={input} inputmode={systemKeys ? "text" : "none"} autocomplete="off" autocapitalize="off"
				spellcheck="false" placeholder="0" oninput={onInput} onkeydown={onKey}
				onclick={event => calc.moveCaret(event.currentTarget.selectionStart ?? 0)}
				onkeyup={event => calc.moveCaret(event.currentTarget.selectionStart ?? 0)} />
			<button bind:this={backBox} class="backspace" aria-label="Delete one character">⌫</button>
		</div>
		{#if showHints || readout || view.formatsOn}
			<div class="hint-row">
				<div bind:this={hintBox} class="input-hint" class:open={hintOpen} class:two={hintTwo} role="button" tabindex="-1"
					onclick={() => { hintOpen = !hintOpen; focusInput(); }} onkeydown={() => {}}>{showHints ? view.hint : ""}</div>
				{#if view.formatsOn}
					<!-- the number formats are on (:fmt, owner 2026-11-30); a tap turns them off -->
					<button class="readout fmt" onpointerdown={event => event.preventDefault()} onclick={() => void calc.formatsOff()}
						title="Number formats on (20k, 4.7u, 3Gi, 2.5 billion): tap to turn off">fmt</button>
				{/if}
				{#if readout}
					<!-- the running stopwatch, the nearest timer or alarm; a tap opens Timers (owner 2026-11-28) -->
					<button class="readout" onpointerdown={event => event.preventDefault()} onclick={() => { timersOpen = true; }}>{readout}</button>
				{/if}
			</div>
		{/if}
		<div bind:this={pagesBox} class="keys pages" class:wide>
			{#if wide}
				<Keypad keys={SCIENTIFIC} sci second={view.second} base={view.settings.base}
					angle={view.settings.angle} onpress={press} />
				<Keypad keys={BASIC} second={view.second} base={view.settings.base}
					angle={view.settings.angle} onpress={press} />
			{:else}
				<!-- Each page keeps its keys; only the places change, so no keys are rebuilt mid-swipe -->
				<div class="page" bind:this={basicPageBox} class:sliding class:hidden={sci && !otherVisible} style={sci ? other : shown}
					aria-hidden={sci} ontransitionend={slid}>
					{@render basicPage()}
				</div>
				<div class="page" bind:this={sciPageBox} class:sliding class:hidden={!sci && !otherVisible} style={sci ? shown : other}
					aria-hidden={!sci} ontransitionend={slid}>
					{@render sciPage()}
				</div>
			{/if}
		</div>
	</div>

	{#if sheet}<Sheet title={sheet.title} items={sheet.items} onpick={item => sheet?.done(item)} />{/if}

	{#if aboutOpen}
		<AboutView version={calc.version} onclose={() => { aboutOpen = false; focusInput(); }} />
	{/if}

	{#if helpOpen}
		<HelpView bind:topic={helpTopic} bind:query={helpQuery} onclose={() => { helpOpen = false; focusInput(); }}
			onexample={line => { helpOpen = false; calc.typed(line, line.length); focusInput(); }} />
	{/if}

	{#if randomOpen}
		<RandomView bind:this={randomView} bind:inner={randomInner} {calc} onclose={() => { randomOpen = false; focusInput(); }}
			oninsert={text => { randomOpen = false; calc.insertText(text, false); focusInput(); }} />
	{/if}
	{#if timersOpen}
		<TimersView bind:this={timersView} bind:inner={timersInner} {calc} {sounding} onquiet={quiet} onclose={() => { timersOpen = false; focusInput(); }} />
	{/if}
	{#if qrStart}
		<QrView bind:this={qrView} bind:inner={qrInner} {calc} start={qrStart} onclose={() => { qrStart = null; engine.start(); focusInput(); }}
			oninsert={text => { qrStart = null; calc.insertText(text, false); focusInput(); }} />
	{/if}
	{#if compoundOpen}
		<CompoundView {calc} onclose={() => { compoundOpen = false; focusInput(); }}
			oninsert={text => { compoundOpen = false; calc.insertText(text, true); focusInput(); }} />
	{/if}
	{#if graphOpen}
		<GraphView bind:this={graphView} bind:inner={graphInner} {calc} functions={view.definitions.functions.filter(fn => fn.params.length === 1)}
			equations={view.graph} names={[...view.definitions.functions, ...view.definitions.variables].map(item => item.name)}
			onclose={() => { graphOpen = false; focusInput(); }}
			oninsert={(text, isResult) => { graphOpen = false; calc.insertText(text, isResult); focusInput(); }} />
	{/if}

	{#if namesOpen}
		<NamesSheet definitions={view.definitions} onclose={() => { namesOpen = false; focusInput(); }}
			oninsert={(name, isFunction) => { namesOpen = false; calc.insertName(name, isFunction); focusInput(); }}
			ondelete={name => calc.deleteName(name)} />
	{/if}

	{#if settingsOpen}
		<div class="backdrop" role="presentation" use:outside></div>
		<div class="settings" role="dialog" aria-label="Settings">
			<div class="settings-head"><span>Settings</span><button class="bar-button" onclick={() => settingsOpen = false}>Done</button></div>
			<div class="row"><span>Precision</span><div class="seg">
				{#each [32, 64, 128, 512] as digits}
					<button class:on={view.settings.precision === digits} onclick={() => calc.setSetting("precision", digits)}>{digits}</button>
				{/each}</div></div>
			<div class="row"><span>Angle</span><div class="seg">
				{#each ["deg", "rad", "grad"] as angle}
					<button class:on={view.settings.angle === angle} onclick={() => calc.setSetting("angle", angle)}>{angle}</button>
				{/each}</div></div>
			<div class="row"><span>Output base</span><div class="seg">
				{#each ["dec", "hex", "oct", "bin"] as base}
					<button class:on={view.settings.base === base} onclick={() => calc.setSetting("base", base)}>{base}</button>
				{/each}</div></div>
			<div class="row"><span>Decimals</span><div class="seg">
				<button class:on={decimalsShown === "all"} onclick={() => calc.setSetting("decimals", null)}>all</button>
				<button aria-label="Fewer decimals" onclick={() => calc.setSetting("decimals", stepDecimals(view.settings.decimals as number | null, -1))}>−</button>
				<span class="count">{decimalsShown === "all" ? "*" : decimalsShown}</span>
				<button aria-label="More decimals" onclick={() => calc.setSetting("decimals", stepDecimals(view.settings.decimals as number | null, +1))}>+</button>
				</div></div>
			<div class="row"><span>Pad zeros</span><div class="seg">
				{#each [true, false] as on}
					<button class:on={(view.settings.pad_zeros === true) === on} onclick={() => calc.setSetting("pad_zeros", on)}>{on ? "on" : "off"}</button>
				{/each}</div></div>
			<div class="row"><span>Word size</span><div class="seg">
				{#each [8, 16, 32, 64] as bits}
					<button class:on={view.settings.word_size === bits} onclick={() => calc.setSetting("word_size", bits)}>{bits}</button>
				{/each}</div></div>
			<div class="row"><span>Text size</span><div class="seg">
				{#each TEXT_SIZES as size}
					<button class:on={textSize === size} onclick={() => setTextSize(size)}>{size}%</button>
				{/each}</div></div>
			<div class="row"><span>Input hints</span><div class="seg">
				{#each [true, false] as on}
					<button class:on={showHints === on} onclick={() => setHints(on)}>{on ? "show" : "hide"}</button>
				{/each}</div></div>
			<div class="row"><span>Theme</span><div class="seg">
				{#each ["system", "light", "dark"] as value}
					<button class:on={theme === value} onclick={() => setTheme(value)}>{value}</button>
				{/each}</div></div>
			{#if view.startTimes}<div class="row start-times"><span>Start</span><span>{view.startTimes}</span></div>{/if}
		</div>
	{/if}
</div>

<style>
	:global(html), :global(body) { margin: 0; height: 100%; overflow: hidden; overscroll-behavior: none; font-family: system-ui, Roboto, sans-serif; background: var(--page); }
	:global(#app) { height: 100%; }
	/* Fixed to the screen's edges: the box Chrome on a phone shows now, with or without its address
	   bar; 100% or 100dvh with a page that could scroll pushed the bottom key row off the screen
	   (owner 2026-11-18, twice) */
	.app { position: fixed; inset: 0; display: flex; flex-direction: column; overflow: hidden; color: var(--ink); background: var(--page); }
	header
	{
		display: flex; align-items: center; gap: 4px; padding: 4px 6px; padding-top: max(4px, env(safe-area-inset-top));
		border-bottom: 1px solid var(--line);
	}
	h1 { flex: 1; margin: 0 8px; font-size: 20px; font-weight: 500; }
	.bar-button
	{
		min-width: 44px; height: 40px; border: none; border-radius: 20px; background: none; color: var(--ink);
		font: inherit; font-size: 18px; padding: 0 12px; cursor: pointer;
	}
	.bar-button:active, .bar-button.on { background: var(--line); }
	.calc { flex: 1; min-height: 0; height: auto; }
	.input-row { position: relative; }
	.load-bar
	{
		/* faint: the yellow was too loud (owner 2026-11-19) */
		position: absolute; left: 0; right: 0; top: -1px; height: 2px; background: var(--faint); opacity: 0.45;
		transform-origin: left; transform: scaleX(var(--to)); transition: transform var(--ms) ease-out, opacity 400ms 300ms;
		pointer-events: none;
	}
	.load-bar.gone { opacity: 0; }

	/* Keys: two pages side by side; only the shown one is in place */
	.pages { padding-top: 0; overflow: hidden; touch-action: none; }
	.pages.wide { padding-top: 0; }
	.page
	{
		position: absolute; inset: 0; display: flex; padding-top: 26px; background: var(--key-bg);
		will-change: transform;
	}
	.page.sliding { transition: transform 220ms ease-out; }
	.page.hidden { visibility: hidden; }
	.page > :global(.keypad) { flex: 1; }

	.backdrop { position: fixed; inset: 0; background: rgb(0 0 0 / 0.35); z-index: 30; touch-action: none; }
	.settings
	{
		position: fixed; left: 0; right: 0; bottom: 0; z-index: 31; background: var(--page); border-radius: 16px 16px 0 0;
		padding: 4px 0 calc(16px + env(safe-area-inset-bottom)); max-width: 640px; margin: 0 auto;
		max-height: 85vh; overflow-y: auto; overscroll-behavior: contain;
		box-shadow: 0 -4px 20px rgb(0 0 0 / 0.25);
	}
	.settings-head { display: flex; align-items: center; justify-content: space-between; padding: 6px 6px 6px 16px; font-weight: 600; }
	.row { display: flex; align-items: center; justify-content: space-between; gap: 12px; padding: 10px 16px; flex-wrap: wrap; }
	.start-times > span:last-child { font-size: 13px; opacity: 0.75; }
	.seg { display: flex; border: 1px solid var(--line); border-radius: 10px; overflow: hidden; }
	.seg button { border: none; background: none; color: var(--ink); font: inherit; padding: 8px 12px; cursor: pointer; }
	.seg button.on { background: var(--select); color: var(--select-ink); }
	.seg .count { min-width: 2.4em; padding: 8px 4px; text-align: center; font-variant-numeric: tabular-nums; }
	.exit-note
	{
		position: fixed; left: 50%; bottom: 96px; transform: translateX(-50%); z-index: 60; pointer-events: none;
		padding: 10px 18px; border-radius: 20px; background: var(--ink); color: var(--page); font-size: 15px; white-space: nowrap;
	}
</style>
