// MainForm.Formats.cs - The number formats typed in Input, `:fmt` (owner 2026-11-30)
//
// The engine reads `20k`, `4.7u`, `3Gi`, `2.5 billion` while the formats are
// on (engine number_formats.py) and sends their state with every eval reply.
// This part shows `fmt` on the hint line while they are on (a click turns
// them off), and asks the engine again when their time is up, so History
// says they went off without waiting for the next line.

using SoftCalc.Engine;

namespace SoftCalc.UI;

internal sealed partial class MainForm
{
	private const string FormatsBadge = "fmt";
	private readonly System.Windows.Forms.Timer _formatsTimer = new();

	private void InitFormats()
	{
		_hint.BadgeClick += async (_, _) => await FormatsOffAsync();
		_formatsTimer.Tick += async (_, _) => await FormatsDueAsync();
	}

	// The state from a reply: the mark, the time until the engine is asked again, and a notice when they ended
	private void ShowFormats(FormatsState? state)
	{
		_formatsTimer.Stop();
		if (state is { Ended: true })
		{
			Notice("Number formats off", $"{state.Minutes} min without use");
		}
		bool on = state is { IsOn: true };
		_hint.Badge = on ? FormatsBadge : "";
		if (on)
		{
			_formatsTimer.Interval = (int)Math.Clamp(state!.Left * 1000 + 250, 250, int.MaxValue);
			_formatsTimer.Start();
		}
	}

	private async Task FormatsDueAsync()
	{
		_formatsTimer.Stop();
		if (!_engineReady || _busy)
		{
			_formatsTimer.Interval = 1000;    // a line is running: its reply brings the state
			_formatsTimer.Start();
			return;
		}
		ShowFormats(await _session.FormatsAsync(off: false));
	}

	private async Task FormatsOffAsync()
	{
		if (!_engineReady)
			return;
		ShowFormats(await _session.FormatsAsync(off: true));
		Notice("Number formats off", "");
	}
}
