<!-- AboutView.svelte - ⋮ > About: the version and the third-party notices (owner 2026-11-29; the desktop's
     File > About SoftCalc). The notices are public/THIRD-PARTY-NOTICES.txt (tools/make_web_notices.py). -->
<script lang="ts">
	import { onMount } from "svelte";

	let { version, onclose }: { version: string; onclose: () => void } = $props();
	let notices = $state("Loading the notices…");

	onMount(async () =>
	{
		try
		{
			const answer = await fetch("./THIRD-PARTY-NOTICES.txt");
			notices = answer.ok ? await answer.text() : `The notices could not be read (${answer.status}).`;
		}
		catch (error)
		{
			notices = `The notices could not be read: ${error instanceof Error ? error.message : String(error)}`;
		}
	});
</script>

<div class="about" role="dialog" aria-label="About SoftCalc">
	<div class="head">
		<span class="name">About</span>
		<button class="bar" onclick={onclose}>Done</button>
	</div>
	<div class="body">
		<p class="title">SoftCalc {version}</p>
		<p>A clean-room clone of the Windows XP Calculator PowerToy, with the owner's extensions.
			The engine is Python with mpmath, running in the browser on Pyodide.</p>
		<p>https://github.com/tuinui98/SoftCalc</p>
		<h3>Third-party notices</h3>
		<pre>{notices}</pre>
	</div>
</div>

<style>
	.about
	{
		position: fixed; inset: 0; z-index: 40; display: flex; flex-direction: column;
		background: var(--page); color: var(--ink); height: 100dvh;
	}
	.head
	{
		display: flex; align-items: center; justify-content: space-between; padding: 4px 6px;
		padding-top: max(4px, env(safe-area-inset-top)); border-bottom: 1px solid var(--line);
	}
	.name { margin: 0 10px; font-size: 20px; font-weight: 500; }
	.bar
	{
		min-width: 44px; height: 40px; border: none; border-radius: 20px; background: none; color: var(--select);
		font: inherit; font-size: 16px; padding: 0 12px; cursor: pointer; touch-action: manipulation;
	}
	.body { flex: 1; min-height: 0; overflow-y: auto; padding: 12px 16px max(16px, env(safe-area-inset-bottom)); }
	.title { font-size: 20px; font-weight: 600; margin: 4px 0 8px; }
	p { margin: 0 0 8px; overflow-wrap: anywhere; }
	h3 { margin: 16px 0 8px; font-size: 16px; }
	pre { white-space: pre-wrap; overflow-wrap: anywhere; font-size: 12px; color: var(--faint); margin: 0; }
</style>
