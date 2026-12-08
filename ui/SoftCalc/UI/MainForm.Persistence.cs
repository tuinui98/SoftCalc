// MainForm.Persistence.cs - Settings, definitions and History files for the main window (M7)
//
// Start: settings -> window and view -> engine settings -> definitions ->
// History (and answer/$n). Close: settings and History merge. Definitions
// are also written after every change. Plan: design/m7_plan.md.

using System.Diagnostics;
using System.Text.Json.Nodes;
using SoftCalc.Engine;
using SoftCalc.Logic;
using SoftCalc.Persistence;

namespace SoftCalc.UI;

internal sealed partial class MainForm
{
	private readonly DataFolder _folder;
	private readonly AppSettings _prefs;
	private readonly string? _settingsWarning;
	private readonly List<HistoryEntry> _sessionEntries = new();
	private readonly DateTime _processStart = Process.GetCurrentProcess().StartTime;
	private DateTime? _clearedAt;
	private readonly Dictionary<string, DateTime> _deletedIds = new();    // History lines deleted here
	private int _sequence;
	private bool _engineReady;

	//==================================================================
	//  Start-up
	//==================================================================
	private void ApplySavedWindow()
	{
		var placement = _prefs.Window;
		Size = new Size(placement.Width, placement.Height);
		if (placement.HasPosition)
		{
			StartPosition = FormStartPosition.Manual;
			var areas = Screen.AllScreens.Select(s => s.WorkingArea).ToList();
			Bounds = WindowPlacement.FitOnScreen(new Rectangle(placement.X, placement.Y, placement.Width, placement.Height), areas);
		}
		if (placement.Maximized)
		{
			WindowState = FormWindowState.Maximized;
		}
		_showSamplesItem.Checked = _prefs.ShowSamples;
		SetAlwaysOnTop(_prefs.AlwaysOnTop);
		_showRibbonItem.Checked = _prefs.ShowRibbon;
		_showHintsItem.Checked = _prefs.ShowHints;
		SetTextFont(_prefs.TextFontFamily, _prefs.TextFontBase, _prefs.TextScale);
		ApplyGraphPrefs(_prefs.Graph);
	}

	private async Task RestoreSessionAsync()
	{
		await _session.SetRatesAsync(_rates.LoadCached());    // cached rates; fetched only when a conversion needs them
		await _session.SetPricesAsync(_prices.LoadCached());    // cached coin prices, due at once
		await _session.ChangeSettingsAsync(new JsonObject
		{
			["precision"] = _prefs.Precision, ["angle"] = _prefs.Angle, ["base"] = _prefs.Base,
			["rpn"] = _prefs.Rpn, ["decimals"] = _prefs.Decimals, ["pad_zeros"] = _prefs.PadZeros,
			["word_size"] = _prefs.WordSize,
		});
		if (File.Exists(_folder.DefinitionsPath))
		{
			var skipped = await _session.ImportDefinitionsAsync(PcfFile.Read(_folder.DefinitionsPath));
			if (skipped.Count > 0)
			{
				AddNotice("(some saved definitions were skipped)", string.Join("; ", skipped));
			}
		}
		var saved = HistoryStore.Visible(HistoryStore.Load(_folder.HistoryPath), _prefs.HistoryCap);
		foreach (var stored in saved)
		{
			_history.Append(new HistoryEntry(stored.Kind, stored.Input, stored.DisplayInput, stored.Text)
			{
				Id = stored.Id, Time = stored.Time, Note = stored.Note ?? "",
			});
		}
		_lastWasResult = saved.Count > 0 && saved[^1].Kind == "result";
		await _session.RestoreResultsAsync(ResultLines(_history.Entries));
		if (_settingsWarning != null)
		{
			AddNotice("(settings reset)", _settingsWarning);
		}
		_engineReady = true;
	}

	private void AddNotice(string title, string detail)
	{
		_history.Append(new HistoryEntry("notice", "", title, detail));
	}

	// Stamps an entry so it can be merged into history.jsonl at close
	private HistoryEntry Stamp(HistoryEntry entry)
	{
		var stamped = entry with
		{
			Id = HistoryStore.MakeId(_processStart, Environment.ProcessId, ++_sequence),
			Time = DateTime.UtcNow,
		};
		_sessionEntries.Add(stamped);
		return stamped;
	}

