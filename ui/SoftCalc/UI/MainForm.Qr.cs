// MainForm.Qr.cs - `:qr` lines and the QR Code window (owner 2026-12-03)
//
// The engine reads a `:qr` line (engine qr.py) and sends its text, with `$n`
// and `#n` filled in, or asks for the clipboard's; this part opens the QR
// Code window with it. History keeps the line and the engine's message.
// `:qr graph` and `:qr all` (owner 2026-12-08): the Graph's equations are
// added here below a [Graph] line, as Save Functions & Variables writes
// them. Add to definitions in the window comes back to AddDefinitionsAsync.
// Tools > QR & Barcode... (QR Code... before 2026-12-16) opens the window as it was. `:qr` alone (owner 2026-12-09):
// a clipboard text is sent, a picture is read as a code, else the window opens.
// `:qr wifi` alone (owner 2026-12-15) opens the window's Wi-Fi form.

using SoftCalc.Engine;
using SoftCalc.Persistence;

namespace SoftCalc.UI;

internal sealed partial class MainForm
{
	private QrWindow? _qrWindow;

	// History's results for restore_results: their texts and the lines they came from (`#n`)
	private static List<ResultLine> ResultLines(IEnumerable<HistoryEntry> entries) =>
		entries.Where(entry => entry.Kind == "result").Select(entry => new ResultLine(QrWindow.LineOf(entry), entry.Text)).ToList();

	private void OpenQrWindow() => OpenQr();

	private QrWindow OpenQr()
	{
		if (_qrWindow == null || _qrWindow.IsDisposed)
		{
			_qrWindow = new QrWindow(() => _history.Entries, _prefs.Qr) { Owner = this };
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
		if ((string?)action["make"] == "wifi")
		{
			// `:qr wifi` alone (owner 2026-12-15): the form, so the password stays out of History
			_history.Append(Stamp(new HistoryEntry("definition", input, input, said)));
			OpenQr().MakeWifi();
			return;
		}
		if ((bool?)action["clipboard"] == true)
		{
			text = Clipboard.ContainsText() ? Clipboard.GetText() : null;
			if (text == null || text.Length == 0)
			{
				string opened = "QR & Barcode window";
				if (Clipboard.ContainsImage())
				{
					int found = OpenQr().ReadClipboard();
					opened = found > 0 ? $"Code read from the clipboard picture{(found > 1 ? $" ({found} codes)" : "")}"
						: "No QR code or barcode in the clipboard picture";
				}
				else
				{
					OpenQr();
				}
				_history.Append(Stamp(new HistoryEntry("definition", input, input, opened)));
				return;
			}
			said = $"QR code of the clipboard, {System.Text.Encoding.UTF8.GetByteCount(text)} bytes";
		}
		else if ((string?)action["set"] is { } set)
		{
			var equations = _graphSettings.Equations;
			if (set == "graph" && equations.Count == 0)
			{
				text = null;
				said = "No Graph equations to send";
			}
			else
			{
				text = PcfFile.WithGraph(text ?? "", equations);
				said = $"{reply.Text}, {System.Text.Encoding.UTF8.GetByteCount(text)} bytes";
			}
		}
		_history.Append(Stamp(new HistoryEntry("definition", input, input, said)));
		if (text != null)
		{
			OpenQr().ShowText(text);
		}
	}

	// Definitions read from a QR code: added to yours, a name in both takes the code's, as Import on a phone
	// does (owner 2026-12-08); its [Graph] equations added and drawn. Gives what happened, for the window.
	private async Task<string> AddDefinitionsAsync(string text)
	{
		var (definitions, graph) = PcfFile.SplitGraph(text);
		string current = _session.Definitions;
		string kept = current.Trim().Length > 0 ? current.TrimEnd() + "\r\n" : "";
		int keptLines = kept.Split('\n').Length - 1;
		int before = CountDefinitions(current);
		var skipped = new List<string>();
		foreach (string line in await _session.ImportDefinitionsAsync(kept + definitions))
		{
			// only the code's lines; their numbers counted in the code
			var number = System.Text.RegularExpressions.Regex.Match(line, @"^line (\d+):");
			if (number.Success && int.Parse(number.Groups[1].Value) > keptLines)
			{
				skipped.Add($"line {int.Parse(number.Groups[1].Value) - keptLines}:{line[number.Length..]}");
			}
		}
		int added = await AddGraphEquationsAsync(graph, skipped);
		await RefreshStateAsync();
		_graphSettings.NotifyChanged();
		int now = CountDefinitions(_session.Definitions);
		string said = $"Definitions: {now} now ({now - before:+0;-0;0})" + (added > 0 ? $", {added} Graph equation(s) added" : "")
			+ (skipped.Count > 0 ? $", {skipped.Count} line(s) skipped" : "");
		AddNotice($"({said})", string.Join("; ", skipped.Take(20)));
		return said;
	}

	private static int CountDefinitions(string pcf) => pcf.Split('\n').Count(line => line.Contains('='));
}
