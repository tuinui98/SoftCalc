// TimersWindow.cs - Tools > Stopwatch & Timers (owner 2026-11-28)
//
// The running numbers big, with buttons, beside what Input can do with
// `:sw`, `:timer` and `:alarm`. The state is the main window's TimerState
// (MainForm.Timers.cs): this window only shows it, and its buttons call
// back, so a line typed in Input and a button do the same thing. A new
// timer or alarm goes through the engine as its `:timer` / `:alarm` line,
// so it takes the same calculations (`0:05*3`, `now+0:15`).

using SoftCalc.Logic;

namespace SoftCalc.UI;

internal sealed class TimersWindow : Form
{
	private readonly TimerState _state;
	private readonly Action<string, string?> _stopwatch;    // does, note
	private readonly Action<string> _runLine;
	private readonly Action<Countdown> _cancel;
	private readonly Action _quiet;
	private readonly Func<Countdown, string, bool, Task<string?>> _change;
	private readonly TabControl _tabs = new() { Dock = DockStyle.Fill };
	private readonly CountdownPage _page;
	// drawn off screen: a plain Label redrawn ten times a second flickers (owner 2026-12-03)
	private readonly Label _clock = new SteadyLabel { AutoSize = false, Dock = DockStyle.Top, Height = 70, TextAlign = ContentAlignment.MiddleCenter };
	private readonly Button _startStop = new() { AutoSize = true };
	private readonly Button _pause = new() { AutoSize = true };
	private readonly Button _lapButton = new() { Text = "&Lap", AutoSize = true };
	// owner 2026-12-02: the clock of each row, ✎ to change its note, the note
	private readonly ListView _laps = Table(("Lap", 44), ("Time", 90), ("Total", 90), ("At", 70), ("", 26), ("Note", 160));
	private readonly Label _since = new() { AutoSize = false, Dock = DockStyle.Top, Height = 20, TextAlign = ContentAlignment.MiddleCenter,
		ForeColor = SystemColors.GrayText };
	private readonly TextBox _note = new() { Width = 150, PlaceholderText = "note", MaxLength = TimerState.NoteMax };
	private readonly Button _cancelEdit = new() { Text = "Cancel", AutoSize = true, Visible = false };
	private RunRow? _editing;    // ✎: the note box holds this row's note until Set or Cancel
	private string _shownRows = "";
	private readonly Dictionary<string, ListView> _lists = new();
	private readonly ComboBox _sound = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 90 };
	private readonly Button _quietButton = new() { Text = "&Quiet", AutoSize = true, Enabled = false };

	public TimersWindow(TimerState state, Action<string, string?> stopwatch, Action<string> runLine, Action<Countdown> cancel, Action quiet,
		Func<Countdown, string, bool, Task<string?>> change)
	{
		(_state, _stopwatch, _runLine, _cancel, _quiet, _change) = (state, stopwatch, runLine, cancel, quiet, change);
		_page = new CountdownPage(state, CloseCountdown, cancel, change) { Visible = false };
		Text = "Stopwatch & Timers";
		Size = new Size(460, 440);
		MinimumSize = new Size(380, 340);
		StartPosition = FormStartPosition.CenterParent;
		ShowInTaskbar = false;
		Icon = SvgIcon.ProgramIcon();
		KeyPreview = true;

		var tabs = _tabs;
		tabs.TabPages.Add(StopwatchPage());
		tabs.TabPages.Add(CountdownPage("timer", "Timer", "5m, 90s, 1h30m, 0:05*3"));
		tabs.TabPages.Add(CountdownPage("alarm", "Alarm", "14:30, 30.11.2026 7:00, now+0:15"));

		var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(6) };
		bottom.Controls.Add(new Label { Text = "Sound when done:", AutoSize = true, Margin = new Padding(3, 7, 3, 3) });
		_sound.Items.AddRange(TimerState.Sounds.Cast<object>().ToArray());
		_sound.SelectedItem = _state.Sound;
		_sound.SelectedIndexChanged += (_, _) => _state.Sound = (string)_sound.SelectedItem!;
		bottom.Controls.Add(_sound);
		_quietButton.Click += (_, _) => _quiet();
		bottom.Controls.Add(_quietButton);
		Controls.Add(tabs);
		Controls.Add(_page);
		Controls.Add(bottom);
		WindowMemory.Remember(this, "timers");    // owner 2026-11-29: its size and place kept
	}

	// "stopwatch", "timer" or "alarm" (TimerState.OpeningTab)
	public void ShowTab(string kind)
	{
		_tabs.SelectedIndex = kind switch { "timer" => 1, "alarm" => 2, _ => 0 };
	}

	// A timer or alarm on its own page (owner 2026-11-28), from a double-click or Enter in its list
	private void OpenCountdown(Countdown countdown)
	{
		_page.Open(countdown);
		_tabs.Visible = false;
		_page.Visible = true;
		_page.ShowState(DateTime.UtcNow);
	}

	private void CloseCountdown()
	{
		_page.Visible = false;
		_tabs.Visible = true;
	}

	protected override void OnFontChanged(EventArgs e)
	{
		base.OnFontChanged(e);
		_clock.Font = new Font(Font.FontFamily, Font.Size * 3f);
	}

	// The F8 keys are the main window's in every window, without the note (MainForm.Timers.cs TimerKeys)
	protected override void OnKeyDown(KeyEventArgs e)
	{
		_quiet();
		base.OnKeyDown(e);
	}

	//==================================================================
	//  BLOCK 1 - The pages
	//==================================================================
	private TabPage StopwatchPage()
	{
		var page = new TabPage("Stopwatch");
		_clock.Font = new Font(Font.FontFamily, Font.Size * 3f);
		var buttons = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(4) };
		_startStop.Click += (_, _) => Press(_state.Running ? "stop" : _state.Started ? "go" : "start");
		_pause.Click += (_, _) => Press(_state.Running ? "pause" : "go");
		var lap = _lapButton;
		lap.Click += (_, _) =>
		{
			if (_editing != null)
			{
				SetNote();
			}
			else
			{
				Press("lap");
			}
		};
		var reset = new Button { Text = "&Reset", AutoSize = true };
		reset.Click += (_, _) => Press("reset");
		_cancelEdit.Click += (_, _) => EndEdit();
		_note.KeyDown += (_, e) =>
		{
			if (e.KeyCode == Keys.Enter && (_editing != null || _state.Running))
			{
				lap.PerformClick();    // owner 2026-12-02: a note and Enter takes the lap
				e.SuppressKeyPress = true;
			}
			else if (e.KeyCode == Keys.Escape && _editing != null)
			{
				EndEdit();
				e.SuppressKeyPress = true;
			}
		};
		buttons.Controls.AddRange(new Control[] { _startStop, _pause, lap, reset, _note, _cancelEdit });
		_laps.MouseClick += (_, e) =>
		{
			var hit = _laps.HitTest(e.Location);
			if (hit.Item?.Tag is RunRow row && hit.SubItem != null && hit.Item.SubItems.IndexOf(hit.SubItem) == 4)
			{
				BeginEdit(row);
			}
		};
		var menu = new ContextMenuStrip();
		menu.Items.Add("Copy &all", null, (_, _) =>
		{
			var rows = _state.Rows(DateTime.UtcNow);
			if (rows.Count > 0)
			{
				Clipboard.SetText(TimerState.CopyText(rows));
			}
		});
		_laps.ContextMenuStrip = menu;
		var keys = Footnote("F8 start / stop, Shift+F8 lap, Ctrl+F8 pause / go on, Ctrl+Shift+F8 reset. Stop and Lap go to History. "
			+ "A note typed beside the buttons goes with the start, lap, pause or stop; ✎ changes a row's note.");
		page.Controls.Add(_laps);
		page.Controls.Add(buttons);
		page.Controls.Add(_since);
		page.Controls.Add(_clock);
		page.Controls.Add(keys);
		return page;
	}

	// A button or key: start, lap, pause and stop take the note box's text (and empty it); going on takes none
	private void Press(string does)
	{
		if (_editing != null && does is "lap")
		{
			SetNote();
			return;
		}
		string? note = null;
		if (_editing == null && does is "start" or "stop" or "pause" or "lap")
		{
			note = TimerState.CleanNote(_note.Text);
			_note.Clear();
		}
		_stopwatch(does, note);
	}

	private void BeginEdit(RunRow row)
	{
		_editing = row;
		_note.Text = row.Note ?? "";
		_lapButton.Text = "&Set";
		_lapButton.Enabled = true;
		_cancelEdit.Visible = true;
		_note.Focus();
		_note.SelectAll();
	}

	private void EndEdit()
	{
		_editing = null;
		_note.Clear();
		_lapButton.Text = "&Lap";
		_cancelEdit.Visible = false;
	}

	private void SetNote()
	{
		if (_editing != null)
		{
			TimerState.SetNote(_editing, _note.Text);
		}
		EndEdit();
	}

	private TabPage CountdownPage(string kind, string title, string examples)
	{
		var page = new TabPage(title);
		// ✎ and ✕ at the end of each row (owner 2026-12-01): edit it in the fields above, cancel it
		var list = Table(("Name", 110), ("Left", 80), (kind == "alarm" ? "At" : "Done at", 150), ("", 26), ("", 26));
		list.MultiSelect = false;
		_lists[kind] = list;
		list.ItemActivate += (_, _) =>    // double-click or Enter
		{
			if (list.SelectedItems.Count > 0 && list.SelectedItems[0].Tag is Countdown countdown)
			{
				OpenCountdown(countdown);
			}
		};
		var entry = new TextBox { Width = 170, PlaceholderText = examples };
		var name = new TextBox { Width = 80, PlaceholderText = "name" };
		var start = new Button { Text = "&Start", AutoSize = true };
		var cancel = new Button { Text = "&Cancel", AutoSize = true };
		var note = Footnote(kind == "alarm" ? "In Input: :alarm 14:30 \"name\", :alarm off" : "In Input: :timer 5m \"name\", :timer off");
		string usual = note.Text;
		Countdown? editing = null;    // ✎: the fields hold this one until Set or Cancel

		void EndEdit()
		{
			editing = null;
			start.Text = "&Start";
			entry.Clear();
			name.Clear();
			note.Text = usual;
		}

		void BeginEdit(Countdown countdown)
		{
			editing = countdown;
			start.Text = "&Set";
			entry.Text = countdown.Label;
			name.Text = countdown.Name ?? "";
			note.Text = $"Editing {TimerState.Title(countdown)}: Set to change it, Cancel to leave it";
			entry.Focus();
			entry.SelectAll();
		}

		start.Click += async (_, _) =>
		{
			if (entry.Text.Trim().Length == 0)
			{
				return;
			}
			if (editing is { } countdown)
			{
				string? error = await _change(countdown, entry.Text.Trim(), false);
				if (error != null)
				{
					note.Text = error;
					return;
				}
				string renamed = name.Text.Trim().Replace("\"", "");
				countdown.Name = renamed.Length > 0 ? renamed : null;
				EndEdit();
				return;
			}
			string named = name.Text.Trim().Length > 0 ? $" \"{name.Text.Trim().Replace("\"", "")}\"" : "";
			_runLine($":{kind} {entry.Text.Trim()}{named}");
			entry.Clear();
			name.Clear();
		};
		list.MouseClick += (_, e) =>
		{
			var hit = list.HitTest(e.Location);
			if (hit.Item?.Tag is not Countdown countdown || hit.SubItem == null)
			{
				return;
			}
			int column = hit.Item.SubItems.IndexOf(hit.SubItem);
			if (column == 3)
			{
				BeginEdit(countdown);
			}
			else if (column == 4)
			{
				if (ReferenceEquals(editing, countdown))
				{
					EndEdit();
				}
				_cancel(countdown);
			}
		};
		list.KeyDown += (_, e) =>
		{
			if (e.KeyCode == Keys.Delete && list.SelectedItems.Count > 0 && list.SelectedItems[0].Tag is Countdown countdown)
			{
				_cancel(countdown);
				e.Handled = true;
			}
		};
		entry.KeyDown += (_, e) =>
		{
			if (e.KeyCode == Keys.Enter)
			{
				start.PerformClick();
				e.SuppressKeyPress = true;
			}
		};
		cancel.Click += (_, _) =>
		{
			if (editing != null)
			{
				EndEdit();    // leaves it as it was
			}
			else if (list.SelectedItems.Count > 0 && list.SelectedItems[0].Tag is Countdown countdown)
			{
				_cancel(countdown);
			}
		};
		entry.KeyDown += (_, e) =>
		{
			if (e.KeyCode == Keys.Escape && editing != null)
			{
				EndEdit();
				e.SuppressKeyPress = true;
			}
		};
		var row = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(4) };
		row.Controls.AddRange(new Control[] { entry, name, start, cancel });
		page.Controls.Add(list);
		page.Controls.Add(row);
		page.Controls.Add(note);
		return page;
	}

	// A grey note under a page, wrapped to the window's width and as tall as its lines
	// (owner 2026-11-28: on a narrow window an AutoSize label ran past the edge, cut)
	private static Label Footnote(string text)
	{
		var label = new Label
		{
			Dock = DockStyle.Bottom, AutoSize = false, Padding = new Padding(4), ForeColor = SystemColors.GrayText, Text = text,
		};
		label.SizeChanged += (_, _) =>
		{
			int width = Math.Max(1, label.ClientSize.Width - label.Padding.Horizontal);
			int height = TextRenderer.MeasureText(label.Text, label.Font, new Size(width, 0), TextFormatFlags.WordBreak).Height
				+ label.Padding.Vertical;
			if (label.Height != height)
			{
				label.Height = height;
			}
		};
		return label;
	}

	private static ListView Table(params (string Title, int Width)[] columns)
	{
		var list = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HideSelection = false };
		foreach (var (title, width) in columns)
		{
			list.Columns.Add(title, width);
		}
		return list;
	}

	//==================================================================
	//  BLOCK 2 - Showing the state (the main window's tick, 10 a second)
	//==================================================================
	public void ShowState(TimerState state, DateTime now, bool sounding)
	{
		if (_page.Visible)
		{
			_page.ShowState(now);
		}
		string clock = TimerState.Clock(state.Elapsed(now), 1);
		if (_clock.Text != clock)
		{
			_clock.Text = clock;
		}
		_startStop.Text = state.Running ? "St&op" : "&Start";
		_pause.Text = state.Running ? "&Pause" : "&Go on";
		_pause.Enabled = state.Started;
		_lapButton.Enabled = _editing != null || state.Running;    // a lap while paused would repeat the last time (owner 2026-11-28)
		_quietButton.Enabled = sounding;
		// owner 2026-12-02: when this run started, or when the last one ran
		string since = state.Started ? (state.StartedAt != null ? "Started " + TimerState.AtText(state.StartedAt, TimerState.CrossesDays(state.StartedAt, now)) : "")
			: state.LastRun is { Started: not null } run ? "Last run " + TimerState.Span(run.Started, run.Ended) : "";
		if (_since.Text != since)
		{
			_since.Text = since;
		}
		// this run's start, laps, pauses, or the last run's with its stop when none is going (owner 2026-11-28)
		var rows = state.Rows(now);
		string shown = string.Join("\n", rows.Select(r => $"{r.Kind}\t{r.Mark}\t{r.Time}\t{r.Total}\t{r.At}\t{r.Note}"));
		if (_shownRows != shown)
		{
			_shownRows = shown;
			_laps.BeginUpdate();
			_laps.Items.Clear();
			for (int i = rows.Count - 1; i >= 0; i--)    // the newest on top
			{
				var row = rows[i];
				_laps.Items.Add(new ListViewItem(new[] { row.Mark, row.Time, row.Total, row.At, "✎", row.Note ?? "" }) { Tag = row });
			}
			_laps.EndUpdate();
		}
		foreach (var (kind, list) in _lists)
		{
			var countdowns = state.Of(kind).ToList();
			bool same = list.Items.Count == countdowns.Count
				&& list.Items.Cast<ListViewItem>().Select(i => i.Tag).SequenceEqual(countdowns);
			if (!same)
			{
				list.BeginUpdate();
				list.Items.Clear();
				foreach (var countdown in countdowns)
				{
					string title = countdown.Name ?? countdown.Label;
					string at = countdown.Due.ToLocalTime().ToString(kind == "alarm" ? "dd.MM.yyyy HH:mm:ss" : "HH:mm:ss");
					list.Items.Add(new ListViewItem(new[] { title, "", at, "✎", "✕" }) { Tag = countdown });
				}
				list.EndUpdate();
			}
			foreach (ListViewItem item in list.Items)
			{
				var countdown = (Countdown)item.Tag!;
				item.SubItems[1].Text = TimerState.Left(countdown, now);
				// ✎ changes one in place: its name and end follow
				string title = countdown.Name ?? countdown.Label;
				string at = countdown.Due.ToLocalTime().ToString(kind == "alarm" ? "dd.MM.yyyy HH:mm:ss" : "HH:mm:ss");
				if (item.SubItems[0].Text != title)
					item.SubItems[0].Text = title;
				if (item.SubItems[2].Text != at)
					item.SubItems[2].Text = at;
			}
		}
	}

	private sealed class SteadyLabel : Label
	{
		public SteadyLabel()
		{
			SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
		}
	}
}
