// ExactAlarmsPlugin.java - Timers and alarms that ring on the second (owner 2026-11-30)
//
// Android's scheduled notifications (@capacitor/local-notifications) may come
// some seconds late with the screen off. A countdown set with `exact` comes
// here instead: AlarmManager.setAlarmClock, as alarm clock apps use, which
// Android keeps to the second (and shows the alarm icon in the status bar
// while one is set). ExactAlarmReceiver posts the notification when it is
// due. The list is kept in the app's preferences, so a reboot or an update
// sets them again (ExactAlarmReceiver). set replaces the whole list, as
// alerts.ts sync hands over every countdown each time, but leaves one due
// within SOON_MS: the page may sync on the second it is due, before Android
// rings it (owner 2026-11-30, emulator).

package io.github.tuinui98.softcalc;

import android.app.AlarmManager;
import android.app.PendingIntent;
import android.content.Context;
import android.content.Intent;
import android.content.SharedPreferences;
import android.os.Build;

import com.getcapacitor.JSArray;
import com.getcapacitor.JSObject;
import com.getcapacitor.Plugin;
import com.getcapacitor.PluginCall;
import com.getcapacitor.PluginMethod;
import com.getcapacitor.annotation.CapacitorPlugin;

import org.json.JSONArray;
import org.json.JSONException;
import org.json.JSONObject;

@CapacitorPlugin(name = "ExactAlarms")
public class ExactAlarmsPlugin extends Plugin
{
	static final String PREFS = "exact_alarms";
	static final String LIST = "list";
	static final String ACTION = "io.github.tuinui98.softcalc.EXACT_ALARM";
	static final long SOON_MS = 1500;

	// {alarms: [{id, at (ms), title, body}]}: these, and no others
	@PluginMethod
	public void set(PluginCall call)
	{
		Context context = getContext();
		if (!allowed(context))
		{
			call.reject("Alarms & reminders is off", "not_allowed");
			return;
		}
		JSArray alarms = call.getArray("alarms", new JSArray());
		try
		{
			JSONArray kept = cancelFuture(context);
			for (int i = 0; i < alarms.length(); i++)
			{
				schedule(context, alarms.getJSONObject(i));
				kept.put(alarms.getJSONObject(i));
			}
			save(context, kept);
		}
		catch (JSONException | SecurityException e)
		{
			call.reject(e.getMessage());
			return;
		}
		JSObject result = new JSObject();
		result.put("set", alarms.length());
		call.resolve(result);
	}

	// {ids: [...]}: the open app rings these itself
	@PluginMethod
	public void cancel(PluginCall call)
	{
		Context context = getContext();
		JSArray ids = call.getArray("ids", new JSArray());
		try
		{
			JSONArray kept = new JSONArray();
			JSONArray list = load(context);
			for (int i = 0; i < list.length(); i++)
			{
				JSONObject alarm = list.getJSONObject(i);
				boolean gone = false;
				for (int j = 0; j < ids.length(); j++)
				{
					gone |= ids.getInt(j) == alarm.getInt("id");
				}
				if (gone)
				{
					alarmManager(context).cancel(operation(context, alarm));
					LiveCountdown.hide(context, alarm.getInt("id"));
				}
				else
					kept.put(alarm);
			}
			save(context, kept);
		}
		catch (JSONException e)
		{
			call.reject(e.getMessage());
			return;
		}
		call.resolve();
	}

	//==================================================================
	//  Shared with ExactAlarmReceiver
	//==================================================================
	static boolean allowed(Context context)
	{
		return Build.VERSION.SDK_INT < Build.VERSION_CODES.S || alarmManager(context).canScheduleExactAlarms();
	}

	static AlarmManager alarmManager(Context context)
	{
		return (AlarmManager) context.getSystemService(Context.ALARM_SERVICE);
	}

	static void schedule(Context context, JSONObject alarm) throws JSONException
	{
		Intent open = new Intent(context, MainActivity.class).setFlags(Intent.FLAG_ACTIVITY_NEW_TASK);
		PendingIntent show = PendingIntent.getActivity(context, 0, open, PendingIntent.FLAG_IMMUTABLE);
		AlarmManager.AlarmClockInfo info = new AlarmManager.AlarmClockInfo(alarm.getLong("at"), show);
		alarmManager(context).setAlarmClock(info, operation(context, alarm));
		LiveCountdown.show(context, alarm);
	}

	static PendingIntent operation(Context context, JSONObject alarm) throws JSONException
	{
		Intent intent = new Intent(context, ExactAlarmReceiver.class).setAction(ACTION)
			.putExtra("id", alarm.getInt("id"))
			.putExtra("title", alarm.optString("title", "SoftCalc"))
			.putExtra("body", alarm.optString("body", ""));
		return PendingIntent.getBroadcast(context, alarm.getInt("id"), intent,
			PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);
	}

	// Cancels the kept alarms but those about to ring, and gives those back
	static JSONArray cancelFuture(Context context) throws JSONException
	{
		JSONArray list = load(context);
		JSONArray soon = new JSONArray();
		long now = System.currentTimeMillis();
		for (int i = 0; i < list.length(); i++)
		{
			JSONObject alarm = list.getJSONObject(i);
			if (alarm.getLong("at") <= now + SOON_MS)
				soon.put(alarm);
			else
			{
				alarmManager(context).cancel(operation(context, alarm));
				LiveCountdown.hide(context, alarm.getInt("id"));
			}
		}
		return soon;
	}

	static JSONArray load(Context context)
	{
		SharedPreferences prefs = context.getSharedPreferences(PREFS, Context.MODE_PRIVATE);
		try
		{
			return new JSONArray(prefs.getString(LIST, "[]"));
		}
		catch (JSONException e)
		{
			return new JSONArray();
		}
	}

	static void save(Context context, JSONArray list)
	{
		context.getSharedPreferences(PREFS, Context.MODE_PRIVATE).edit().putString(LIST, list.toString()).apply();
	}
}
