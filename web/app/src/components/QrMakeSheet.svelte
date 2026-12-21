<!-- QrMakeSheet.svelte - A QR form (Link, Wi-Fi, PromptPay, the kinds under Make) as a sheet from the bottom
     (owner 2026-12-17, web QR round W2: a sheet for the thumb). Make writes the text (lib/qr/makers.ts)
     and gives it to the QR view; a wrong field is named under it and takes the focus. The first field
     has the focus at the start, also after the tap that opened the sheet lands on it (its click
     would focus the field under the finger, e.g. Notes); Tab goes through the fields, Make, then
     Cancel, and stays in the sheet (owner 2026-12-17). -->
<script lang="ts">
	import { onMount, tick } from "svelte";
	import { FieldError } from "../lib/qr/payload";
	import { firstValues, keepPicked, type FieldValue, type Maker } from "../lib/qr/makers";
	import type { QrEdit } from "../lib/qr/fields";
	import { SITES, findPlace, isShortLink, openAt } from "../lib/qr/maps";
	import { tapOn } from "../lib/repeat";
	import { resolveLink } from "../lib/handset";
	import { inApp } from "../lib/files";

	let { maker, start = null, edit = null, onmake, onclose }: {
		maker: Maker;
		start?: FieldValue[] | null;    // Edit: the fields from the code's text
		edit?: QrEdit | null;    // Edit: what the form cannot hold
		onmake: (text: string) => void;
		onclose: () => void;
	} = $props();

	const tap = (button: HTMLElement, act: () => void) => ({ destroy: tapOn(button, () => act()) });

	// svelte-ignore state_referenced_locally
	let values: FieldValue[] = $state(start ? [...start] : firstValues(maker));
	// owner 2026-12-17: what the form cannot hold goes at the end of the note, or is left out
	let keep = $state(true);
	// svelte-ignore state_referenced_locally
	const kept = edit?.keptOut ?? [];
	// svelte-ignore state_referenced_locally
	const noteName = edit && edit.noteField >= 0 ? maker.fields[edit.noteField].label : "";
	let wrongField = $state(-1);
	let wrong = $state("");
	let shown = $state(false);    // the password in plain text
	let form: HTMLFormElement;
	// Place: what the text holds, the map sites' menu, Here at work
	const where = $derived(maker.place ? String(values[0] ?? "").trim() : "");
	const found = $derived(where ? findPlace(where) : null);
	const short = $derived(where && !found ? isShortLink(where) : false);
	let mapsOpen = $state(false);
	let locating = $state(false);
	let looking = $state(false);
	// a phone or tablet hands a Google Maps link to the Maps app, so its address bar never shows the full link
	const handheld = /Android|iPhone|iPad/i.test(navigator.userAgent) || matchMedia("(pointer: coarse)").matches;
	const shortTip = inApp() ? "A short link holds no place: Look up follows it to the full link"
		: handheld ? "A short link holds no place, and a phone opens it in Google Maps: press and hold the place there,"
			+ " copy the latitude and longitude shown at the top, and paste them here"
		: "A short link holds no place: Open link, then copy the full link from the address bar and paste it here";

	// A short link's full link, which holds the place (owner 2026-12-21, W6: the APK only; a browser
	// may not follow another site's redirects). At once for a link shared from Google Maps
	async function lookUp()
	{
		const link = where;
		looking = true;
		try
		{
			const full = await resolveLink(link);
			if (where !== link)
				return;
			if (full && findPlace(full))
			{
				values[0] = full;
				changed(0);
			}
			else
			{
				wrongField = 0;
				wrong = "The link led to no place: Open link, then copy the full link from the address bar";
			}
		}
		catch (error)
		{
			wrongField = 0;
			wrong = error instanceof Error ? error.message : String(error);
		}
		finally
		{
			looking = false;
		}
	}

	onMount(() =>
	{
		if (short && inApp())
			void lookUp();
	});

	// The phone's place (the browser asks once; https only)
	function here()
	{
		if (!navigator.geolocation)
		{
			wrongField = 0;
			wrong = "This browser cannot tell the place here";
			return;
		}
		locating = true;
		navigator.geolocation.getCurrentPosition(position =>
		{
			locating = false;
			values[0] = `${position.coords.latitude.toFixed(6)}, ${position.coords.longitude.toFixed(6)}`;
			changed(0);
		}, error =>
		{
			locating = false;
			wrongField = 0;
			wrong = error.code === error.PERMISSION_DENIED ? "The place was not allowed: allow it for SoftCalc in the browser's or the phone's settings"
				: "Could not find the place here: " + error.message;
		}, { enableHighAccuracy: true, timeout: 20000 });
	}

	let settled = $state(false);    // taps reach the sheet: not before the opening tap's click is over

	onMount(() =>
	{
		void focusField(0);
		const timer = setTimeout(() =>
		{
			settled = true;
			void focusField(0);
		}, 400);
		return () => clearTimeout(timer);
	});

	// Tab and Shift+Tab: the fields in order, Make, Cancel, round again; the view behind is not reached
	function keyed(event: KeyboardEvent)
	{
		if (event.key !== "Tab")
			return;
		const order = [...form.querySelectorAll<HTMLElement>("[data-field], [data-step]")]
			.filter(item => !(item as HTMLInputElement).disabled)
			.sort((a, b) => Number(a.dataset.step === "cancel") - Number(b.dataset.step === "cancel"));    // Cancel last
		const at = order.indexOf(document.activeElement as HTMLElement);
		const next = at < 0 ? 0 : (at + (event.shiftKey ? -1 : 1) + order.length) % order.length;
		event.preventDefault();
		order[next]?.focus();
	}

	async function focusField(i: number)
	{
		await tick();
		const input = form?.querySelector<HTMLElement>(`[data-field="${i}"]`);
		input?.focus();
	}

	function make()
	{
		try
		{
			const given = $state.snapshot(values) as FieldValue[];
			if (edit && keep && edit.noteField >= 0 && edit.extra)
			{
				const note = String(given[edit.noteField]).trimEnd();
				given[edit.noteField] = note.length > 0 ? note + "\n" + edit.extra : edit.extra;
			}
			const text = maker.make(given);
			keepPicked(maker, values);
			onmake(text);
		}
		catch (error)
		{
			wrongField = error instanceof FieldError ? error.field : -1;
			wrong = error instanceof Error ? error.message : String(error);
			if (wrongField >= 0)
				void focusField(wrongField);
		}
	}

	function changed(i: number)
	{
		if (i === wrongField)
		{
			wrongField = -1;
			wrong = "";
		}
	}
