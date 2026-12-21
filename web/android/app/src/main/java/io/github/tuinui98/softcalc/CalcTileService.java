// CalcTileService.java - The Calculator tile in the swipe-down Quick Settings (owner 2026-12-21)
//
// Opens SoftCalc as its launcher icon does: a running app comes back as it
// was left.

package io.github.tuinui98.softcalc;

import android.content.Intent;

public class CalcTileService extends LaunchTileService
{
	@Override
	protected Intent intent()
	{
		Intent intent = new Intent(Intent.ACTION_MAIN);
		intent.addCategory(Intent.CATEGORY_LAUNCHER);
		intent.setClass(this, MainActivity.class);
		return intent;
	}

	@Override
	protected int requestCode()
	{
		return 2;
	}
}
