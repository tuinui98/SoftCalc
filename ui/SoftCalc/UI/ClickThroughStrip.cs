// ClickThroughStrip.cs - A ToolStrip whose buttons work on the first click into an inactive window
//
// A stock ToolStrip answers WM_MOUSEACTIVATE with "activate and eat": a click
// on the Ribbon while SoftCalc was not the active window only brought it to
// the front, and the button needed a second click (owner 2026-12-02:
// Interest did not open on the first click after a while in another
// program). Answering "activate" lets the same click press the button, as
// ordinary buttons do.

namespace SoftCalc.UI;

internal class ClickThroughStrip : ToolStrip
{
	private const int WmMouseActivate = 0x21;
	private const int MaActivate = 1;
	private const int MaActivateAndEat = 2;

	protected override void WndProc(ref Message m)
	{
		base.WndProc(ref m);
		if (m.Msg == WmMouseActivate && m.Result == MaActivateAndEat)
			m.Result = MaActivate;
	}
}
