// ExactAlarmReceiver.java - An exact timer or alarm is due, or the device started again (owner 2026-11-30)
//
// Due (ExactAlarmsPlugin.ACTION): the notification on the "Timers and alarms"
// channel (made here too, if the page has not made it yet), and the alarm
// leaves the kept list. After a reboot or an update of the app Android has
// forgotten the alarms: the kept ones are set again, and one already past
// rings at once.

package io.github.tuinui98.softcalc;

import android.app.NotificationChannel;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;
import android.os.Build;

import androidx.core.app.NotificationCompat;
import androidx.core.app.NotificationManagerCompat;

import org.json.JSONArray;
import org.json.JSONException;
import org.json.JSONObject;

public class ExactAlarmReceiver extends BroadcastReceiver
{
	private static final String CHANNEL = "timers";    // the one alerts.ts makes
	private static final int ID_BASE = 5000;    // apart from local-notifications' ids

	@Override
	public void onReceive(Context context, Intent intent)
	{
		if (ExactAlarmsPlugin.ACTION.equals(intent.getAction()))
		{
			int id = intent.getIntExtra("id", 0);
			post(context, id, intent.getStringExtra("title"), intent.getStringExtra("body"));
			forget(context, id);
			return;
		}
		setAgain(context);    // BOOT_COMPLETED, MY_PACKAGE_REPLACED
	}

	private static void setAgain(Context context)
	{
		JSONArray list = ExactAlarmsPlugin.load(context);
		JSONArray kept = new JSONArray();
		long now = System.currentTimeMillis();
		for (int i = 0; i < list.length(); i++)
		{
			try
			{
				JSONObject alarm = list.getJSONObject(i);
				if (alarm.getLong("at") <= now || !ExactAlarmsPlugin.allowed(context))
				{
					post(context, alarm.getInt("id"), alarm.optString("title", "SoftCalc"), alarm.optString("body", ""));
					continue;
				}
				ExactAlarmsPlugin.schedule(context, alarm);
				kept.put(alarm);
			}
			catch (JSONException | SecurityException e)
			{
				// a broken entry is dropped
			}
		}
		ExactAlarmsPlugin.save(context, kept);
	}

	private static void forget(Context context, int id)
	{
		JSONArray list = ExactAlarmsPlugin.load(context);
		JSONArray kept = new JSONArray();
		for (int i = 0; i < list.length(); i++)
		{
			JSONObject alarm = list.optJSONObject(i);
			if (alarm != null && alarm.optInt("id") != id)
				kept.put(alarm);
		}
		ExactAlarmsPlugin.save(context, kept);
	}

	private static void post(Context context, int id, String title, String body)
	{
		NotificationManager manager = context.getSystemService(NotificationManager.class);
		if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O && manager.getNotificationChannel(CHANNEL) == null)
		{
			NotificationChannel channel = new NotificationChannel(CHANNEL, "Timers and alarms", NotificationManager.IMPORTANCE_HIGH);
			channel.setDescription("A timer or an alarm is done");
			channel.enableVibration(true);
			manager.createNotificationChannel(channel);
		}
		Intent open = new Intent(context, MainActivity.class).setFlags(Intent.FLAG_ACTIVITY_NEW_TASK | Intent.FLAG_ACTIVITY_SINGLE_TOP);
		PendingIntent tap = PendingIntent.getActivity(context, id, open, PendingIntent.FLAG_IMMUTABLE);
		NotificationCompat.Builder builder = new NotificationCompat.Builder(context, CHANNEL)
			.setSmallIcon(R.drawable.ic_stat_timer)
			.setColor(0xFF3D7EFF)
			.setContentTitle(title == null ? "SoftCalc" : title)
			.setContentText(body == null ? "" : body)
			.setPriority(NotificationCompat.PRIORITY_MAX)
			.setCategory(NotificationCompat.CATEGORY_ALARM)
			.setDefaults(NotificationCompat.DEFAULT_ALL)
			.setContentIntent(tap)
			.setAutoCancel(true);
		try
		{
			NotificationManagerCompat.from(context).notify(ID_BASE + id, builder.build());
		}
		catch (SecurityException e)
		{
			// no leave to notify: nothing to show
		}
	}
}
