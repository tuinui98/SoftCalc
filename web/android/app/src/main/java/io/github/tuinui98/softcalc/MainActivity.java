// MainActivity.java - The Android app's one screen: Capacitor's web view, after the start screen
//
// Android's start screen (the icon on the dark page colour) hands over to
// the page's own (index.html: icon, name, version, dots), which stays while
// the engine loads (owner 2026-11-19). installSplashScreen makes the hand-over
// the same on Android 8 to 11 as on 12 and later. The app's own plugins
// (DisplayPlugin, DownloadsPlugin, ExactAlarmsPlugin, HandsetPlugin, ScannerPlugin) are registered before super.onCreate
// starts the bridge. Capacitor 9 draws edge to edge (EdgeToEdge.enable after
// super.onCreate); the page keeps clear of the bars itself.

package io.github.tuinui98.softcalc;

import android.os.Bundle;

import androidx.activity.EdgeToEdge;
import androidx.core.splashscreen.SplashScreen;

import com.getcapacitor.BridgeActivity;

public class MainActivity extends BridgeActivity
{
	@Override
	protected void onCreate(Bundle savedInstanceState)
	{
		// Before super.onCreate, which sets the page's theme
		SplashScreen.installSplashScreen(this);
		registerPlugin(DisplayPlugin.class);
		registerPlugin(DownloadsPlugin.class);
		registerPlugin(ExactAlarmsPlugin.class);
		registerPlugin(HandsetPlugin.class);
		registerPlugin(ScannerPlugin.class);
		super.onCreate(savedInstanceState);
		EdgeToEdge.enable(this);
	}
}
