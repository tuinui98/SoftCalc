// MainForm.Timers.cs - Stopwatch, timers and alarms (owner 2026-11-27/28)
//
// The engine reads `:sw`, `:lap`, `:timer`, `:alarm` lines and sends their
// action (engine timers.py); this part keeps the clock in TimerState
// (settings.json), shows it at the right of the hint line, records the
// stopwatch's times in History through the engine (protocol `record`, so
// they are answer and $n), says when a timer or alarm is done, and drives
// the Timers window and the F8 keys.

using System.Media;
using System.Runtime.InteropServices;
using SoftCalc.Engine;
using SoftCalc.Logic;

namespace SoftCalc.UI;

internal sealed partial class MainForm
{
	private static readonly TimeSpan RepeatFor = TimeSpan.FromMinutes(1);    // a repeating sound stops by itself
	private readonly System.Windows.Forms.Timer _timerTick = new() { Interval = 100 };
	private TimersWindow? _timersWindow;
	private DateTime _soundUntil = DateTime.MinValue;
	private DateTime _nextSound = DateTime.MinValue;
	private bool _timersCaughtUp;
	private bool _closeUnasked;    // "Don't ask again" ticked: until SoftCalc closes (owner 2026-12-02)

	private TimerState Timers => _prefs.Timers;

	private void InitTimers()
	{
		_hint.ReadoutClick += (_, _) => OpenTimersWindow();
		_timerTick.Tick += (_, _) => TimerTick();
		_timerTick.Start();    // done ones that came due while SoftCalc was closed show on the first tick
		var keys = new TimerKeys(this);
		Application.AddMessageFilter(keys);
		FormClosed += (_, _) => Application.RemoveMessageFilter(keys);
	}

	//==================================================================
	//  BLOCK 1 - The clock: readout, due timers and alarms, the sound
	//==================================================================
	private void TimerTick()
	{
		var now = DateTime.UtcNow;
		foreach (var countdown in Timers.TakeDue(now))
		{
			Done(countdown, late: !_timersCaughtUp && now - countdown.Due > TimeSpan.FromSeconds(2));
		}
		_timersCaughtUp = true;
		_hint.Readout = Timers.Readout(now);
		if (_soundUntil > now && now >= _nextSound)
		{
			SystemSounds.Exclamation.Play();
			_nextSound = now.AddSeconds(2);
		}
		if (_timersWindow is { IsDisposed: false, Visible: true })
		{
			_timersWindow.ShowState(Timers, now, _soundUntil > now);
		}
		// owner 2026-12-10: only a closed window lets it stop. With the main window minimized the Timers window
		// reads as not Visible; stopped then, nothing started it again when it came back, so it stayed frozen.
		if (!Timers.Active && _soundUntil <= now && _timersWindow is not { IsDisposed: false })
		{
			_timerTick.Stop();    // nothing to count; a line or the window starts it again
		}
	}

	// owner 2026-12-02: closing with a timer or alarm set asks first, as they do not ring while SoftCalc is closed (a
	// running stopwatch counts on, so it does not ask). The box ticked skips the question until SoftCalc closes; each
	// start asks again.
	private bool MayCloseWithTimers()
	{
		int timers = Timers.Of("timer").Count(), alarms = Timers.Of("alarm").Count();
		if (_closeUnasked || timers + alarms == 0)
		{
			return true;
		}
		string What(int count, string kind) => count == 0 ? "" : $"{count} {kind}{(count == 1 ? "" : "s")}";
		string set = string.Join(" and ", new[] { What(timers, "timer"), What(alarms, "alarm") }.Where(part => part.Length > 0));
		var close = new TaskDialogButton("&Close SoftCalc");
		var page = new TaskDialogPage
		{
			Caption = "SoftCalc",
			Heading = $"{set} {(timers + alarms == 1 ? "is" : "are")} set",
			Text = "They do not ring while SoftCalc is closed. They are kept: the next start shows the ones that came due.",
			Icon = TaskDialogIcon.Warning,
			Buttons = { close, TaskDialogButton.Cancel },
			DefaultButton = TaskDialogButton.Cancel,
			Verification = new TaskDialogVerificationCheckBox("&Don't ask again until SoftCalc closes"),
		};
		var chosen = Visible ? TaskDialog.ShowDialog(this, page) : TaskDialog.ShowDialog(page);
		_closeUnasked = page.Verification.Checked;
		return chosen == close;
	}

	private void WakeTimers()
	{
		_timerTick.Start();
		TimerTick();
	}

