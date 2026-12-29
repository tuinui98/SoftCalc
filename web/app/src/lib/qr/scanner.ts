// scanner.ts - the APK's own camera for the QR view (ScannerPlugin.java): CameraX read by zxing-cpp
//
// The web view's camera has no zoom, so in the APK the QR view asks the
// app's plugin for a camera laid over the page where the camera square is
// (owner 2026-12-20). The page keeps that square placed as it scrolls, hides
// it under its menus, and gets each frame with codes as a "codes" event.

import { registerPlugin, type PluginListenerHandle } from "@capacitor/core";

export interface NativeCode
{
	text: string;
	format: string;    // zxing-cpp's name: QR_CODE, EAN_13, DATA_MATRIX...
	ecLevel: string;
	version?: string;    // the symbol's version, as zxing-cpp's extra gives it
}

export interface NativeFrame
{
	codes: NativeCode[];
	decodeMs: number;    // this frame's read
	frames: number;    // frames read since the last codes sent, this one included
	ms: number;    // their read time
	size: string;    // the square read, w x h
	zoom: number;
	picture?: string;    // the square as a grey JPEG (base64), unless timing: read again for the code as read
}

export interface Place
{
	x: number;    // CSS px in the page
	y: number;
	side: number;
	clipTop: number;    // the page's bar ends here: the square above it is hidden
}

interface ScannerPlugin
{
	start(place: Place & { picture: boolean }): Promise<{ zoomMax: number; torch: boolean; focus: boolean }>;
	picture(options: { on: boolean }): Promise<void>;
	place(place: Place): Promise<void>;
	stop(): Promise<void>;
	addListener(event: "codes", handler: (frame: NativeFrame) => void): Promise<PluginListenerHandle>;
	// the button on the picture changed the camera; error: it did not start, the one before runs on
	addListener(event: "camera", handler: (now: { name: string; focus: boolean; error?: string }) => void): Promise<PluginListenerHandle>;
	// a tap on the picture of a camera whose focus is fixed
	addListener(event: "nofocus", handler: () => void): Promise<PluginListenerHandle>;
}

export const Scanner = registerPlugin<ScannerPlugin>("Scanner");
