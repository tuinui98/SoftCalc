// DisplayPlugin.java - Printing the page and a bright full screen, for the QR view (web QR W5, owner 2026-12-21)
//
// print: Android's print dialog for the web view as it is (the page's print
// CSS shows only the pages laid out for paper), with the paper and its way
// round set; the dialog picks a printer or Save as PDF. The web view's own
// window.print() does nothing in an app.
// bright: the screen at full brightness, kept on and without the system
// bars while a code is shown full screen; off gives back the user's
// brightness and the bars.
// mark: a launch timing mark (owner 2026-12-21, the Scan QR shortcut) in the
// log as "SoftCalcTime name epoch-ms": a release build keeps the page's
// console out of the log.

package io.github.tuinui98.softcalc;

import android.app.Activity;
import android.content.Context;
import android.print.PrintAttributes;
import android.util.Log;
import android.print.PrintDocumentAdapter;
import android.print.PrintManager;
import android.view.Window;
import android.view.WindowManager;
import android.webkit.WebView;

import androidx.core.view.WindowCompat;
import androidx.core.view.WindowInsetsCompat;
import androidx.core.view.WindowInsetsControllerCompat;

import com.getcapacitor.Plugin;
import com.getcapacitor.PluginCall;
import com.getcapacitor.PluginMethod;
import com.getcapacitor.annotation.CapacitorPlugin;

@CapacitorPlugin(name = "Display")
public class DisplayPlugin extends Plugin
{
	@PluginMethod
	public void print(PluginCall call)
	{
		String name = call.getString("name", "SoftCalc QR codes");
		String paper = call.getString("paper", "A4");
		boolean landscape = Boolean.TRUE.equals(call.getBoolean("landscape", false));
		Activity activity = getActivity();
		activity.runOnUiThread(() ->
		{
			try
			{
				PrintManager manager = (PrintManager) activity.getSystemService(Context.PRINT_SERVICE);
				WebView view = getBridge().getWebView();
				PrintDocumentAdapter adapter = view.createPrintDocumentAdapter(name);
				PrintAttributes.MediaSize size = "A5".equals(paper) ? PrintAttributes.MediaSize.ISO_A5
					: "Letter".equals(paper) ? PrintAttributes.MediaSize.NA_LETTER : PrintAttributes.MediaSize.ISO_A4;
				PrintAttributes attributes = new PrintAttributes.Builder()
					.setMediaSize(landscape ? size.asLandscape() : size.asPortrait())
					.setMinMargins(PrintAttributes.Margins.NO_MARGINS)
					.build();
				manager.print(name, adapter, attributes);
				call.resolve();
			}
			catch (RuntimeException e)
			{
				call.reject("Android would not print: " + e.getMessage());
			}
		});
	}

	@PluginMethod
	public void mark(PluginCall call)
	{
		Log.i("SoftCalcTime", call.getString("name", "mark") + " " + call.getLong("at", System.currentTimeMillis()));
		call.resolve();
	}

	@PluginMethod
	public void bright(PluginCall call)
	{
		boolean on = Boolean.TRUE.equals(call.getBoolean("on", false));
		Activity activity = getActivity();
		activity.runOnUiThread(() ->
		{
			Window window = activity.getWindow();
			WindowManager.LayoutParams params = window.getAttributes();
			params.screenBrightness = on ? WindowManager.LayoutParams.BRIGHTNESS_OVERRIDE_FULL
				: WindowManager.LayoutParams.BRIGHTNESS_OVERRIDE_NONE;
			window.setAttributes(params);
			WindowInsetsControllerCompat bars = WindowCompat.getInsetsController(window, window.getDecorView());
			if (on)
			{
				window.addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
				bars.setSystemBarsBehavior(WindowInsetsControllerCompat.BEHAVIOR_SHOW_TRANSIENT_BARS_BY_SWIPE);
				bars.hide(WindowInsetsCompat.Type.systemBars());
			}
			else
			{
				window.clearFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
				bars.show(WindowInsetsCompat.Type.systemBars());
			}
			call.resolve();
		});
	}
}
