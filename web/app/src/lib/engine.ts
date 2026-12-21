// engine.ts - Talk to the engine worker: one promise per request (design/protocol.md)

export type Answer = Record<string, any> & { id: number; ok: boolean; error?: string };

export class Engine
{
	private worker: Worker | null = null;
	private started!: (version: string) => void;
	private failed!: (error: Error) => void;
	private waiting = new Map<number, (answer: Answer) => void>();
	private nextId = 1;
	ready!: Promise<string>;
	private readonly url: string;
	// When each start step ended, in ms on the page's clock (performance.now):
	// "page" (the page loaded up to here), then the worker's steps
	readonly marks: { name: string; at: number }[] = [{ name: "page", at: performance.now() }];
	onstep: ((name: string) => void) | null = null;

	// start false: the worker waits for start() or the first request (owner 2026-12-21: the Scan QR shortcut
	// opens the camera first, the engine after)
	constructor(url: string, start = true)
	{
		this.url = url;
		this.arm();
		if (start)
			this.boot();
	}

	private arm()
	{
		this.ready = new Promise((resolve, reject) => { this.started = resolve; this.failed = reject; });
	}

	// The worker started when it waits (a no-op once it runs)
	start()
	{
		if (!this.worker)
			this.boot();
	}

	// `:restart` (owner 2026-11-30): a new worker; requests still waiting answer an error
	restart(): Promise<string>
	{
		this.worker?.terminate();
		for (const resolve of this.waiting.values())
			resolve({ id: 0, ok: false, error: "The engine was restarted" });
		this.waiting.clear();
		this.marks.length = 0;
		this.marks.push({ name: "page", at: performance.now() });
		this.arm();
		this.boot();
		return this.ready;
	}

	private boot()
	{
		const worker = new Worker(this.url, { type: "module" });
		this.worker = worker;
		const started = this.started, failed = this.failed;
		worker.onerror = event => failed(new Error(event.message || "the engine worker could not be loaded"));
		worker.onmessage = event =>
		{
			const message = event.data;
			if (message.id === 0)
			{
				if (message.op === "step")
				{
					this.marks.push({ name: message.name, at: message.at - performance.timeOrigin });
					this.onstep?.(message.name);
				}
				else if (message.op === "ready")
				{
					started(message.version);
				}
				else
				{
					failed(new Error(message.error));
				}
				return;
			}
			const resolve = this.waiting.get(message.id);
			this.waiting.delete(message.id);
			resolve?.(message);
		};
	}

	send(op: string, args: Record<string, unknown> = {}): Promise<Answer>
	{
		const id = this.nextId++;
		return new Promise(resolve =>
		{
			this.waiting.set(id, resolve);
			this.start();
			this.worker!.postMessage({ id, op, ...args });
		});
	}
}
