// LiveCountdown.java - A set timer or alarm counts down in a notification (owner 2026-12-22)
//
// While an exact timer or alarm is set, an ongoing silent notification shows
// it counting down. It asks to be a Live Update (Android 16): stock Android
// then shows it as a chip in the status bar, and a phone that maps Live
// Updates to its own area beside the front camera (iQOO's island) may show it
// there. Older Android shows the plain ongoing notification. It goes when the
// alarm rings, is cancelled, or the open app rings it itself; setTimeoutAfter
// takes it away too, should the alarm never come.

package io.github.tuinui98.softcalc;

import android.app.Notification;
import android.app.NotificationChannel;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.content.Context;
import android.content.Intent;
import android.os.Build;

import androidx.core.app.NotificationCompat;
import androidx.core.app.NotificationManagerCompat;

import org.json.JSONException;
import org.json.JSONObject;

final class LiveCountdown
{
	private static final String CHANNEL = "running";
	private static final String TAG = "live";    // apart from the done notifications' ids
	private static final long GRACE_MS = 60_000;    // left after it is due, then Android takes it away

	private LiveCountdown()
	{
	}

	static void show(Context context, JSONObject alarm) throws JSONException
	{
		long at = alarm.getLong("at");
		long left = at - System.currentTimeMillis();
		if (left <= 0)
			return;
		makeChannel(context);
		int id = alarm.getInt("id");
		Intent open = new Intent(context, MainActivity.class).setFlags(Intent.FLAG_ACTIVITY_NEW_TASK | Intent.FLAG_ACTIVITY_SINGLE_TOP);
		PendingIntent tap = PendingIntent.getActivity(context, id, open, PendingIntent.FLAG_IMMUTABLE);
		String title = alarm.optString("live", alarm.optString("title", "SoftCalc"));
		NotificationCompat.Builder builder = new NotificationCompat.Builder(context, CHANNEL)
			.setSmallIcon(R.drawable.ic_stat_timer)
			.setContentTitle(title)
			.setContentText(alarm.optString("body", ""))
			.setWhen(at)
			.setShowWhen(true)
			.setUsesChronometer(true)
			.setChronometerCountDown(true)
			.setOngoing(true)
			.setOnlyAlertOnce(true)
			.setSilent(true)
			.setCategory(NotificationCompat.CATEGORY_STOPWATCH)
			.setContentIntent(tap)
			.setTimeoutAfter(left + GRACE_MS);
		Notification notification = builder.build();
		if (Build.VERSION.SDK_INT >= 36)    // Android 16 (the androidx.core in use has no setter for it yet)
		{
			notification.extras.putBoolean(Notification.EXTRA_REQUEST_PROMOTED_ONGOING, true);
			// the chip's text: when it is done (a phone's own area may show the app's name without it)
			String done = android.text.format.DateFormat.getTimeFormat(context).format(new java.util.Date(at));
			notification.extras.putString("android.shortCriticalText", done);    // Builder.setShortCriticalText
		}
		try
		{
			NotificationManagerCompat.from(context).notify(TAG, id, notification);
		}
		catch (SecurityException e)
		{
			// no leave to notify: nothing to show
		}
	}

	static void hide(Context context, int id)
	{
		NotificationManagerCompat.from(context).cancel(TAG, id);
	}

	private static void makeChannel(Context context)
	{
		NotificationManager manager = context.getSystemService(NotificationManager.class);
		if (manager.getNotificationChannel(CHANNEL) != null)
			return;
		// default importance (a Live Update may not be a low one), without sound or buzz
		NotificationChannel channel = new NotificationChannel(CHANNEL, "Running timers and alarms", NotificationManager.IMPORTANCE_DEFAULT);
		channel.setDescription("Time left while a timer or an alarm is set");
		channel.setSound(null, null);
		channel.enableVibration(false);
		manager.createNotificationChannel(channel);
	}
}