	private void Done(Countdown countdown, bool late)
	{
		string at = countdown.Due.ToLocalTime().ToString("HH:mm:ss");
		_history.Append(new HistoryEntry("notice", "", TimerState.Title(countdown) + " done",
			late ? $"at {at}, while SoftCalc was closed" : $"at {at}"));
		if (late)
		{
			return;    // no sound for one long gone
		}
		if (Timers.Sound == "once")
		{
			SystemSounds.Exclamation.Play();
		}
		else if (Timers.Sound == "repeat")
		{
			_soundUntil = DateTime.UtcNow + RepeatFor;
			_nextSound = DateTime.UtcNow;
		}
		if (!ContainsFocus)
		{
			NativeMethods.Flash(Handle);    // the taskbar button, until SoftCalc comes forward
		}
	}

	// Any key in SoftCalc, or Quiet in the Timers window, stops a repeating sound
	private void QuietTimers()
	{
		_soundUntil = DateTime.MinValue;
	}

	protected override void OnKeyDown(KeyEventArgs e)
	{
		QuietTimers();
		base.OnKeyDown(e);
	}

	//==================================================================
	//  BLOCK 2 - A :sw / :timer / :alarm line's action
	//==================================================================
	private async Task TimerLineAsync(string input, EvalReply reply)
	{
		var action = reply.Timer!;
		string kind = (string?)action["kind"] ?? "";
		string does = (string?)action["do"] ?? "";
		if (kind == "stopwatch" && does != "list")    // :sw * lists all, as :timer * does
		{
			await StopwatchAsync(does, input, (string?)action["note"]);
			return;
		}
		string? name = (string?)action["name"];
		var now = DateTime.UtcNow;
		string text = reply.Text;
		switch (does)
		{
			case "list":
				ListAll(input, now);
				WakeTimers();
				return;
			case "start":
				string label = (string?)action["label"] ?? "";
				double seconds = (double?)action["seconds"] ?? 0;
				if (kind == "alarm")
				{
					seconds = TimerState.SecondsTo((string?)action["at"], seconds, now);    // on the second it names
				}
				var (countdown, changed) = Timers.Add(kind, label, name, seconds, now);
				if (changed)    // a name in use: that one's time is set again (owner 2026-11-28)
				{
					string due = countdown.Due.ToLocalTime().ToString(kind == "alarm" ? "dd.MM.yyyy HH:mm:ss" : "HH:mm:ss");
					text = kind == "alarm" ? $"Alarm \"{name}\" set again to {due}" : $"Timer \"{name}\" set again to {label}, done at {due}";
				}
				break;
			case "off":
				int gone = Timers.Cancel(kind, name);
				text = gone > 0 ? text : name != null ? $"No {kind} named \"{name}\"" : $"No {kind}s";
				break;
			case "show":
				var list = Timers.Of(kind).Where(c => name == null || string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase))
					.Select(c => $"{TimerState.Title(c)}, {TimerState.Left(c, now)} left").ToList();
				text = list.Count > 0 ? string.Join("; ", list) : $"No {kind}s";
				break;
		}
		_history.Append(Stamp(new HistoryEntry("definition", input, input, text)));
		WakeTimers();
	}

	// `*` after :sw, :timer or :alarm (owner 2026-11-28): what is going, the stopwatch and every timer and alarm
	private void ListAll(string input, DateTime now)
	{
		int timers = Timers.Of("timer").Count(), alarms = Timers.Of("alarm").Count();
		var going = new List<string>();
		if (Timers.Started)
		{
			going.Add(Timers.Running ? "stopwatch running" : "stopwatch paused");
		}
		if (timers > 0)
		{
			going.Add($"{timers} timer{(timers == 1 ? "" : "s")}");
		}
		if (alarms > 0)
		{
			going.Add($"{alarms} alarm{(alarms == 1 ? "" : "s")}");
		}
		_history.Append(Stamp(new HistoryEntry("definition", input, input, going.Count > 0 ? string.Join(", ", going) : "Nothing running")));
		if (Timers.Started)
		{
			string since = Timers.StartedAt != null ? $", started {TimerState.AtText(Timers.StartedAt, TimerState.CrossesDays(Timers.StartedAt, now))}" : "";
			Notice($"Stopwatch {TimerState.Clock(Timers.Elapsed(now), 1)}", (Timers.Running ? "running" : "paused") + since);
			Marks(Timers.Rows(now));
		}
		foreach (var countdown in Timers.Countdowns)
		{
			string at = countdown.Due.ToLocalTime().ToString(countdown.Kind == "alarm" ? "dd.MM.yyyy HH:mm:ss" : "HH:mm:ss");
			Notice(TimerState.Title(countdown), $"{TimerState.Left(countdown, now)} left, at {at}");
		}
	}

	private void Marks(IEnumerable<RunRow> rows)
	{
		foreach (var (title, detail) in TimerState.Marks(rows))
		{
			Notice(title, detail);
		}
	}

	private void Notice(string title, string detail) => _history.Append(new HistoryEntry("notice", "", title, detail));

	// The line a button or a key stands for: :sw, :lap, :sw pause "note"
	private static string StopwatchLine(string does, string? note)
	{
		string line = does switch { "toggle" => ":sw", "lap" => ":lap", _ => ":sw " + does };
		return note != null ? $"{line} \"{note}\"" : line;
	}

	// does: toggle, start, go, pause, stop, lap, reset; input: the line History shows; note: with a start, lap, pause
	// or stop (owner 2026-12-02)
	private async Task StopwatchAsync(string does, string input, string? note = null)
	{
		note = TimerState.CleanNote(note);
		var now = DateTime.UtcNow;
		if (does == "toggle")
		{
			does = Timers.Running ? "stop" : "start";    // a paused one goes on
		}
		string? message = null;
		switch (does)
		{
			case "last":    // the last run, kept over a restart (owner 2026-11-28)
				if (Timers.LastRun is StopwatchRun run)
				{
					string when = run.Started != null
						? $"{TimerState.AtText(run.Started, true)} – {TimerState.AtText(run.Ended, TimerState.CrossesDays(run.Started, run.Ended))}"
						: $"ended {TimerState.AtText(run.Ended, true)}";
					_history.Append(Stamp(new HistoryEntry("definition", input, input,
						TimerState.WithNote($"Stopwatch, last run {TimerState.Clock(run.Total, 2)}, {when}", run.StopNote))));
					Marks(TimerState.Rows(run));
				}
				else
				{
					message = "No stopwatch record";
				}
				break;
			case "start":
			case "go":
				if (Timers.Started)
				{
					message = $"Stopwatch goes on at {TimerState.Clock(Timers.Elapsed(now), 1)}"
						+ (note != null ? "; a note goes with a start, lap, pause or stop, not kept" : "");
				}
				else
				{
					message = TimerState.WithNote($"Stopwatch started at {TimerState.AtText(now, false)}", note);
				}
				Timers.Start(now, note);
				break;
			case "pause":
				message = Timers.Running
					? TimerState.WithNote($"Stopwatch paused at {TimerState.Clock(Timers.Elapsed(now), 1)}", note)
					: "The stopwatch is not running";
				Timers.Pause(now, note);
				break;
			case "reset":
				message = Timers.Started ? "Stopwatch reset" : "The stopwatch was not started";
				Timers.Reset();
				break;
			case "lap":
				if (Timers.AddLap(now, note) is Lap lap)
				{
					// owner 2026-12-03: the line is the lap's own (:sw lap), so Enter on an empty Input takes another lap
					await RecordAsync($"Lap {lap.Number}", TimerState.Clock(lap.Seconds, 2), TimerState.WithNote($"total {TimerState.Clock(lap.Total, 2)}", lap.Note), input);
				}
				else
				{
					message = Timers.Started ? "The stopwatch is paused; :sw go goes on" : "The stopwatch was not started";
				}
				break;
			case "stop":
				int laps = Timers.Laps.Count;
				if (Timers.Stop(now, note) is double total)
				{
					var ended = Timers.LastRun!;
					// owner 2026-12-02: when it ran, and the time after the last lap as the run's last mark
					string said = string.Join(", ", new[] { laps > 0 ? $"{laps} lap{(laps == 1 ? "" : "s")}" : "", TimerState.Span(ended.Started, ended.Ended) }
						.Where(part => part.Length > 0));
					await RecordAsync("Stopwatch", TimerState.Clock(total, 2), TimerState.WithNote(said, ended.StopNote));
					Marks(TimerState.Rows(ended));    // the run's laps and pauses (owner 2026-11-28)
				}
				else
				{
					message = "The stopwatch was not started";
				}
				break;
		}
		if (message != null)
		{
			_history.Append(Stamp(new HistoryEntry("definition", input, input, message)));
		}
		WakeTimers();
	}

	// line: what History keeps as the entry's line (Enter on an empty Input, a click); else the value. The stop keeps
	// its total, so Enter after it does not start a new run (owner 2026-12-03).
	private async Task RecordAsync(string label, string value, string note, string? line = null)
	{
		var reply = await _session.RecordAsync(label, value, note);
		_history.Append(Stamp(new HistoryEntry(reply.Kind, line ?? value, reply.DisplayInput, reply.Text)));
		_history.SelectedIndex = -1;
		_lastWasResult = reply.Kind == "result";
	}

	// The countdown page's Change time (owner 2026-11-28): the new length or time read by the engine as its
	// :timer / :alarm line; a timer counts from now or from its start. Null, or the error to show.
	private async Task<string?> ChangeTimeAsync(Countdown countdown, string text, bool fromStart)
	{
		if (!_engineReady)
		{
			return "The engine is not ready";
		}
		var reply = await _session.EvalAsync($":{countdown.Kind} {text}");
		if (reply.Kind == "error" || reply.Timer is not { } action || (double?)action["seconds"] is not double seconds)
		{
			return reply.Text.StartsWith("ERROR:", StringComparison.Ordinal) ? reply.Text[6..] : "Write a length or a time";
		}
		var now = DateTime.UtcNow;
		if (countdown.Kind == "alarm")
		{
			seconds = TimerState.SecondsTo((string?)action["at"], seconds, now);    // on the second it names
		}
		var start = countdown.Kind == "timer" && fromStart ? countdown.Set : now;
		if (start.AddSeconds(seconds) <= now)
		{
			return "That time is already past";
		}
		countdown.Set = start;
		countdown.Due = start.AddSeconds(seconds);
		countdown.Label = (string?)action["label"] ?? text;
		if (!Timers.Countdowns.Contains(countdown))
		{
			Timers.Countdowns.Add(countdown);    // done already: it runs again
		}
		Timers.Countdowns.Sort((a, b) => a.Due.CompareTo(b.Due));
		string due = TimerState.Stamp(countdown.Due);
		Notice($"{TimerState.Title(countdown)}, time changed", $"ends {due}");
		WakeTimers();
		return null;
	}

	// A line from the Timers window (Start a timer or an alarm): evaluated as if typed
	private async Task RunTimerLineAsync(string line)
	{
		if (!_engineReady || _busy)
		{
			return;
		}
		var reply = await _session.EvalAsync(line);
		if (reply.Timer != null)
		{
			await TimerLineAsync(line, reply);
		}
		else
		{
			_history.Append(Stamp(new HistoryEntry(reply.Kind, reply.Input, reply.DisplayInput, reply.Text)));
		}
	}

	//==================================================================
	//  BLOCK 3 - Keys and the window
	//==================================================================
	// owner 2026-12-03: the F8 keys work in every SoftCalc window (dialogs too), always without a note (only the
	// Timers window's buttons take its note), and Shift+F8 is a new lap also while a note is being changed. A
	// message filter sees this process's windows only, so with several SoftCalcs open the keys go to the active one.
	private sealed class TimerKeys(MainForm main) : IMessageFilter
	{
		private const int WmKeyDown = 0x0100;

		public bool PreFilterMessage(ref Message m)
		{
			if (m.Msg != WmKeyDown || ((Keys)(int)m.WParam & Keys.KeyCode) != Keys.F8 || main.IsDisposed)
			{
				return false;
			}
			main.QuietTimers();
			return main.TimerKey(Keys.F8 | Control.ModifierKeys);
		}
	}

	// F8 start / stop, Shift+F8 lap, Ctrl+F8 pause / go on, Ctrl+Shift+F8 reset (owner 2026-11-28: F9-F12 are his macros)
	private bool TimerKey(Keys keys)
	{
		string? does = keys switch
		{
			Keys.F8 => "toggle",
			Keys.F8 | Keys.Shift => "lap",
			Keys.F8 | Keys.Control => Timers.Running ? "pause" : "go",
			Keys.F8 | Keys.Control | Keys.Shift => "reset",
			_ => null,
		};
		if (does == null || !_engineReady)
		{
			return false;
		}
		_ = StopwatchAsync(does, StopwatchLine(does, null));
		return true;
	}

	private void OpenTimersWindow()
	{
		if (_timersWindow == null || _timersWindow.IsDisposed)
		{
			_timersWindow = new TimersWindow(Timers,
				(does, note) => _ = StopwatchAsync(does, StopwatchLine(does, TimerState.CleanNote(note)), note),
				line => _ = RunTimerLineAsync(line),
				countdown =>
				{
					Timers.Cancel(countdown);
					_history.Append(new HistoryEntry("notice", "", TimerState.Title(countdown) + " off", ""));
				},
				QuietTimers, ChangeTimeAsync);
			_timersWindow.ShowTab(Timers.OpeningTab());    // owner 2026-12-01; an open window keeps its tab
			_timersWindow.Show(this);
		}
		else
		{
			_timersWindow.Activate();
		}
		WakeTimers();
	}

	private static class NativeMethods
	{
		private const uint FlashAll = 3, FlashUntilForeground = 12;

		[StructLayout(LayoutKind.Sequential)]
		private struct FlashInfo
		{
			public uint Size;
			public IntPtr Window;
			public uint Flags;
			public uint Count;
			public uint Timeout;
		}

		[DllImport("user32.dll")]
		private static extern bool FlashWindowEx(ref FlashInfo info);

		public static void Flash(IntPtr window)
		{
			var info = new FlashInfo
			{
				Size = (uint)Marshal.SizeOf<FlashInfo>(), Window = window, Flags = FlashAll | FlashUntilForeground,
			};
			FlashWindowEx(ref info);
		}
	}
}