	private void OnDefinitionsChanged(string text)
	{
		if (!_engineReady)
		{
			return;    // the start-up import is not a change
		}
		try
		{
			_folder.WithLock(() => PcfFile.Write(_folder.DefinitionsPath, text));    // last writer wins
		}
		catch (IOException ex)
		{
			AddNotice("(definitions not saved)", ex.Message);
		}
	}

	//==================================================================
	//  Close
	//==================================================================
	private void SaveOnClose()
	{
		SecretClipboard.WipeNow();    // a copied password does not outlive SoftCalc
		if (_randomWindow != null && !_randomWindow.IsDisposed)
		{
			_randomWindow.SavePrefs();
		}
		if (_cryptoWindow != null && !_cryptoWindow.IsDisposed)
		{
			_cryptoWindow.SavePrefs();    // owner 2026-11-29: also when it is still open
		}
		WindowMemory.KeepOpen();
		try
		{
			CaptureSettings();
			_folder.WithLock(() => SettingsStore.SaveKeepingRibbon(_folder.SettingsPath, _prefs, _ownRibbon));
			HistoryStore.MergeAndSave(_folder, _sessionEntries.Select(ToStored), _clearedAt, _prefs.HistoryCap, _deletedIds);
			if (_engineReady)
			{
				_folder.WithLock(() => PcfFile.Write(_folder.DefinitionsPath, _session.Definitions));
			}
		}
		catch (IOException ex)
		{
			MessageBox.Show(this, "SoftCalc could not save its files.\r\n\r\n" + ex.Message, "SoftCalc",
				MessageBoxButtons.OK, MessageBoxIcon.Warning);
		}
	}

	private static StoredEntry ToStored(HistoryEntry entry)
	{
		return new StoredEntry(entry.Id, entry.Time, entry.Kind, entry.Input, entry.DisplayInput, entry.Text, entry.Note);
	}

	private void CaptureSettings()
	{
		var settings = _session.Settings;
		_prefs.Precision = (int?)settings["precision"] ?? _prefs.Precision;
		_prefs.Angle = (string?)settings["angle"] ?? _prefs.Angle;
		_prefs.Base = (string?)settings["base"] ?? _prefs.Base;
		_prefs.Rpn = (bool?)settings["rpn"] ?? _prefs.Rpn;
		_prefs.Decimals = (int?)settings["decimals"];
		_prefs.PadZeros = (bool?)settings["pad_zeros"] ?? _prefs.PadZeros;
		_prefs.WordSize = (int?)settings["word_size"] ?? _prefs.WordSize;
		_prefs.View = _view.ToString();
		_prefs.ShowSamples = _showSamplesItem.Checked;
		_prefs.AlwaysOnTop = _onTopItem.Checked;
		_prefs.ShowRibbon = _showRibbonItem.Checked;
		_prefs.ShowHints = _showHintsItem.Checked;
		var bounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
		if (_view == CalcView.Advanced)
		{
			bounds = new Rectangle(bounds.Left + SidebarWidth, bounds.Top, bounds.Width - SidebarWidth, bounds.Height);    // save the History size
		}
		_prefs.Window = new WindowPlacement
		{
			X = bounds.X, Y = bounds.Y, Width = bounds.Width, Height = bounds.Height,
			Maximized = WindowState == FormWindowState.Maximized,
		};
		_prefs.Graph = CaptureGraphPrefs();
	}

