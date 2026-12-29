// cameras.test.ts - The names in the QR view's list of cameras, and what is remembered of them

import { afterEach, describe, expect, it, vi } from "vitest";
import { cameraChoices, keepCamera, keepMirror, keptMirror, lastCamera } from "../src/lib/qr/cameras";

const devices = (...labels: string[]) => labels.map((label, i) => ({ kind: "videoinput" as const, deviceId: `id${i}`, label }));
const names = (...labels: string[]) => cameraChoices(devices(...labels)).map(c => c.name);

function stubStorage()
{
	const kept = new Map<string, string>();
	vi.stubGlobal("localStorage", { getItem: (k: string) => kept.get(k) ?? null, setItem: (k: string, v: string) => kept.set(k, v) });
}

afterEach(() => { vi.unstubAllGlobals(); });

describe("cameras", () =>
{
	it("names an Android phone's", () =>
		expect(names("camera2 1, facing front", "camera2 0, facing back", "camera2 2, facing back"))
			.toEqual(["Front camera", "Back camera", "Back camera 2"]));

	it("names a computer's, without the device number", () =>
		expect(names("HD Webcam (0bda:58f4)", "Iriun Webcam", "")).toEqual(["HD Webcam", "Iriun Webcam", "Camera"]));

	it("leaves out microphones, and cameras not told before the user allows them", () =>
		expect(cameraChoices([{ kind: "audioinput", deviceId: "a", label: "Mic" }, { kind: "videoinput", deviceId: "", label: "" }]))
			.toEqual([]));

	it("remembers the last one", () =>
	{
		stubStorage();
		expect(lastCamera()).toBeNull();
		keepCamera("id1");
		expect(lastCamera()).toBe("id1");
	});

	it("remembers the mirror of each camera apart", () =>
	{
		stubStorage();
		keepMirror("id0", false);
		keepMirror("id1", true);
		expect([keptMirror("id0"), keptMirror("id1"), keptMirror("id2")]).toEqual([false, true, undefined]);
	});
});
