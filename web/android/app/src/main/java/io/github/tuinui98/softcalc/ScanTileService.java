// ScanTileService.java - The Scan QR tile in the swipe-down Quick Settings (owner 2026-12-21)
//
// Opens the app on the Scan QR shortcut's link (res/xml/shortcuts.xml,
// launch.ts): the QR view's camera at once.

package io.github.tuinui98.softcalc;

import android.content.Intent;
import android.net.Uri;

public class ScanTileService extends LaunchTileService
{
	private static final String SCAN_LINK = "io.github.tuinui98.softcalc://qr/camera";

	@Override
	protected Intent intent()
	{
		return new Intent(Intent.ACTION_VIEW, Uri.parse(SCAN_LINK), this, MainActivity.class);
	}

	@Override
	protected int requestCode()
	{
		return 1;
	}
}
