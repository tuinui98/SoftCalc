// ClickThroughStrip.cs - A ToolStrip and a MenuStrip that work on the first click into an inactive window
//
// A stock ToolStrip (MenuStrip too) answers WM_MOUSEACTIVATE with "activate
// and eat": a click on the Ribbon or the menu bar while that SoftCalc window
// was not the active one only brought it to the front, and the button needed
// a second click (owner 2026-12-02: Interest did not open on the first click;
// going from the Graph or Timers window back to the Ribbon took two clicks).
// Answering "activate" lets the same click press the button, as ordinary
// buttons and other programs' menus do.

namespace SoftCalc.UI;

internal static class ClickThrough
{
	private const int WmMouseActivate = 0x21;
	private const int MaActivate = 1;
	private const int MaActivateAndEat = 2;

	public static void Fix(ref Message m)
	{
		if (m.Msg == WmMouseActivate && m.Result == MaActivateAndEat)
			m.Result = MaActivate;
	}
}

internal class ClickThroughStrip : ToolStrip
{
	protected override void WndProc(ref Message m)
	{
		base.WndProc(ref m);
		ClickThrough.Fix(ref m);
	}
}

internal class ClickThroughMenu : MenuStrip
{
	protected override void WndProc(ref Message m)
	{
		base.WndProc(ref m);
		ClickThrough.Fix(ref m);
	}
}
