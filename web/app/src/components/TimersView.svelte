<!-- TimersView.svelte - ⋮ > Timers: stopwatch, timers and alarms (owner 2026-11-28).
     The desktop's Stopwatch & Timers window: the running numbers big, with buttons, beside what
     Input does with :sw, :timer and :alarm. The state is the Calculator's (timers.ts); a button
     calls the same code as a typed line, and a new timer or alarm goes through the engine as its
     :timer / :alarm line, so it takes the same calculations (0:05*3, now+0:15). A tap on a timer
     or an alarm opens its countdown page (owner 2026-11-28, the desktop's CountdownPage): three
     numbers chosen with a tap, Set / Started / Ends, Change time, ticks in the last 10 s. -->
<script lang="ts">
	import { onMount, tick } from "svelte";
	import type { Calculator } from "../lib/calc";
	import * as clocks from "../lib/timers";
	import type { Countdown } from "../lib/timers";
	import { inApp } from "../lib/files";
	import { copyText } from "../lib/clipboard";

	let { calc, sounding, onquiet, onclose, inner = $bindable(0) }: {
		calc: Calculator;
		sounding: boolean;
		onquiet: () => void;
		onclose: () => void;
		inner?: number;    // layers open: a countdown's page, its menu or edit; a row or a countdown being edited
	} = $props();

	type Tab = "stopwatch" | "timer" | "alarm";
	// owner 2026-12-01: opens on the one that matters; only the first value is meant
	// svelte-ignore state_referenced_locally
	let tab: Tab = $state(clocks.openingTab(calc.timers));
	let now = $state(Date.now());
	let entry = $state("");
	let name = $state("");
	let version = $state(0);    // bumped after a change, so the lists are read again
	// a copy each time: the lists change in place, and the same object would not show a new lap (owner 2026-11-28)
	const s = () =>
	{
		void version; void now;
		const t = calc.timers;
		return { ...t, laps: [...t.laps], pauses: [...t.pauses], countdowns: [...t.countdowns] };
	};

	onMount(() =>
	{
		const ticker = setInterval(() => { now = Date.now(); tickSound(); }, 100);
		const unsubscribe = calc.subscribe(() => { version++; });
		return () => { clearInterval(ticker); unsubscribe(); };
	});

	// owner 2026-12-02: a note typed beside the buttons goes with the start, lap, pause or stop; ✎ changes a row's note
	let swNote = $state("");
	let rowEdit: clocks.RunRow | null = $state.raw(null);
	let noteBox: HTMLInputElement | undefined = $state();
	let copied = $state("");

	async function watch(does: string)
	{
		let note: string | null = null;
		if (does === "start" || does === "stop" || does === "pause" || does === "lap")
		{
			note = clocks.cleanNote(swNote);
			swNote = "";
		}
		await calc.stopwatch(does, undefined, note);
		version++;
	}

	function beginRowEdit(row: clocks.RunRow)
	{
		rowEdit = row;
		swNote = row.note ?? "";
		void tick().then(() => { noteBox?.focus(); noteBox?.select(); });
	}

	function endRowEdit()
	{
		rowEdit = null;
		swNote = "";
	}

	function setRowNote()
	{
		if (rowEdit)
		{
			clocks.setNote(rowEdit, swNote);
			calc.saveTimers();
		}
		endRowEdit();
		version++;
	}

	// the Lap button, or Enter in the note box
	function lapOrSet()
	{
		if (rowEdit)
			setRowNote();
		else if (clocks.running(calc.timers))
			void watch("lap");
	}

	async function copyRows(rows: clocks.RunRow[])
	{
		copied = await copyText(clocks.copyText(rows)) ? "Copied" : "Could not copy";
		setTimeout(() => { copied = ""; }, 2000);
	}

	// When this run started, or when the last one ran
	function since(sw: clocks.TimerState): string
	{
		if (clocks.started(sw))
			return sw.startedAt !== null ? `Started ${clocks.atText(sw.startedAt, clocks.crossesDays(sw.startedAt, now))}` : "";
		return sw.lastRun && typeof sw.lastRun.started === "number" ? `Last run ${clocks.runSpan(sw.lastRun.started, sw.lastRun.ended)}` : "";
	}

	// ✎ (owner 2026-12-01): the fields above the list hold that one until Set or Cancel
	let listEdit: Countdown | null = $state.raw(null);
	let editNote = $state("");
	let entryBox: HTMLInputElement | undefined = $state();

	function beginEdit(countdown: Countdown)
	{
		listEdit = countdown;
		entry = countdown.label;
		name = countdown.name ?? "";
		editNote = "";
		void tick().then(() => { entryBox?.focus(); entryBox?.select(); });
	}

	function endEdit()
	{
		listEdit = null;
		entry = "";
		name = "";
		editNote = "";
	}

	async function startOne()
	{
		const text = entry.trim();
		if (text.length === 0)
			return;
		if (listEdit)
		{
			const error = await calc.changeTime(listEdit, text, false);
			if (error)
			{
				editNote = error;
				return;
			}
			const renamed = name.trim().replaceAll("\"", "");
			listEdit.name = renamed.length > 0 ? renamed : null;
			calc.saveTimers();
			endEdit();
			version++;
			return;
		}
		const named = name.trim().length > 0 ? ` "${name.trim().replaceAll("\"", "")}"` : "";
		const exact = inApp() && (tab === "alarm" ? calc.timers.alarmExact : calc.timers.timerExact) ? " exact" : "";
		await calc.runTimerLine(`:${tab} ${text}${named}${exact}`);
		entry = "";
		name = "";
		version++;
	}

	function cancel(countdown: Countdown)
	{
		if (listEdit === countdown)
			endEdit();
		calc.cancelCountdown(countdown);
		version++;
	}

	// owner 2026-11-30: the Exact check box keeps its last choice, per tab; the Android app only
	function exactOn(): boolean
	{
		void version;    // a choice changes calc.timers in place
		return tab === "alarm" ? calc.timers.alarmExact : calc.timers.timerExact;
	}

	function setExact(on: boolean)
	{
		if (tab === "alarm")
			calc.timers.alarmExact = on;
		else
			calc.timers.timerExact = on;
		calc.saveTimers();
		version++;
	}

	const EXAMPLES: Record<string, string> = { timer: "5m, 90s, 1h30m, 0:05*3", alarm: "14:30, 30.11.2026 7:00, now+0:15" };

	//==================================================================
	//  The countdown page of one timer or alarm
	//==================================================================
	let opened: Countdown | null = $state.raw(null);    // raw: the very countdown in calc.timers, not a copy
	let dismissed = $state(false);
	let menuFor: number | null = $state(null);
	let editing = $state(false);
	let newValue = $state("");
	let fromStart = $state(false);
	let editError = $state("");
	let lastWhole = Number.NaN;
	let audio: AudioContext | null = null;

	function openPage(countdown: Countdown)
	{
		opened = countdown;
		dismissed = false;
		editing = false;
		menuFor = null;
		lastWhole = Number.NaN;
		try { audio ??= new AudioContext(); } catch { /* no ticks here */ }
	}

	function closePage()
	{
		opened = null;
		menuFor = null;
	}

	// Back (owner 2026-12-21): a countdown's menu or edit, then its page, then an edit in the lists
	$effect(() =>
	{
		inner = opened ? (menuFor !== null || editing ? 2 : 1) : rowEdit || listEdit ? 1 : 0;
	});

	export function closeInner()
	{
		if (opened && menuFor !== null)
			menuFor = null;
		else if (opened && editing)
			editing = false;
		else if (opened)
			closePage();
		else if (rowEdit)
			endRowEdit();
		else if (listEdit)
			endEdit();
	}

	// a tick a second in the last 10 s, unless Quiet countdown (owner 2026-11-28)
	function tickSound()
	{
		if (!opened)
			return;
		const left = (opened.due - Date.now()) / 1000;
		const whole = Math.ceil(left);
		if (whole !== lastWhole && !Number.isNaN(lastWhole) && left > 0 && left <= 10 && !calc.timers.quietCountdown && audio)
		{
			try
			{
				const tone = audio.createOscillator(), gain = audio.createGain();
				tone.frequency.value = 1200;
				gain.gain.setValueAtTime(0.15, audio.currentTime);
				gain.gain.exponentialRampToValueAtTime(0.001, audio.currentTime + 0.05);
				tone.connect(gain).connect(audio.destination);
				tone.start();
				tone.stop(audio.currentTime + 0.05);
			}
			catch { /* ignore */ }
		}
		lastWhole = whole;
	}

	function slotsOf(kind: string): clocks.Slot[]
	{
		return kind === "alarm" ? calc.timers.alarmSlots : calc.timers.timerSlots;
	}

	function choose(which: number, show: string | null, format: string | null)
	{
		const slot = slotsOf(opened!.kind)[which];
		if (show && clocks.isClock(show) !== clocks.isClock(slot[0]))
			slot[1] = clocks.formatsOf(show)[0];    // a length's format does not fit a time of day
		if (show)
			slot[0] = show;
		if (format)
			slot[1] = format;
		menuFor = null;
		calc.saveTimers();
		version++;
	}

	function caption(slot: clocks.Slot, mode: string): string
	{
		return slot[0] === "done" || slot[0] === "remain" ? clocks.SHOW_NAMES[slot[0]]
			: `${clocks.SHOW_NAMES[slot[0]]} · ${clocks.formatShown(slot[1], mode)}`;
	}

	function decimalsOf(kind: string): clocks.DecimalMode
	{
		return kind === "alarm" ? calc.timers.alarmDecimals : calc.timers.timerDecimals;
	}

	// owner 2026-11-29: the decimals of all three numbers, for this kind
	function setDecimals(mode: clocks.DecimalMode)
	{
		if (opened!.kind === "alarm")
			calc.timers.alarmDecimals = mode;
		else
			calc.timers.timerDecimals = mode;
		menuFor = null;
		calc.saveTimers();
		version++;
	}

	function startEdit()
	{
		editing = !editing;
		newValue = opened?.label ?? "";
		editError = "";
		fromStart = false;
	}

	async function applyEdit()
	{
		if (!opened || newValue.trim().length === 0)
			return;
		const error = await calc.changeTime(opened, newValue.trim(), fromStart);
		if (error)
		{
			editError = error;
			return;
		}
		editing = false;
		dismissed = false;
		version++;
	}
</script>

<div class="timers">
	<div class="head">
		<button class="bar" onclick={onclose} aria-label="Back">◂</button>
		<h2 class="name">Timers</h2>
		<div class="tabs" class:hidden={opened !== null}>
			{#each [["stopwatch", "Stopwatch"], ["timer", "Timer"], ["alarm", "Alarm"]] as [id, label]}
				<button class:on={tab === id} onclick={() => { tab = id as Tab; endEdit(); }}>{label}</button>
			{/each}
		</div>
	</div>

	<div class="body">
		{#if opened}
			{@const c = opened}
			{@const slots = (void version, slotsOf(c.kind))}
			{@const left = (c.due - now) / 1000}
			{@const mode = (void version, decimalsOf(c.kind))}
			<div class="cd" class:last10={left > 0 && left <= 10} class:done={left <= 0 && !dismissed}>
				<div class="cd-head">
					<!-- version: Change time changes the countdown in place (owner 2026-11-29) -->
					<span class="cd-name"><b>{c.kind === "alarm" ? "Alarm" : "Timer"}:</b> {(void version, c.name ?? c.label)}{c.exact && inApp() ? " ⏰" : ""}</span>
					<span class="cd-now">{clocks.stamp(now)}</span>
				</div>
				<div class="dash">
					{#each [0, 1, 2] as which}
						{@const parts = clocks.splitDecimals(clocks.withDecimals(clocks.slot(c, slots[which][0], slots[which][1], now), mode))}
						<button class="slot s{which}" onclick={() => { menuFor = menuFor === which ? null : which; }}>
							{#if mode === "small" && parts[1]}
								<span class="num">{parts[0]}<small class="frac">{parts[1]}</small>{parts[2]}</span>
							{:else}
								<span class="num">{parts.join("")}</span>
							{/if}
							<!-- version: a choice changes the slot in place, so the same array would not redraw it -->
							<span class="what">{(void version, caption(slots[which], mode))}</span>
						</button>
					{/each}
				</div>
				{#if menuFor !== null}
					{@const current = slots[menuFor]}
					<div class="menu" role="menu">
						<div class="menu-col">
							<h4>Show</h4>
							{#each clocks.SHOWS as show}
								<button class:on={current[0] === show} onclick={() => choose(menuFor!, show, null)}>
									{clocks.SHOW_NAMES[show]}{show === "left" ? " (counts down)" : show === "since" ? " (counts up)" : show === "clock" ? " (this device)" : ""}</button>
							{/each}
						</div>
						{#if current[0] !== "done" && current[0] !== "remain"}
							<div class="menu-col">
								<h4>Format</h4>
								{#each clocks.formatsOf(current[0]) as format}
									<button class="fmt" class:on={current[1] === format} onclick={() => choose(menuFor!, null, format)}>{format}</button>
								{/each}
							</div>
						{/if}
						<div class="menu-col">
							<h4>Decimals (all three)</h4>
							{#each [["show", "Show"], ["small", "Small"], ["hide", "Hide"]] as [value, label]}
								<button class:on={mode === value} onclick={() => setDecimals(value as clocks.DecimalMode)}>{label}</button>
							{/each}
						</div>
					</div>
				{/if}
				{#if left <= 0 && !dismissed}
					<div class="donenote">Done at {clocks.stamp(c.due).slice(11)}
						<button onclick={() => { dismissed = true; closePage(); }}>Dismiss</button></div>
				{/if}
				<dl class="info">
					<dt>Set</dt><dd>{(void version, clocks.length((c.due - c.set) / 1000))}{c.kind === "alarm" ? "  (waited from when it was set)" : ""}</dd>
					<dt>Started</dt><dd>{(void version, clocks.stamp(c.set))}</dd>
					<dt>Ends</dt><dd>{(void version, clocks.stamp(c.due))}</dd>
				</dl>
				{#if editing}
					<form class="edit" onsubmit={event => { event.preventDefault(); void applyEdit(); }}>
						<div class="row">
							<input bind:value={newValue} autocomplete="off" autocapitalize="off" spellcheck="false" placeholder={EXAMPLES[c.kind]} />
							<button type="submit" class="main">Set</button>
							<button type="button" onclick={() => { editing = false; }}>Cancel</button>
						</div>
						{#if c.kind === "timer"}
							<div class="row">
								<label><input type="radio" bind:group={fromStart} value={false} /> from now</label>
								<label><input type="radio" bind:group={fromStart} value={true} /> from its start</label>
							</div>
						{/if}
						<small class:err={editError !== ""}>{editError || EXAMPLES[c.kind]}</small>
					</form>
				{/if}
				<div class="cd-bar">
					<button onclick={closePage}>◂ Back</button>
					<button onclick={startEdit}>Change time…</button>
					<button class="danger" disabled={left <= 0} onclick={() => { cancel(c); closePage(); }}>Cancel {c.kind}</button>
					<label class="quiet"><input type="checkbox" checked={calc.timers.quietCountdown}
						onchange={event => { calc.timers.quietCountdown = event.currentTarget.checked; calc.saveTimers(); }} /> Quiet countdown</label>
				</div>
			</div>
		{:else if tab === "stopwatch"}
			{@const sw = s()}
			<!-- this run's start, laps and pauses, or the last run's with its stop when none is going (owner 2026-11-28, 2026-12-02) -->
			{@const rows = clocks.rows(sw, now).reverse()}
			<div class="clock">{clocks.clock(clocks.elapsed(sw, now), 1)}</div>
			<div class="since">{since(sw)}</div>
			<div class="buttons">
				<button class="main" onclick={() => watch(clocks.running(sw) ? "stop" : clocks.started(sw) ? "go" : "start")}>{clocks.running(sw) ? "Stop" : "Start"}</button>
				<button disabled={!clocks.started(sw)} onclick={() => watch(clocks.running(sw) ? "pause" : "go")}>
					{clocks.running(sw) ? "Pause" : "Go on"}</button>
				<button disabled={!rowEdit && !clocks.running(sw)} onclick={lapOrSet}>{rowEdit ? "Set" : "Lap"}</button>
				{#if rowEdit}
					<button onclick={endRowEdit}>Cancel</button>
				{:else}
					<button disabled={!clocks.started(sw)} onclick={() => watch("reset")}>Reset</button>
				{/if}
			</div>
			<div class="add">
				<input bind:this={noteBox} bind:value={swNote} placeholder="note" maxlength={clocks.NOTE_MAX} autocomplete="off"
					onkeydown={event => { if (event.key === "Enter") lapOrSet(); else if (event.key === "Escape" && rowEdit) endRowEdit(); }} />
			</div>
			<table class="list">
				<thead><tr><th>Lap</th><th>Time</th><th>Total</th><th>At</th><th></th></tr></thead>
				<tbody>
					{#each rows as row}
						<tr class:noted={row.note !== null}>
							<td>{row.mark}</td><td>{row.time}</td><td>{row.total}</td><td>{row.at}</td>
							<td><button class="cancel" onclick={() => beginRowEdit(row)} aria-label="Note">✎</button></td>
						</tr>
						{#if row.note !== null}
							<tr class="rownote"><td></td><td colspan="4">{row.note}</td></tr>
						{/if}
					{/each}
				</tbody>
			</table>
			{#if rows.length > 0}
				<div class="copy"><button onclick={() => copyRows(clocks.rows(calc.timers, Date.now()))}>Copy all</button><span>{copied}</span></div>
			{/if}
			<p class="note">{rowEdit ? "Editing the note: Set changes it, Cancel leaves it"
				: "Stop and Lap go to History as values. A note typed above goes with the start, lap, pause or stop; ✎ changes one. In Input: :sw, :sw pause, :lap \"note\"; F8 on a keyboard."}</p>
		{:else}
			{@const list = s().countdowns.filter(c => c.kind === tab)}
			<div class="add">
				<input bind:this={entryBox} bind:value={entry} placeholder={EXAMPLES[tab]} autocomplete="off" autocapitalize="off" spellcheck="false"
					onkeydown={event => { if (event.key === "Enter") void startOne(); else if (event.key === "Escape" && listEdit) endEdit(); }} />
				<input class="short" bind:value={name} placeholder="name" autocomplete="off" />
				<button class="main" onclick={startOne}>{listEdit ? "Set" : "Start"}</button>
				{#if listEdit}
					<button onclick={endEdit}>Cancel</button>
				{:else if inApp()}
					<label class="exact" title="Ring on the second, with the screen off too (Android shows the alarm icon while it is set)">
						<input type="checkbox" checked={exactOn()}
							onchange={event => setExact(event.currentTarget.checked)} /> Exact</label>
				{/if}
			</div>
			<table class="list">
				<thead><tr><th>Name</th><th>Left</th><th>{tab === "alarm" ? "At" : "Done at"}</th><th></th><th></th></tr></thead>
				<tbody>
					{#each list as countdown (countdown)}
						<tr class="item" onclick={() => openPage(countdown)}>
							<!-- version: ✎ changes one in place -->
							<td>{countdown.exact && inApp() ? "⏰ " : ""}{(void version, countdown.name ?? countdown.label)}</td><td>{clocks.left(countdown, now)}</td>
							<td>{(void version, clocks.at(countdown.due, tab === "alarm"))}</td>
							<td><button class="cancel" onclick={event => { event.stopPropagation(); beginEdit(countdown); }} aria-label="Edit">✎</button></td>
							<td><button class="cancel" onclick={event => { event.stopPropagation(); cancel(countdown); }} aria-label="Cancel">✕</button></td>
						</tr>
					{/each}
				</tbody>
			</table>
			{#if listEdit}
				<p class="note" class:err={editNote !== ""}>{editNote || `Editing ${clocks.title(listEdit)}: Set changes it, Cancel leaves it`}</p>
			{/if}
			<p class="note">Tap one for its countdown. In Input: {tab === "alarm" ? ":alarm 14:30 \"name\", :alarm off" : ":timer 5m \"name\", :timer off"}{inApp() ? "; exact after it rings on the second" : ""}</p>
		{/if}
	</div>

	<div class="foot">
		<span>Sound when done</span>
		<div class="seg">
			{#each clocks.SOUNDS as sound}
				<button class:on={s().sound === sound} onclick={() => { calc.setSound(sound); version++; }}>{sound}</button>
			{/each}
		</div>
		<button disabled={!sounding} onclick={onquiet}>Quiet</button>
	</div>
</div>

<style>
	.timers
	{
		position: fixed; inset: 0; z-index: 40; display: flex; flex-direction: column;
		background: var(--page); color: var(--ink); height: 100dvh;
	}
	.head
	{
		display: flex; align-items: center; gap: 6px; padding: 4px 6px;
		padding-top: max(4px, env(safe-area-inset-top)); border-bottom: 1px solid var(--line);
	}
	.name { margin: 0 6px; font-size: 20px; font-weight: 500; flex: none; }
	.tabs { flex: 1; min-width: 0; display: flex; gap: 6px; overflow-x: auto; }
	.tabs button, .seg button, .buttons button, .add button, .foot > button
	{
		height: 36px; padding: 0 14px; border: 1px solid var(--line); border-radius: 18px; background: none; flex: none;
		color: var(--ink); font: inherit; font-size: 15px; cursor: pointer; touch-action: manipulation;
	}
	.tabs button.on, .seg button.on { background: var(--select); color: var(--page); border-color: var(--select); }
	button:disabled { opacity: 0.4; }
	button.main { background: var(--select); color: var(--page); border-color: var(--select); }
	.bar
	{
		min-width: 44px; height: 40px; border: none; border-radius: 20px; background: none; color: var(--select);
		font: inherit; font-size: 18px; cursor: pointer; touch-action: manipulation;
	}
	.body { flex: 1; min-height: 0; overflow-y: auto; padding: 8px 14px; }
	.clock { font-size: clamp(40px, 14vw, 72px); text-align: center; font-variant-numeric: tabular-nums; margin: 12px 0; }
	.buttons { display: flex; gap: 8px; justify-content: center; flex-wrap: wrap; margin-bottom: 12px; }
	.add { display: flex; gap: 6px; margin-bottom: 10px; }
	.add input
	{
		flex: 1; min-width: 0; height: 36px; padding: 0 10px; border: 1px solid var(--line); border-radius: 8px;
		background: none; color: var(--ink); font: inherit; font-size: 15px;
	}
	.add input.short { flex: 0 0 90px; }
	.add .exact { display: flex; align-items: center; gap: 4px; white-space: nowrap; color: var(--faint); font-size: 14px; }
	.add .exact input { flex: none; width: auto; height: auto; padding: 0; }
	.list { width: 100%; border-collapse: collapse; font-variant-numeric: tabular-nums; }
	.list th { text-align: left; color: var(--faint); font-weight: normal; font-size: 13px; padding: 4px 6px; border-bottom: 1px solid var(--line); }
	.list td { padding: 6px; border-bottom: 1px solid var(--line); }
	.list tr.noted td { border-bottom: none; padding-bottom: 0; }
	.list tr.rownote td { padding-top: 0; color: var(--faint); font-size: 14px; overflow-wrap: anywhere; }
	.since { text-align: center; color: var(--faint); font-size: 13px; min-height: 1.2em; margin: -8px 0 10px; font-variant-numeric: tabular-nums; }
	.copy { display: flex; align-items: center; gap: 8px; margin-top: 8px; color: var(--faint); font-size: 13px; }
	.cancel { border: none; background: none; color: var(--faint); font-size: 16px; cursor: pointer; }
	.note { margin: 10px 0 0; color: var(--faint); font-size: 13px; }
	.foot
	{
		display: flex; align-items: center; gap: 8px; flex-wrap: wrap; padding: 8px 14px;
		padding-bottom: max(8px, env(safe-area-inset-bottom)); border-top: 1px solid var(--line); font-size: 14px;
	}
	.seg { display: flex; gap: 4px; }
	.tabs.hidden { visibility: hidden; }
	tr.item { cursor: pointer; }

	/* the countdown page: numbers sized by the page's width, so a narrow window never cuts them (owner 2026-11-28) */
	.cd { --amber: #b45309; display: flex; flex-direction: column; gap: 8px; container-type: inline-size; }
	:global(.dark) .cd { --amber: #fbbf24; }
	.cd-head { display: flex; justify-content: space-between; align-items: baseline; gap: 8px; flex-wrap: wrap; }
	.cd-name { font-size: 16px; font-weight: 600; min-width: 0; overflow-wrap: anywhere; }
	.cd-name b { color: var(--faint); font-weight: 500; }
	.cd-now { color: var(--faint); font-size: 13px; font-variant-numeric: tabular-nums; }
	.dash { border: 1px solid var(--line); border-radius: 10px; display: grid; grid-template-columns: 1fr 1fr; overflow: hidden; }
	.slot
	{
		border: none; background: none; color: var(--ink); font: inherit; cursor: pointer; padding: 10px 6px; min-width: 0;
		display: flex; flex-direction: column; align-items: center; gap: 2px; touch-action: manipulation;
	}
	.slot.s0 { grid-column: 1 / -1; border-bottom: 1px solid var(--line); padding: 16px 6px 10px; }
	.slot.s1 { border-right: 1px solid var(--line); }
	.num { font-variant-numeric: tabular-nums; white-space: nowrap; max-width: 100%; overflow: hidden; text-overflow: clip; }
	.s0 .num { font-size: min(64px, 10.5cqw); font-weight: 500; }
	.s1 .num, .s2 .num { font-size: min(26px, 5.2cqw); }
	.what { font-size: 11px; color: var(--faint); text-transform: uppercase; letter-spacing: 0.05em; }
	.cd.last10 .s0 .num { color: var(--amber); }
	.cd.done .s0 .num { color: var(--error); font-weight: 700; }
	.cd.done .dash { border-color: var(--error); }
	.menu { display: flex; flex-wrap: wrap; gap: 4px 16px; border: 1px solid var(--line); border-radius: 10px; padding: 6px; }
	.menu-col { display: flex; flex-direction: column; min-width: 0; }
	.menu h4 { margin: 4px 6px; font-size: 11px; color: var(--faint); font-weight: 500; text-transform: uppercase; }
	.menu button { border: none; background: none; color: var(--ink); font: inherit; font-size: 14px; text-align: left; padding: 6px; border-radius: 6px; cursor: pointer; }
	.menu button.on { color: var(--select); font-weight: 600; }
	.menu .fmt { font-variant-numeric: tabular-nums; }
	.donenote { color: var(--error); text-align: center; font-size: 14px; }
	.donenote button { margin-left: 8px; border: 1px solid var(--error); color: var(--error); background: none; border-radius: 14px; padding: 2px 12px; font: inherit; }
	.info { display: grid; grid-template-columns: auto 1fr; gap: 4px 14px; margin: 0; font-size: 14px; }
	.info dt { color: var(--faint); }
	.info dd { margin: 0; font-variant-numeric: tabular-nums; min-width: 0; overflow-wrap: anywhere; }
	.edit { display: flex; flex-direction: column; gap: 6px; border: 1px dashed var(--line); border-radius: 10px; padding: 8px; }
	.edit .row { display: flex; gap: 6px; flex-wrap: wrap; align-items: center; }
	.edit input:not([type])
	{
		flex: 1; min-width: 0; height: 36px; padding: 0 10px; border: 1px solid var(--line); border-radius: 8px;
		background: none; color: var(--ink); font: inherit; font-size: 15px;
	}
	.edit button
	{
		height: 36px; padding: 0 14px; border: 1px solid var(--line); border-radius: 18px; background: none; color: var(--ink); font: inherit;
	}
	.edit small { color: var(--faint); }
	.edit small.err { color: var(--error); }
	.note.err { color: var(--error); }
	.cd-bar { display: flex; flex-wrap: wrap; gap: 8px; align-items: center; }
	.cd-bar button
	{
		height: 36px; padding: 0 14px; border: 1px solid var(--line); border-radius: 18px; background: none; color: var(--ink);
		font: inherit; font-size: 15px; cursor: pointer; touch-action: manipulation;
	}
	.cd-bar .danger { color: var(--error); }
	.cd-bar .quiet { display: inline-flex; gap: 6px; align-items: center; font-size: 14px; }
	.num .frac { font-size: 0.55em; }    /* owner 2026-11-29: decimals at about half the height, same baseline */
</style>
