// cameras.ts - The cameras a browser has, for the QR view's switch and mirror buttons (owner 2026-12-29)

export interface CameraChoice
{
	id: string;
	name: string;
}

const LAST = "softcalc-qr-camera";
const MIRROR = "softcalc-qr-mirror";    // { camera id: shown mirrored }, set by the button

// "camera2 1, facing front" (Android) is Front camera; "HD Webcam (0bda:58f4)" loses its number
function plainName(label: string): string
{
	const facing = /facing (back|front)/i.exec(label)?.[1].toLowerCase();
	if (facing)
		return facing === "back" ? "Back camera" : "Front camera";
	return label.replace(/\s*\([0-9a-f]{4}:[0-9a-f]{4}\)\s*$/i, "").trim() || "Camera";
}

// The cameras among a browser's devices, two of one name told apart by a number
export function cameraChoices(devices: Pick<MediaDeviceInfo, "kind" | "deviceId" | "label">[]): CameraChoice[]
{
	const names = new Map<string, number>();
	return devices.filter(d => d.kind === "videoinput" && d.deviceId).map(d =>
	{
		const name = plainName(d.label);
		const count = (names.get(name) ?? 0) + 1;
		names.set(name, count);
		return { id: d.deviceId, name: count > 1 ? `${name} ${count}` : name };
	});
}

export const isBack = (name: string) => /\b(back|rear)\b/i.test(name);

// The camera used last: the next start is with it (owner 2026-12-30)
export function lastCamera(): string | null
{
	try
	{
		return localStorage.getItem(LAST);
	}
	catch
	{
		return null;
	}
}

export function keepCamera(id: string)
{
	try
	{
		localStorage.setItem(LAST, id);
	}
	catch
	{
		// storage off: the browser's own choice next time
	}
}

function mirrors(): Record<string, boolean>
{
	try
	{
		return JSON.parse(localStorage.getItem(MIRROR) ?? "{}") ?? {};
	}
	catch
	{
		return {};
	}
}

// How the button left this camera's picture; undefined: never pressed for it
export const keptMirror = (id: string): boolean | undefined => mirrors()[id];

export function keepMirror(id: string, on: boolean)
{
	try
	{
		localStorage.setItem(MIRROR, JSON.stringify({ ...mirrors(), [id]: on }));
	}
	catch
	{
		// storage off: by the way the camera faces next time
	}
}
