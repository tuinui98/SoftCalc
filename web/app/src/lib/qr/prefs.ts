// prefs.ts - The QR view's Code settings kept between visits, as the desktop's QrPrefs (web QR W3)
//
// Type (QR, 1D, 2D), the QR level and penalty weights, the barcode kinds,
// heights, the Data Matrix shape, Turned and whether the fold is open stay
// in the browser's storage. Version and mask are not kept: as on the
// desktop the mask goes back to Auto for a new text, the version stays
// until the view closes.

import { STANDARD_WEIGHTS } from "./code";
import { KINDS } from "./barcode";

export type CodeGroup = "qr" | "1d" | "2d";

export interface CodePrefs
{
	group: CodeGroup;
	level: "auto" | "L" | "M" | "Q" | "H";
	weights: number[];
	kind1D: string;
	kind2D: string;
	barHeight: number;
	rowHeight: number;
	square: boolean;
	turned: boolean;
	open: boolean;
}

const KEY = "softcalc-qr-code";

export const DEFAULTS: CodePrefs = {
	group: "qr", level: "auto", weights: [...STANDARD_WEIGHTS], kind1D: "CODE_128", kind2D: "DATA_MATRIX",
	barHeight: 40, rowHeight: 3, square: true, turned: false, open: false,
};

export function loadPrefs(): CodePrefs
{
	let kept: Partial<CodePrefs> = {};
	try
	{
		kept = JSON.parse(localStorage.getItem(KEY) ?? "{}") as Partial<CodePrefs>;
	}
	catch
	{
		kept = {};
	}
	const prefs = { ...DEFAULTS, ...kept };
	// a stored value out of range goes back to its default, as the desktop's settings check
	if (!["qr", "1d", "2d"].includes(prefs.group))
		prefs.group = DEFAULTS.group;
	if (!["auto", "L", "M", "Q", "H"].includes(prefs.level))
		prefs.level = DEFAULTS.level;
	if (!Array.isArray(prefs.weights) || prefs.weights.length !== 4 || prefs.weights.some(w => typeof w !== "number"))
		prefs.weights = [...STANDARD_WEIGHTS];
	prefs.weights = prefs.weights.map(w => Math.min(999, Math.max(0, Math.round(w))));
	if (!KINDS.some(k => !k.is2D && k.format === prefs.kind1D))
		prefs.kind1D = DEFAULTS.kind1D;
	if (!KINDS.some(k => k.is2D && k.format === prefs.kind2D))
		prefs.kind2D = DEFAULTS.kind2D;
	prefs.barHeight = Math.min(300, Math.max(5, Math.round(Number(prefs.barHeight)) || DEFAULTS.barHeight));
	prefs.rowHeight = Math.min(10, Math.max(1, Math.round(Number(prefs.rowHeight)) || DEFAULTS.rowHeight));
	prefs.square = prefs.square !== false;
	prefs.turned = prefs.turned === true;
	prefs.open = prefs.open === true;
	return prefs;
}

export function savePrefs(prefs: CodePrefs)
{
	try
	{
		localStorage.setItem(KEY, JSON.stringify(prefs));
	}
	catch
	{
		// storage full or refused: the settings last until the view closes
	}
}