</script>

<div class="shade" class:settled role="presentation" onclick={onclose}></div>
<!-- svelte-ignore a11y_no_noninteractive_element_interactions (Tab kept in the sheet) -->
<form class="sheet" class:settled onkeydown={keyed} novalidate bind:this={form} aria-label={maker.title} onsubmit={e => { e.preventDefault(); make(); }}>
	<div class="top">
		<span class="title">{maker.title}</span>
		<button type="button" class="bar" data-step="cancel" use:tap={onclose}>Cancel</button>
	</div>
	<div class="fields">
		{#each maker.fields as field, i (i)}
			<div class="field" class:bad={i === wrongField}>
				{#if field.kind === "check"}
					<label class="check">
						<input type="checkbox" data-field={i} bind:checked={values[i] as boolean} onchange={() => changed(i)} />
						{field.label}
					</label>
				{:else}
					<label for="qr-field-{i}">{field.label}</label>
					{#if field.kind === "lines"}
						<textarea id="qr-field-{i}" data-field={i} rows="3" bind:value={values[i]} oninput={() => changed(i)}></textarea>
					{:else if field.kind === "choice"}
						<select id="qr-field-{i}" data-field={i} bind:value={values[i]} onchange={() => changed(i)}>
							{#each field.choices ?? [] as choice, c (c)}
								<option value={c}>{choice}</option>
							{/each}
						</select>
					{:else if field.kind === "when"}
						<input id="qr-field-{i}" data-field={i} type="datetime-local" bind:value={values[i]} oninput={() => changed(i)} />
					{:else if field.kind === "secret"}
						<div class="secret">
							<input id="qr-field-{i}" data-field={i} type={shown ? "text" : "password"} bind:value={values[i]}
								oninput={() => changed(i)} autocomplete="off" autocapitalize="off" spellcheck="false" />
							<button type="button" class="pill" tabindex="-1" use:tap={() => { shown = !shown; }}>{shown ? "Hide" : "Show"}</button>
						</div>
					{:else}
						<input id="qr-field-{i}" data-field={i} bind:value={values[i]} oninput={() => changed(i)}
							type={field.keys === "email" ? "email" : field.keys === "url" ? "url" : "text"}
							inputmode={field.keys === "tel" ? "tel" : field.keys === "decimal" ? "decimal" : undefined}
							autocomplete="off" autocapitalize="off" spellcheck="false" />
					{/if}
				{/if}
				{#if maker.place && i === 0}
					<div class="row">
						<button type="button" class="pill" use:tap={here} disabled={locating}>{locating ? "Finding..." : "Here"}</button>
						<button type="button" class="pill" use:tap={() => { mapsOpen = !mapsOpen; }}>Map ▾</button>
						{#if short && inApp()}<button type="button" class="pill strong" use:tap={() => void lookUp()} disabled={looking}>{looking ? "Looking up..." : "Look up"}</button>{/if}
						{#if short}<a class="pill" class:strong={!inApp()} href={where} target="_blank" rel="noopener noreferrer">Open link</a>{/if}
					</div>
					{#if mapsOpen}
						<div class="sites">
							{#each SITES as site (site.key)}
								<a href={openAt(site, where)} target="_blank" rel="noopener noreferrer" onclick={() => { mapsOpen = false; }}>{site.name}</a>
							{/each}
						</div>
					{/if}
					{#if found && i !== wrongField}
						<span class="good">Found: {found.lat}, {found.lon}</span>
					{:else if short && i !== wrongField}
						<span class="tip">{shortTip}</span>
					{/if}
				{/if}
				{#if i === wrongField}
					<span class="wrong">{wrong}</span>
				{:else if field.tip}
					<span class="tip">{field.tip}</span>
				{/if}
			</div>
		{/each}
		{#if kept.length > 0}
			<div class="kept">
				<span>Not in the form: {kept.join("; ")}</span>
				{#if noteName}
					<label class="check"><input type="checkbox" bind:checked={keep} /> Keep them at the end of {noteName}</label>
				{:else}
					<span>They are left out when the code is made</span>
				{/if}
			</div>
		{/if}
		{#if wrong && wrongField < 0}<p class="wrong">{wrong}</p>{/if}
	</div>
	<div class="bottom">
		<button type="submit" class="pill strong" data-step="make">Make</button>
	</div>
</form>

<style>
	.shade { position: fixed; inset: 0; z-index: 50; background: rgba(0, 0, 0, 0.35); }
	.shade:not(.settled), .sheet:not(.settled) { pointer-events: none; }
	.sheet
	{
		position: fixed; left: 0; right: 0; bottom: var(--qr-under, 0px); z-index: 51; max-height: calc(var(--qr-room, 100vh) * 0.88); display: flex; flex-direction: column;
		background: var(--page); color: var(--ink); border-radius: 14px 14px 0 0; box-shadow: 0 -4px 16px rgba(0, 0, 0, 0.25);
		padding-bottom: env(safe-area-inset-bottom); max-width: 640px; margin: 0 auto;
	}
	.top
	{
		display: flex; align-items: center; justify-content: space-between; padding: 6px 6px 6px 16px;
		border-bottom: 1px solid var(--line);
	}
	.title { font-size: 18px; font-weight: 500; }
	.fields { flex: 1; min-height: 0; overflow-y: auto; padding: 8px 16px; display: flex; flex-direction: column; gap: 10px; }
	.field { display: flex; flex-direction: column; gap: 3px; }
	.field > label { font-size: 14px; opacity: 0.8; }
	.field input:not([type="checkbox"]), .field textarea, .field select
	{
		font: inherit; font-size: 16px; padding: 8px 10px; border: 1px solid var(--line); border-radius: 8px;
		background: var(--page); color: var(--ink); width: 100%; box-sizing: border-box;
	}
	.field.bad input:not([type="checkbox"]), .field.bad textarea, .field.bad select { border-color: #d33; }
	.check { display: flex; align-items: center; gap: 8px; font-size: 16px; min-height: 36px; }
	.check input { width: 20px; height: 20px; }
	.secret { display: flex; gap: 8px; align-items: center; }
	.tip { font-size: 12px; opacity: 0.65; }
	.good { font-size: 13px; color: var(--select); }
	.row { display: flex; gap: 8px; flex-wrap: wrap; margin-top: 4px; }
	.row .pill { text-decoration: none; display: inline-flex; align-items: center; }
	.pill.strong { border-color: var(--select); color: var(--select); font-weight: 600; }
	.sites { display: flex; flex-direction: column; border: 1px solid var(--line); border-radius: 8px; margin-top: 4px; }
	.sites a { padding: 10px 12px; color: var(--ink); text-decoration: none; font-size: 15px; }
	.sites a + a { border-top: 1px solid var(--line); }
	.kept { display: flex; flex-direction: column; gap: 4px; font-size: 13px; opacity: 0.85; }
	.wrong { font-size: 13px; color: #d33; margin: 0; }
	.bottom { display: flex; justify-content: flex-end; padding: 8px 16px; border-top: 1px solid var(--line); }
	.pill
	{
		height: 38px; padding: 0 18px; border: 1px solid var(--line); border-radius: 19px; background: none; flex: none;
		color: var(--ink); font: inherit; font-size: 16px; cursor: pointer; touch-action: manipulation;
	}
	.pill.strong { border-color: var(--select); color: var(--select); font-weight: 600; }
	.bar
	{
		min-width: 44px; height: 40px; border: none; border-radius: 20px; background: none; color: var(--select);
		font: inherit; font-size: 16px; padding: 0 12px; cursor: pointer; touch-action: manipulation;
	}
</style>