	private void ApplyGraphPrefs(GraphPrefs g)
	{
		var s = _graphSettings;
		s.Mode = g.Mode == "polar" ? GraphMode.Polar : GraphMode.XY;
		s.ShowGrid = g.ShowGrid;
		s.Function = g.Function;
		s.Trace = g.Trace;
		s.Shown.Clear();
		s.Shown.AddRange(g.Shown ?? (g.Function != null ? new List<string> { g.Function } : new List<string>()));
		s.Square = g.Square;
		s.WindowBounds = g.Window is { HasPosition: true } w ? new Rectangle(w.X, w.Y, w.Width, w.Height) : null;
		s.WindowMaximized = g.Window?.Maximized ?? false;
		s.RangeWidth = Math.Clamp(g.RangeWidth, 60, 600);
		s.PlotAspect = g.PlotAspect is > 0.05 and < 20 ? g.PlotAspect : null;
		s.Equations.Clear();
		s.Equations.AddRange((g.Equations ?? new List<string>()).Where(e => !string.IsNullOrWhiteSpace(e) && GraphSettings.IsEquation(e)));
		s.Colours.Clear();
		foreach (var (name, hex) in g.Colours ?? new Dictionary<string, string>())
		{
			if (PlotMath.ParseColour(hex) is { } argb)
			{
				s.Colours[name] = argb;
			}
		}
		(s.MinX, s.MaxX, s.GridX, s.MinY, s.MaxY, s.GridY) = (g.MinX, g.MaxX, g.GridX, g.MinY, g.MaxY, g.GridY);
		(s.MinT, s.MaxT, s.MaxR, s.GridR) = (g.MinT, g.MaxT, g.MaxR, g.GridR);
	}

	private GraphPrefs CaptureGraphPrefs()
	{
		var s = _graphSettings;
		return new GraphPrefs
		{
			Mode = s.Mode == GraphMode.Polar ? "polar" : "xy", ShowGrid = s.ShowGrid, Trace = s.Trace, Function = s.Function, Shown = s.Shown.ToList(),
			Equations = s.Equations.ToList(), Colours = s.Colours.ToDictionary(c => c.Key, c => PlotMath.FormatColour(c.Value)),
			Square = s.Square, RangeWidth = s.RangeWidth, PlotAspect = s.PlotAspect,
			Window = s.WindowBounds is { } b
				? new WindowPlacement { X = b.X, Y = b.Y, Width = b.Width, Height = b.Height, Maximized = s.WindowMaximized }
				: null,
			MinX = s.MinX, MaxX = s.MaxX, GridX = s.GridX, MinY = s.MinY, MaxY = s.MaxY, GridY = s.GridY,
			MinT = s.MinT, MaxT = s.MaxT, MaxR = s.MaxR, GridR = s.GridR,
		};
	}

	//==================================================================
	//  File menu
	//==================================================================
	private void SaveHistoryAs()
	{
		using var dialog = new SaveFileDialog { Filter = "Text file (*.txt)|*.txt", DefaultExt = "txt", FileName = "history.txt" };
		if (dialog.ShowDialog(this) != DialogResult.OK)
		{
			return;
		}
		DataFolder.WriteAtomic(dialog.FileName, _history.AllText());
	}

	private void SaveDefinitionsAs()
	{
		using var dialog = new SaveFileDialog
		{
			Filter = "Functions & Variables (*.pcf)|*.pcf", DefaultExt = "pcf",
			FileName = HistoryStore.ExportName("definitions", "pcf", DateTime.Now),
		};
		if (dialog.ShowDialog(this) == DialogResult.OK)
		{
			PcfFile.Write(dialog.FileName, PcfFile.WithGraph(_session.Definitions, _graphSettings.Equations));
		}
	}

	//==================================================================
	//  Export and Import History: history.jsonl lines, as the web and Android apps' (owner 2026-11-19)
	//==================================================================
	private const string HistoryFilter = "SoftCalc History (*.jsonl)|*.jsonl|All files (*.*)|*.*";

	// What this window's History shows, notices left out
	private void ExportHistory()
	{
		using var dialog = new SaveFileDialog
		{
			Filter = HistoryFilter, DefaultExt = "jsonl", FileName = HistoryStore.ExportName("history", "jsonl", DateTime.Now),
		};
		if (dialog.ShowDialog(this) != DialogResult.OK)
		{
			return;
		}
		var lines = _history.Entries.Where(e => e.Kind != "notice" && e.Id.Length > 0).Select(ToStored).ToList();
		DataFolder.WriteAtomic(dialog.FileName, HistoryStore.Serialize(new HistoryFile(lines, null)));
	}

