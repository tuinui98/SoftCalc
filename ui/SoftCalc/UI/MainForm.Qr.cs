// MainForm.Qr.cs - `:qr` lines and the QR Code window (owner 2026-12-03)
//
// The engine reads a `:qr` line (engine qr.py) and sends its text, with `$n`
// and `#n` filled in, or asks for the clipboard's; this part opens the QR
// Code window with it. History keeps the line and the engine's message.

using SoftCalc.Engine;

namespace SoftCalc.UI;

internal sealed partial class MainForm
{
	private QrWindow? _qrWindow;

	// History's results for restore_results: their texts and the lines they came from (`#n`)
	private static List<ResultLine> ResultLines(IEnumerable<HistoryEntry> entries) =>
		entries.Where(entry => entry.Kind == "result").Select(entry => new ResultLine(QrWindow.LineOf(entry), entry.Text)).ToList();

	private QrWindow OpenQr()
	{
		if (_qrWindow == null || _qrWindow.IsDisposed)
		{
			_qrWindow = new QrWindow(() => _history.Entries) { Owner = this };
		}
		if (!_qrWindow.Visible)
		{
			_qrWindow.Show(this);
		}
		_qrWindow.Activate();
		return _qrWindow;
	}

	private void QrLine(string input, EvalReply reply)
	{
		var action = reply.Qr!;
		string? text = (string?)action["text"];
		string said = reply.Text;
		if ((bool?)action["clipboard"] == true)
		{
			text = Clipboard.ContainsText() ? Clipboard.GetText() : null;
			said = text == null ? "The clipboard holds no text" : $"QR code of the clipboard, {System.Text.Encoding.UTF8.GetByteCount(text)} bytes";
		}
		_history.Append(Stamp(new HistoryEntry("definition", input, input, said)));
		if (text != null)
		{
			OpenQr().ShowText(text);
		}
	}
}
