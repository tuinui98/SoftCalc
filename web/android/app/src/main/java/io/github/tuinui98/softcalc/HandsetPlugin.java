// HandsetPlugin.java - The phone's clipboard and vibration for the QR view (owner 2026-12-17)
//
// The web view lets the page write the clipboard but not read it
// (navigator.clipboard.read and readText are refused, with no prompt), and
// navigator.vibrate does nothing there. QR code > Clipboard reads through
// readClipboard: a picture (a content URI, as Android's screenshot or a
// browser's "Copy image" puts it) comes back as base64 with its type, else
// the text. A code found by the camera calls vibrate (VIBRATE in the manifest).

package io.github.tuinui98.softcalc;

import android.content.ActivityNotFoundException;
import android.content.ClipData;
import android.content.ClipboardManager;
import android.content.ContentResolver;
import android.content.Context;
import android.content.Intent;
import android.net.Uri;
import android.os.Build;
import android.os.VibrationAttributes;
import android.os.VibrationEffect;
import android.os.Vibrator;
import android.os.VibratorManager;
import android.util.Base64;
import android.view.HapticFeedbackConstants;
import android.view.View;

import androidx.core.content.FileProvider;

import com.getcapacitor.JSObject;
import com.getcapacitor.Plugin;
import com.getcapacitor.PluginCall;
import com.getcapacitor.PluginMethod;
import com.getcapacitor.annotation.CapacitorPlugin;

import java.io.ByteArrayOutputStream;
import java.io.File;
import java.io.FileOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.nio.charset.StandardCharsets;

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
		// The system's haptic feedback first: vivo (Android 16, owner's phone) drops
		// an app's own vibrate() as "ignored_missing_permission" although VIBRATE is
		// granted, but plays performHapticFeedback, which the system runs for the app
		// (dumpsys vibrator_manager, 2026-12-17). The one-shot is the fallback only,
		// so other phones do not buzz twice.
		getActivity().runOnUiThread(() ->
		{
			View view = getBridge().getWebView();
			int kind = Build.VERSION.SDK_INT >= Build.VERSION_CODES.R ? HapticFeedbackConstants.CONFIRM : HapticFeedbackConstants.LONG_PRESS;
			if (!view.performHapticFeedback(kind, HapticFeedbackConstants.FLAG_IGNORE_VIEW_SETTING))
				oneShot(millis);
			call.resolve();
		});
	}

	// A plain vibration, for a phone whose view gives no haptic feedback
	private void oneShot(long millis)
	{
		Vibrator vibrator;
		if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.S)
		{
			VibratorManager manager = (VibratorManager) getContext().getSystemService(Context.VIBRATOR_MANAGER_SERVICE);
			vibrator = manager == null ? null : manager.getDefaultVibrator();
		}
		else
			vibrator = (Vibrator) getContext().getSystemService(Context.VIBRATOR_SERVICE);
		if (vibrator == null || !vibrator.hasVibrator())
			return;
		try
		{
			VibrationEffect effect = VibrationEffect.createOneShot(millis, VibrationEffect.DEFAULT_AMPLITUDE);
			if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU)
				vibrator.vibrate(effect, VibrationAttributes.createForUsage(VibrationAttributes.USAGE_HARDWARE_FEEDBACK));
			else
				vibrator.vibrate(effect);
		}
		catch (RuntimeException ignored)
		{
			// no vibration is better than a failed scan
		}
	}

	// The QR view's Share (owner 2026-12-21): a text, a picture (PNG in base64) or both, to the app the
	// owner picks in Android's share sheet; the picture goes as a file in the cache, read through the FileProvider
	@PluginMethod
	public void share(PluginCall call)
	{
		String text = call.getString("text");
		String image = call.getString("image");
		String name = call.getString("name", "SoftCalc-qr.png");
		try
		{
			Intent send = new Intent(Intent.ACTION_SEND);
			if (image != null)
			{
				File folder = new File(getContext().getCacheDir(), "shared");
				if (!folder.isDirectory() && !folder.mkdirs())
					throw new IOException("no folder for the picture");
				File file = new File(folder, new File(name).getName());
				try (FileOutputStream out = new FileOutputStream(file))
				{
					out.write(Base64.decode(image, Base64.DEFAULT));
				}
				Uri uri = FileProvider.getUriForFile(getContext(), getContext().getPackageName() + ".fileprovider", file);
				send.setType("image/png");
				send.putExtra(Intent.EXTRA_STREAM, uri);
				send.setClipData(ClipData.newRawUri(file.getName(), uri));
				send.addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION);
			}
			else
				send.setType("text/plain");
			if (text != null)
				send.putExtra(Intent.EXTRA_TEXT, text);
			Intent chooser = Intent.createChooser(send, null);
			chooser.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK);
			getActivity().startActivity(chooser);
			call.resolve();
		}
		catch (ActivityNotFoundException none)
		{
			call.reject("No app on this phone takes it");
		}
		catch (IOException | IllegalArgumentException error)
		{
			call.reject("Could not share it: " + error.getMessage());
		}
	}

	// A contact (.vcf) or an event (.ics) the QR view read, opened in the app that takes it (Contacts,
	// Calendar) without the owner finding the saved file (owner 2026-12-17, web QR W2)
	@PluginMethod
	public void openFile(PluginCall call)
	{
		String name = call.getString("name", "SoftCalc.txt");
		String type = call.getString("type", "text/plain");
		String text = call.getString("text", "");
		try
		{
			File folder = new File(getContext().getCacheDir(), "opened");
			if (!folder.isDirectory() && !folder.mkdirs())
				throw new IOException("no folder for the file");
			File file = new File(folder, new File(name).getName());
			try (FileOutputStream out = new FileOutputStream(file))
			{
				out.write(text.getBytes(StandardCharsets.UTF_8));
			}
			Uri uri = FileProvider.getUriForFile(getContext(), getContext().getPackageName() + ".fileprovider", file);
			Intent view = new Intent(Intent.ACTION_VIEW);
			view.setDataAndType(uri, type);
			view.addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION | Intent.FLAG_ACTIVITY_NEW_TASK);
			getActivity().startActivity(view);
			call.resolve();
		}
		catch (ActivityNotFoundException none)
		{
			call.reject("No app on this phone opens it");
		}
		catch (IOException | IllegalArgumentException error)
		{
			call.reject("Could not open it: " + error.getMessage());
		}
	}
}
