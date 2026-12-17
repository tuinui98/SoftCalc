// HandsetPlugin.java - The phone's clipboard and vibration for the QR view (owner 2026-12-17)
//
// The web view lets the page write the clipboard but not read it
// (navigator.clipboard.read and readText are refused, with no prompt), and
// navigator.vibrate does nothing there. QR code > Clipboard reads through
// readClipboard: a picture (a content URI, as Android's screenshot or a
// browser's "Copy image" puts it) comes back as base64 with its type, else
// the text. A code found by the camera calls vibrate (VIBRATE in the manifest).

package io.github.tuinui98.softcalc;

import android.content.ClipData;
import android.content.ClipboardManager;
import android.content.ContentResolver;
import android.content.Context;
import android.net.Uri;
import android.os.Build;
import android.os.VibrationAttributes;
import android.os.VibrationEffect;
import android.os.Vibrator;
import android.os.VibratorManager;
import android.util.Base64;
import android.view.HapticFeedbackConstants;
import android.view.View;

import com.getcapacitor.JSObject;
import com.getcapacitor.Plugin;
import com.getcapacitor.PluginCall;
import com.getcapacitor.PluginMethod;
import com.getcapacitor.annotation.CapacitorPlugin;

import java.io.ByteArrayOutputStream;
import java.io.IOException;
import java.io.InputStream;

@CapacitorPlugin(name = "Handset")
public class HandsetPlugin extends Plugin
{
	private static final int MAX_PICTURE = 20 * 1024 * 1024;    // a bigger picture is not read

	@PluginMethod
	public void readClipboard(PluginCall call)
	{
		ClipboardManager board = (ClipboardManager) getContext().getSystemService(Context.CLIPBOARD_SERVICE);
		JSObject answer = new JSObject();
		ClipData clip = board == null ? null : board.getPrimaryClip();
		if (clip == null || clip.getItemCount() == 0)
		{
			call.resolve(answer);
			return;
		}
		ClipData.Item item = clip.getItemAt(0);
		Uri uri = item.getUri();
		ContentResolver resolver = getContext().getContentResolver();
		String type = uri == null ? null : resolver.getType(uri);
		if (type != null && type.startsWith("image/"))
		{
			try (InputStream in = resolver.openInputStream(uri))
			{
				if (in == null)
					throw new IOException("no stream");
				ByteArrayOutputStream bytes = new ByteArrayOutputStream();
				byte[] chunk = new byte[65536];
				int read;
				while ((read = in.read(chunk)) > 0)
				{
					bytes.write(chunk, 0, read);
					if (bytes.size() > MAX_PICTURE)
						throw new IOException("picture too large");
				}
				answer.put("type", type);
				answer.put("image", Base64.encodeToString(bytes.toByteArray(), Base64.NO_WRAP));
				call.resolve(answer);
			}
			catch (IOException | SecurityException error)
			{
				call.reject("could not read the clipboard's picture: " + error.getMessage());
			}
			return;
		}
		CharSequence text = item.coerceToText(getContext());
		if (text != null && text.length() > 0)
			answer.put("text", text.toString());
		call.resolve(answer);
	}

	@PluginMethod
	public void vibrate(PluginCall call)
	{
		long millis = call.getInt("millis", 150);
		JSObject answer = new JSObject();
		answer.put("sdk", Build.VERSION.SDK_INT);
		// The web view's haptic feedback first: the same path as a keyboard's key
		// press, which vibrates on the owner's phone when the one-shot below did not
		getActivity().runOnUiThread(() ->
		{
			View view = getBridge().getWebView();
			int kind = Build.VERSION.SDK_INT >= Build.VERSION_CODES.R ? HapticFeedbackConstants.CONFIRM : HapticFeedbackConstants.LONG_PRESS;
			view.performHapticFeedback(kind, HapticFeedbackConstants.FLAG_IGNORE_VIEW_SETTING);
		});
		Vibrator vibrator;
		if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.S)
		{
			VibratorManager manager = (VibratorManager) getContext().getSystemService(Context.VIBRATOR_MANAGER_SERVICE);
			vibrator = manager == null ? null : manager.getDefaultVibrator();
		}
		else
			vibrator = (Vibrator) getContext().getSystemService(Context.VIBRATOR_SERVICE);
		boolean has = vibrator != null && vibrator.hasVibrator();
		answer.put("vibrator", has);
		if (has)
		{
			try
			{
				VibrationEffect effect = VibrationEffect.createOneShot(millis, VibrationEffect.DEFAULT_AMPLITUDE);
				// Android 13+: marked as feedback from the device (a scan)
				if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU)
					vibrator.vibrate(effect, VibrationAttributes.createForUsage(VibrationAttributes.USAGE_HARDWARE_FEEDBACK));
				else
					vibrator.vibrate(effect);
				answer.put("oneShot", "sent");
			}
			catch (RuntimeException error)
			{
				answer.put("oneShot", error.getClass().getSimpleName());
			}
		}
		call.resolve(answer);
	}
}