	// Merges the files' lines by id into History and history.jsonl at once; $n then counts the merged results
	private async Task ImportHistoryAsync()
	{
		if (!_engineReady)
		{
			return;
		}
		using var dialog = new OpenFileDialog { Filter = HistoryFilter, Multiselect = true };
		if (dialog.ShowDialog(this) != DialogResult.OK)
		{
			return;
		}
		var imported = new List<StoredEntry>();
		var report = new List<string>();
		foreach (string path in dialog.FileNames)
		{
			var lines = HistoryStore.Visible(HistoryStore.Load(path), _prefs.HistoryCap);
			imported.AddRange(lines);
			report.Add($"{Path.GetFileName(path)}: {lines.Count} line(s)");
		}
		if (imported.Count == 0)
		{
			MessageBox.Show(this, "No History lines in:\r\n\r\n" + string.Join("\r\n", dialog.FileNames.Select(Path.GetFileName)),
				"Import History", MessageBoxButtons.OK, MessageBoxIcon.Information);
			return;
		}
		var known = _history.Entries.Select(e => e.Id).ToHashSet();
		HistoryFile merged;
		try
		{
			merged = HistoryStore.ImportAndSave(_folder, _sessionEntries.Select(ToStored), _clearedAt, _prefs.HistoryCap, _deletedIds, imported);
		}
		catch (IOException ex)
		{
			MessageBox.Show(this, "History was not imported.\r\n\r\n" + ex.Message, "Import History",
				MessageBoxButtons.OK, MessageBoxIcon.Warning);
			return;
		}
		_clearedAt = null;    // the file now holds what History shows, without the clear mark
		_deletedIds.Clear();    // written into the file already
		_history.ClearEntries();
		foreach (var stored in merged.Entries)
		{
			_history.Append(new HistoryEntry(stored.Kind, stored.Input, stored.DisplayInput, stored.Text)
			{
				Id = stored.Id, Time = stored.Time, Note = stored.Note ?? "",
			});
		}
		_lastWasResult = merged.Entries.Count > 0 && merged.Entries[^1].Kind == "result";
		await _session.ClearHistoryAsync();
		await _session.RestoreResultsAsync(ResultLines(_history.Entries));
		int added = merged.Entries.Count(e => !known.Contains(e.Id));
		AddNotice($"(History imported: {added} new line(s))", string.Join("; ", report));
	}

	private async Task LoadDefinitionsAsync()
	{
		using var dialog = new OpenFileDialog { Filter = "Functions & Variables (*.pcf)|*.pcf|All files (*.*)|*.*" };
		if (dialog.ShowDialog(this) != DialogResult.OK)
		{
			return;
		}
		var (definitions, graph) = PcfFile.SplitGraph(PcfFile.Read(dialog.FileName));
		var skipped = (await _session.ImportDefinitionsAsync(definitions)).ToList();
		await AddGraphEquationsAsync(graph, skipped);
		await RefreshStateAsync();
		_graphSettings.NotifyChanged();
		if (skipped.Count > 0)
		{
			MessageBox.Show(this, "These lines were skipped:\r\n\r\n" + string.Join("\r\n", skipped.Take(20)),
				"Load Functions & Variables", MessageBoxButtons.OK, MessageBoxIcon.Information);
		}
	}

	// [Graph] equations after the definitions, which they may use; ones already there are
	// left as they are, a bad one is skipped like a bad definition (owner 2026-11-19). Gives how many were added.
	private async Task<int> AddGraphEquationsAsync(IReadOnlyList<(int Line, string Text)> graph, List<string> skipped)
	{
		int added = 0;
		foreach (var (line, text) in graph)
		{
			if (_graphSettings.Equations.Any(e => string.Equals(e, text, StringComparison.OrdinalIgnoreCase)))
			{
				continue;
			}
			string? problem = EquationDialog.Check(text, _graphSettings.Equations)
				?? await EquationDialog.EngineProblemAsync(_session, text);
			if (problem != null)
			{
				skipped.Add($"line {line}: {text} ({problem})");
				continue;
			}
			_graphSettings.Equations.Add(text);
			_graphSettings.SetShown(text, true);
			added++;
		}
		return added;
	}
}
