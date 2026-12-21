// LaunchTileService.java - A Quick Settings tile that opens the app (owner 2026-12-21): Scan QR, Calculator
//
// A tap opens the app on the intent the tile gives. Android 14 and later take
// a PendingIntent (an Intent is refused there); on a locked screen the tile
// asks for the unlock first. The user adds a tile from the panel's edit mode.

package io.github.tuinui98.softcalc;

import android.app.PendingIntent;
import android.content.Intent;
import android.os.Build;
import android.service.quicksettings.Tile;
import android.service.quicksettings.TileService;

public abstract class LaunchTileService extends TileService
{
	/** What the tile opens; FLAG_ACTIVITY_NEW_TASK is added. */
	protected abstract Intent intent();

	/** A request code a tile's own, so two tiles' PendingIntents stay apart. */
	protected abstract int requestCode();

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
		Intent intent = intent();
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
			PendingIntent pending = PendingIntent.getActivity(this, requestCode(), intent,
				PendingIntent.FLAG_IMMUTABLE | PendingIntent.FLAG_UPDATE_CURRENT);
			startActivityAndCollapse(pending);
		}
		else
			startActivityAndCollapse(intent);
	}
}
