// ScanTileService.java - The Scan QR tile in the swipe-down Quick Settings (owner 2026-12-21)
//
// A tap opens the app on the Scan QR shortcut's link (res/xml/shortcuts.xml,
// launch.ts): the QR view's camera at once. Android 14 and later take a
// PendingIntent (an Intent is refused there); on a locked screen the tile
// asks for the unlock first, as the camera opens inside the app. The user
// adds the tile from the panel's edit mode.

package io.github.tuinui98.softcalc;

import android.app.PendingIntent;
import android.content.Intent;
import android.net.Uri;
import android.os.Build;
import android.service.quicksettings.Tile;
import android.service.quicksettings.TileService;

public class ScanTileService extends TileService
{
	private static final String SCAN_LINK = "io.github.tuinui98.softcalc://qr/camera";

	@Override
	public void onStartListening()
	{
		Tile tile = getQsTile();
		if (tile != null)
		{
			tile.setState(Tile.STATE_INACTIVE);
			tile.updateTile();
		}
	}

	@Override
	public void onClick()
	{
		Intent intent = new Intent(Intent.ACTION_VIEW, Uri.parse(SCAN_LINK), this, MainActivity.class);
		intent.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK);
		Runnable open = () -> open(intent);
		if (isLocked())
			unlockAndRun(open);
		else
			open.run();
	}

	@SuppressWarnings("deprecation")
	private void open(Intent intent)
	{
		if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.UPSIDE_DOWN_CAKE)
		{
			PendingIntent pending = PendingIntent.getActivity(this, 0, intent,
				PendingIntent.FLAG_IMMUTABLE | PendingIntent.FLAG_UPDATE_CURRENT);
			startActivityAndCollapse(pending);
		}
		else
			startActivityAndCollapse(intent);
	}
}
