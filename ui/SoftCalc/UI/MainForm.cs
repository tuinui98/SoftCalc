// MainForm.cs - SoftCalc main window: views, menus, History, Input, keypad
//
// Standard WinForms controls (owner's choice: the original's UX, not its
// look). Behavior follows spec/SPEC.md sections 2-7 and the engine
// protocol in design/protocol.md. Files and persistence: MainForm.Persistence.cs.

using System.Text.Json.Nodes;
using SoftCalc.Engine;
using SoftCalc.Logic;
using SoftCalc.Persistence;

namespace SoftCalc.UI;

internal enum CalcView
{
	Numeric,
	History,
	Advanced,
}

internal sealed partial class MainForm : Form
{
	private const string OperatorSymbols = "+-*/^!%";

	private readonly EngineSession _session;
	private int _hintRequest;    // newest hint request; older engine replies are dropped
	private readonly HistoryView _history = new() { Dock = DockStyle.Fill };
	private readonly TextBox _input = new() { Dock = DockStyle.Top };
	// Second Input line: help for what is being typed, italic and faint (owner 2026-11-06)
	private readonly HintLine _hint = new()
	{
		Dock = DockStyle.Top, ForeColor = SystemColors.GrayText, Padding = new Padding(2, 2, 0, 0),
	};
	private readonly ToolStripMenuItem _showHintsItem = new("Show Input &Hints") { Checked = true };
	private readonly TextBox _samples = new()
	{
		Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, BorderStyle = BorderStyle.None,
		BackColor = SystemColors.Info, TabStop = false,
	};
	private readonly Keypad _keypad = new() { Dock = DockStyle.Fill };
	// Drag bar over the keypad: History above gets what the keypad gives up (owner 2026-11-16)
	private readonly Panel _keypadBar = new() { Dock = DockStyle.Top, Height = 7, Cursor = Cursors.HSplit };
	private int _keypadDragFrom = -1, _keypadDragHeight;
	private readonly SplitContainer _split = new() { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel1 };
	private readonly TableLayoutPanel _column = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4 };
	private readonly GroupBox _samplesBox = new() { Text = "Samples", Dock = DockStyle.Fill };
	private readonly Panel _keypadHost = new() { Dock = DockStyle.Fill };
	private readonly GroupBox _inputBox = new() { Text = "Input", Dock = DockStyle.Fill, Height = 52 };
	private readonly GroupBox _historyBox = new() { Text = "History", Dock = DockStyle.Fill };
	private readonly SplitContainer _sidebar = new() { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal };
	private GroupBox _graphBox = null!, _variablesBox = null!;
	private readonly InputRecall _recall;
	private readonly MenuStrip _menu = new ClickThroughMenu();
	private readonly ToolStripMenuItem _functionsMenu = new("F&unctions");
	private bool _functionsFromKeypad;    // Functions opened by the keypad's func key: a pick wraps the selection
	private readonly ToolStripMenuItem _conversionsMenu = new("&Conversions");
	private readonly ToolStripMenuItem _userFunctionsMenu = new("&User Functions");
	private readonly ToolStripMenuItem _showSamplesItem = new("&Show Samples") { Checked = true };
	private readonly ToolStripMenuItem _onTopItem = new("Always on &Top");
	private readonly ToolStripMenuItem _showRibbonItem = new("Show &Ribbon") { Checked = true };
	private readonly ToolStripMenuItem _padZerosItem = new("&Pad with Zeros");
	private readonly ToolStripMenuItem _allDigitsItem = new("&All Digits");
	private readonly Ribbon _ribbon = new();
	private List<RibbonGroup> _ribbonLayout = RibbonLayout.Default();
	private bool _ownRibbon;    // this window changed the layout (saved at close as its own)
	private string _ribbonFunctions = "";    // user function names the ribbon was built with
	private readonly Dictionary<int, ToolStripMenuItem> _textSizeItems = new();
	private readonly RatesSource _rates;
	private readonly PriceSource _prices;
	private readonly Dictionary<string, ToolStripMenuItem> _viewItems = new();
	private readonly Dictionary<string, Dictionary<object, ToolStripMenuItem>> _settingItems = new();

	private CalcView _view = CalcView.History;    // owner's default view
	private bool _lastWasResult;
	private bool _busy;
	private EngineState _state = new(new List<NamedValue>(), new List<NamedValue>(), new List<UserFunction>());
	private readonly GraphSettings _graphSettings = new();
	private DefinitionCommands _commands = null!;
	private GraphPanel _graphPanel = null!;
	private VariablesPanel _variablesPanel = null!;
	private GraphWindow? _graphWindow;
	private CompoundWindow? _compoundWindow;
	private RandomWindow? _randomWindow;
	private CryptoWindow? _cryptoWindow;
	private readonly CryptoWatcher _watcher;
	private bool _exiting;    // Exit from the tray: close for real

	// Set when the window closes to come back with a new theme (Program restarts)
	public bool RestartRequested { get; private set; }

	public MainForm(EngineSession session, DataFolder folder)
	{
		_session = session;
		_folder = folder;
		(_prefs, _settingsWarning) = SettingsStore.Load(folder.SettingsPath);
		WindowMemory.Use(_prefs.Windows);
		_recall = new InputRecall(() => _history.Entries
			.Where(entry => entry.Kind != "notice")
			.Select(entry => entry.Input)
			.ToList());
		_session.ResultTexts = () => ResultLines(_history.Entries);
		_session.Restarted += (_, reason) =>
		{
			AddNotice("(engine restarted)", $"{reason}, ready in {LineTime.Seconds(_session.LastRestart)} s");
			_lineTime = LineTime.Ready(_session.Version, _session.LastRestart, restarted: true);
			ShowFormats(null);
		};
		_session.DefinitionsChanged += (_, text) => OnDefinitionsChanged(text);
		_rates = new RatesSource(folder.RatesPath);
		_session.RatesProvider = FetchRatesAsync;
		_session.DecksProvider = ChangedDecks;
		_prices = new PriceSource(folder.PricesPath);
		_session.PricesProvider = FetchPricesAsync;
		_watcher = new CryptoWatcher(folder, _prefs.Crypto, PricesForWindowAsync)
		{
			OpenMain = ShowFromTray,
			OpenWatch = () =>
			{
				ShowFromTray();
				OpenCryptoWindow("watch");
			},
			ExitApp = ExitForReal,
		};
		Text = $"SoftCalc [v{AboutDialog.Version}]";    // owner 2026-11-10
		Icon = SvgIcon.ProgramIcon();
		StartPosition = FormStartPosition.CenterScreen;
		KeyPreview = true;
		BuildLayout();
		BuildMenus();
		InitTimers();
		InitFormats();
		_ribbonLayout = _prefs.Ribbon != null ? RibbonLayout.Clone(_prefs.Ribbon) : RibbonLayout.Default();
		RebuildRibbon();
		_history.EntryClicked += (_, entry) => RecallEntry(entry);
		_history.ArrowPressed += (_, up) =>
		{
			_input.Focus();
			ShowRecalled(up ? _recall.Up(_input.Text) : _recall.Down());
		};
		_history.ResultClicked += (_, entry) => InsertResult(entry);
		_history.DeleteClicked += async (_, entry) => await DeleteHistoryEntryAsync(entry);
		_history.QrClicked += (_, entry) => OpenQr().ShowEntry(entry, QrWindow.LinePart.Result);
		QrWindow.Send = text => OpenQr().ShowText(text);
		QrWindow.Store = new QrStore(_folder);    // round 8: kept codes (owner 2026-12-15)
		QrWindow.ToInput = PutInInput;
		QrWindow.AddDefinitions = AddDefinitionsAsync;
		QrWindow.Export = _session.ExportFormAsync;
		_history.ClearClicked += async (_, _) => await ClearHistoryAsync();
		_input.KeyDown += OnInputKeyDown;
		_input.TextChanged += (_, _) =>
		{
			_autoAnswer = _autoAnswer && InputRules.DropAutoAnswer(_input.Text) != null;    // gone once edited away
		};
		_input.TextChanged += (_, _) => UpdateHint();
		_input.TextChanged += (_, _) => InputEdited();
		_input.KeyUp += (_, _) => UpdateHint();    // caret moves
		_input.MouseUp += (_, _) => UpdateHint();
		_input.KeyPress += OnInputKeyPress;
		_input.ContextMenuStrip = BuildInputMenu();
		_keypad.KeyPressed += async (id, where) => await OnKeypad(id, where);
		_keypad.ModeChanged += (_, _) =>
		{
			_prefs.KeypadScientific = _keypad.Scientific;
			UpdateMinimumSize();    // Scientific needs a wider window
		};
		_keypad.SetScientific(_prefs.KeypadScientific);
		ApplySavedWindow();
		ApplyView(Enum.TryParse<CalcView>(_prefs.View, out var view) ? view : CalcView.History);
		Shown += async (_, _) => await StartEngineAsync();
		FormClosing += (_, e) =>
		{
			// Keep watching in the tray (Watch tab, crypto_plan C2a): the window hides instead
			if (!_exiting && e.CloseReason == CloseReason.UserClosing && _prefs.Crypto.KeepInTray && _watcher.Active)
			{
				e.Cancel = true;
				SaveOnClose();
				Hide();
				_watcher.ShowTray(hidden: true);
				return;
			}
			if (e.CloseReason == CloseReason.UserClosing && !RestartRequested && !MayCloseWithTimers())
			{
				e.Cancel = true;
				_exiting = false;    // a tray Exit called off: the close button hides again
				return;
			}
			SaveOnClose();
		};
		FormClosed += (_, _) =>
		{
			_watcher.Dispose();
			_session.Dispose();
		};
	}

	//==================================================================
	//  Layout
	//==================================================================
	private void BuildLayout()
	{
		var historyBox = _historyBox;
		historyBox.Controls.Add(_history);
		_samplesBox.Controls.Add(_samples);
		_inputBox.Controls.Add(_hint);
		_hint.SizeChanged += (_, _) => FitHint();    // the window or the font changed: one line or two
		_inputBox.Controls.Add(_input);    // added last: docks first, above the hint
		_keypadHost.Controls.Add(_keypad);
		_keypadHost.Controls.Add(_keypadBar);
		WireKeypadBar();

		_column.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));    // not AutoSize: never wider than the window
		_column.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
		_column.RowStyles.Add(new RowStyle(SizeType.Absolute, 110));
		_column.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
		_column.RowStyles.Add(new RowStyle(SizeType.Absolute, 150));
		_column.Controls.Add(historyBox, 0, 0);
		_column.Controls.Add(_samplesBox, 0, 1);
		_column.Controls.Add(_inputBox, 0, 2);
		_column.Controls.Add(_keypadHost, 0, 3);

		// Sidebar: Graph above Variables, each in its own titled box
		_commands = new DefinitionCommands(_session, this, RefreshStateAsync, () => _state);
		_commands.Renamed += (oldName, newName) => _graphSettings.Rename(oldName, newName);
		_graphPanel = new GraphPanel(_session, _graphSettings, _commands, OpenGraphWindow) { Dock = DockStyle.Fill };
		_variablesPanel = new VariablesPanel(_commands) { Dock = DockStyle.Fill };
		var sidebar = _sidebar;
		_graphBox = Titled("Graph", _graphPanel);
		_variablesBox = Titled("Variables", _variablesPanel);
		sidebar.Panel1.Controls.Add(_graphBox);
		sidebar.Panel2.Controls.Add(_variablesBox);
		Load += (_, _) => sidebar.SplitterDistance = (int)(sidebar.Height * 0.6);
		_split.Panel1.Controls.Add(sidebar);
		_split.Panel2.Controls.Add(_column);

		_ribbon.CustomizeRequested += (_, _) => CustomizeRibbon();
		_ribbon.HideRequested += (_, _) => _showRibbonItem.PerformClick();
		Controls.Add(_split);
		Controls.Add(_ribbon);    // docks under the menu bar
		Controls.Add(_menu);
		MainMenuStrip = _menu;
		Load += (_, _) => PlaceSidebar();
		WireSizes();
	}

	private const int SidebarStart = 300;

	// Graph + Variables column width the window grows by in Advanced View: as wide as it is when
	// shown, the width it will take when it is not (MainForm.Sizes.cs)
	private int SidebarWidth => (IsHandleCreated && !_split.Panel1Collapsed ? _split.SplitterDistance : _sidebarWant) + _split.SplitterWidth;

	// History and Numeric views share one window size; Advanced adds the
	// sidebar on the left, so History and Input stay where they are on
	// screen (owner 2026-11-07). A maximized window only swaps the panels.
	private void ResizeForSidebar(bool show)
	{
		if (WindowState != FormWindowState.Normal)
		{
			return;
		}
		int w = SidebarWidth;
		var bounds = show
			? new Rectangle(Left - w, Top, Width + w, Height)
			: new Rectangle(Left + w, Top, Math.Max(MinimumSize.Width, Width - w), Height);
		var area = Screen.FromRectangle(Bounds).WorkingArea;
		if (bounds.Left < area.Left && StartPosition == FormStartPosition.Manual)
		{
			bounds.X = area.Left;    // no room on the left: the window moves right
		}
		Bounds = bounds;
	}

	private static GroupBox Titled(string title, Control content)
	{
		var box = new GroupBox { Text = title, Dock = DockStyle.Fill };
		box.Controls.Add(content);
		return box;
	}

	private void OpenGraphWindow()
	{
		if (_graphWindow == null || _graphWindow.IsDisposed)
		{
			_graphWindow = new GraphWindow(_session, _graphSettings, _commands, value =>
			{
				Activate();
				InsertValue(value);
			});
			_graphWindow.UpdateFunctions(_state.Functions);
			_graphWindow.Show(this);
		}
		else
		{
			_graphWindow.Activate();
		}
	}

	private void OpenCompoundWindow()
	{
		if (_compoundWindow == null || _compoundWindow.IsDisposed)
		{
			_compoundWindow = new CompoundWindow(_session, _prefs.Compound);
			_compoundWindow.Show(this);
		}
		else
		{
			_compoundWindow.Activate();
		}
	}

	// Tools > Random (design/random_plan.md); a drawn number goes to Input at the caret
	private void OpenRandomWindow()
	{
		if (_randomWindow == null || _randomWindow.IsDisposed)
		{
			// Seed draws in an engine of the window's own, at the main window's precision
			var seeds = new SeedEngine(_session.StartInfo, () => (int?)_session.Settings["precision"] ?? _prefs.Precision);
			_randomWindow = new RandomWindow(_prefs.Random, InsertValue, seeds, new CardStore(_folder));
			_randomWindow.Show(this);
		}
		else
		{
			_randomWindow.Activate();
		}
	}

	// card() in Input (owner 2026-11-24): cards.json again when it changed since the last line
	private (DateTime Time, long Length) _decksStamp = (DateTime.MinValue, -2);

	private System.Text.Json.Nodes.JsonObject? ChangedDecks()
	{
		string path = Path.Combine(_folder.Root, "cards.json");
		var info = new FileInfo(path);
		var stamp = info.Exists ? (info.LastWriteTimeUtc, info.Length) : (DateTime.MinValue, -1L);
		if (stamp == _decksStamp)
		{
			return null;
		}
		_decksStamp = stamp;
		var file = (info.Exists ? CardStore.TryRead(path) : null) ?? new CardFile();
		return CardStore.EngineDecks(file.Decks);
	}

	// File > Export Decks / Import Decks: all my card decks in one zip (owner 2026-11-23); through
	// the Random window's store when it is open, so it shows them and does not write over them
	private void ExportDecks()
	{
		var store = _randomWindow is { IsDisposed: false } open ? open.Cards : new CardStore(_folder);
		if (RandomWindow.SaveDecksZip(this, store) is { } said)
		{
			MessageBox.Show(this, said, "Export Decks", MessageBoxButtons.OK, MessageBoxIcon.Information);
		}
	}

	private void ImportDecks()
	{
		var open = _randomWindow is { IsDisposed: false } window ? window : null;
		var store = open?.Cards ?? new CardStore(_folder);
		if (RandomWindow.OpenDecksZip(this, store) is { } said)
		{
			open?.DecksImported();
			MessageBox.Show(this, said.Text, "Import Decks", MessageBoxButtons.OK, said.Error ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
		}
	}

	// Tools > Cryptocurrency: address checks and fees, offline (design/crypto_plan.md C0)
	private void OpenCryptoWindow(string? tab = null)
	{
		if (tab != null)
		{
			_prefs.Crypto.Tab = tab;
		}
		if (_cryptoWindow == null || _cryptoWindow.IsDisposed)
		{
			_cryptoWindow = new CryptoWindow(_prefs.Crypto, _watcher, InsertValue, PricesForWindowAsync);
			_cryptoWindow.Show(this);
		}
		else
		{
			if (tab != null)
			{
				_cryptoWindow.ShowTab(tab);
			}
			_cryptoWindow.Activate();
		}
	}

	// File > Exit, the tray's Exit and a restart close SoftCalc even when it keeps watching in the tray
	private void ExitForReal()
	{
		_exiting = true;
		Close();
	}

	// From the tray icon: the window back as it was
	private void ShowFromTray()
	{
		Show();
		if (WindowState == FormWindowState.Minimized)
		{
			WindowState = FormWindowState.Normal;
		}
		Activate();
		_watcher.ShowTray(hidden: false);
	}

	// History and Input font (owner 2026-11-06); the Input row grows with it
	// History and Input font: base size from the Font dialog times the Text Size percentage
	private void SetTextFont(string family, float baseSize, int percent)
	{
		_prefs.TextFontFamily = family;
		_prefs.TextFontBase = baseSize;
		_prefs.TextScale = percent;
		var font = new Font(family, baseSize * percent / 100f);
		_history.Font = font;
		_input.Font = font;
		_keypad.Font = font;
		_hint.Font = new Font(font, FontStyle.Italic);
		LayoutInputRow();
		foreach (var (step, item) in _textSizeItems)
		{
			item.Checked = step == percent;
		}
	}

	private void LayoutInputRow()
	{
		int frame = Math.Max(29, _inputBox.Height - _inputBox.DisplayRectangle.Height);
		_hint.Visible = _showHintsItem.Checked;
		_hint.Height = _showHintsItem.Checked ? _hint.Font.Height * _hintLines + 4 : 0;    // Visible reads false before Show
		_column.RowStyles[2].Height = _input.PreferredHeight + _hint.Height + frame + 2;
		_column.PerformLayout();    // a row style change alone does not lay the rows out again
		UpdateMinimumSize();
	}

	// Owner 2026-11-26: a hint line too narrow for HintLines.MinChars characters takes two lines, kept
	// while the width stays (never switched by the text, which made the row jump while typing)
	private int _hintLines = 1;

	private void FitHint()
	{
		int room = _hint.ClientSize.Width - _hint.Padding.Horizontal;
		int sample = TextRenderer.MeasureText(HintLines.Sample, _hint.Font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
		int lines = room <= 0 ? _hintLines : HintLines.For(sample, room);
		if (lines != _hintLines)
		{
			_hintLines = lines;
			LayoutInputRow();
		}
	}

	private void UpdateHint()
	{
		if (!_showHintsItem.Checked)
		{
			return;
		}
		_ = ShowHintAsync(_input.Text, _input.SelectionStart, ++_hintRequest);
	}

	// The engine's hint for the caret (protocol `hint`, one set of rules with the web app,
	// owner 2026-11-18); shown only when the reply is still for the current text
	private async Task ShowHintAsync(string text, int caret, int request)
	{
		try
		{
			// a timer's or alarm's name in quotes: the names in use (owner 2026-11-28); the engine does not know them
			string? hint = Timers.NameHint(text[..Math.Min(caret, text.Length)]) ?? await _session.HintAsync(text, caret);
			if (request == _hintRequest && _showHintsItem.Checked && !_busy)
			{
				_hint.Text = _autoAnswer
					? InputRules.AutoAnswerHint + (hint == null ? "" : "  |  " + hint)
					: hint ?? _lineTime ?? "";    // no hint for the text: how long the last line took
			}
		}
		catch (EngineException)
		{
			// engine not ready or restarting: keep the last hint
		}
	}

	private void ChooseTextFont()
	{
		using var dialog = new FontDialog
		{
			Font = new Font(_input.Font.FontFamily, _prefs.TextFontBase), ShowEffects = false, AllowVerticalFonts = false, FontMustExist = true,
			MinSize = 6, MaxSize = 48,
		};
		if (dialog.ShowDialog(this) == DialogResult.OK)
		{
			SetTextFont(dialog.Font.FontFamily.Name, dialog.Font.SizeInPoints, 100);    // a chosen size is the new 100%
		}
	}

	// View > Theme: System / Light / Dark; choosing another restarts SoftCalc
	private ToolStripMenuItem BuildThemeMenu()
	{
		var menu = new ToolStripMenuItem("&Theme");
		foreach (var (name, label) in new[] { ("system", "&System"), ("light", "&Light"), ("dark", "&Dark") })
		{
			var item = new ToolStripMenuItem(label) { Checked = _prefs.Theme == name };
			item.Click += (_, _) =>
			{
				if (_prefs.Theme == name)
				{
					return;
				}
				_prefs.Theme = name;
				RestartRequested = true;
				ExitForReal();    // saves settings and History, then Program starts a new SoftCalc
			};
			menu.DropDownItems.Add(item);
		}
		return menu;
	}

	private void SetAlwaysOnTop(bool onTop)
	{
		_onTopItem.Checked = onTop;
		TopMost = onTop;    // owned windows (Graph, Compound Interest) stay above it
	}

	// The Crypto window's values: the same prices the engine uses, handed to it too
	private async Task<CoinPrices?> PricesForWindowAsync()
	{
		var payload = await _prices.FetchAsync();
		await _session.SetPricesAsync(payload);
		return _prices.Held;
	}

	// Coin prices (CoinGecko): only when a line converts a coin to a currency
	private async Task<JsonObject> FetchPricesAsync()
	{
		UseWaitCursor = true;
		try
		{
			return await _prices.FetchAsync();
		}
		finally
		{
			UseWaitCursor = false;
		}
	}

	// The only network access: runs when a currency conversion needs rates
	private async Task<JsonObject> FetchRatesAsync()
	{
		UseWaitCursor = true;
		try
		{
			return await _rates.FetchAsync();
		}
		finally
		{
			UseWaitCursor = false;
		}
	}

	// The keypad row's height: dragged by the bar on top, kept in settings (96-dpi pixels)
	private void WireKeypadBar()
	{
		_keypadBar.MouseDown += (_, e) =>
		{
			if (e.Button == MouseButtons.Left)
			{
				_keypadDragFrom = Cursor.Position.Y;
				_keypadDragHeight = (int)_column.RowStyles[3].Height;
			}
		};
		_keypadBar.MouseMove += (_, _) =>
		{
			if (_keypadDragFrom < 0)
			{
				return;
			}
			int least = LogicalToDeviceUnits(AppSettings.KeypadLeast);    // keys no flatter than the owner's dev window (2026-11-16)
			int most = Math.Max(least, _column.Height - (int)_column.RowStyles[2].Height - LogicalToDeviceUnits(80));
			int height = Math.Clamp(_keypadDragHeight + _keypadDragFrom - Cursor.Position.Y, least, most);
			_column.RowStyles[3].Height = height;    // the layout follows the mouse
			_prefs.KeypadHeight = height * 96 / DeviceDpi;
			UpdateMinimumSize();
		};
		_keypadBar.MouseUp += (_, _) => _keypadDragFrom = -1;
		_keypadBar.Paint += (_, e) =>
		{
			int x = _keypadBar.Width / 2, y = _keypadBar.Height / 2;
			using var grip = new Pen(SystemColors.ControlDark, 1f);
			e.Graphics.DrawLine(grip, x - 16, y - 1, x + 16, y - 1);
			e.Graphics.DrawLine(grip, x - 16, y + 1, x + 16, y + 1);
		};
		_keypadBar.Resize += (_, _) => _keypadBar.Invalidate();
	}

	private void ApplyView(CalcView view)
	{
		bool wasAdvanced = _view == CalcView.Advanced;
		_view = view;
		if (wasAdvanced != (view == CalcView.Advanced))
		{
			MinimumSize = Size.Empty;    // the new view's is set below
			ResizeForSidebar(view == CalcView.Advanced);
		}
		bool samples = _showSamplesItem.Checked && view != CalcView.Numeric;    // Numeric never shows Samples [KEEP]
		// tall enough for every sample line (six since the rand line, owner 2026-11-15)
		int sampleLines = Samples.Infix.Split('\n').Length;
		_column.RowStyles[1].Height = samples ? sampleLines * _samples.Font.Height + 30 : 0;
		_samplesBox.Visible = samples;
		_column.RowStyles[3].Height = view == CalcView.Numeric ? LogicalToDeviceUnits(_prefs.KeypadHeight) : 0;
		_keypadHost.Visible = view == CalcView.Numeric;
		_ribbon.Visible = _showRibbonItem.Checked;    // in every view (owner 2026-11-20: Numeric hid it)
		_split.Panel1Collapsed = view != CalcView.Advanced;
		foreach (var (name, item) in _viewItems)
		{
			item.Checked = name == view.ToString();
		}
		PlaceSidebar();
		FitKeypadRow();
		UpdateMinimumSize();
	}

	//==================================================================
	//  Menus
	//==================================================================
	private void BuildMenus()
	{
		var file = new ToolStripMenuItem("&File");
		file.DropDownItems.Add(new ToolStripMenuItem("&Help", null, (_, _) => HelpWindow.Open("getting-started", this))
		{
			ShortcutKeyDisplayString = "F1",    // the key itself: HelpWindow.HelpKey, in every window
		});
		file.DropDownItems.Add(new ToolStripMenuItem("A&bout SoftCalc...", null, (_, _) =>
		{
			using var about = new AboutDialog(_folder.Root);
			about.ShowDialog(this);
		}));
		file.DropDownItems.Add(new ToolStripSeparator());
		file.DropDownItems.Add(new ToolStripMenuItem("S&ave History...", null, (_, _) => SaveHistoryAs()));
		file.DropDownItems.Add(new ToolStripMenuItem("&Export History...", null, (_, _) => ExportHistory()));
		file.DropDownItems.Add(new ToolStripMenuItem("&Import History...", null, async (_, _) => await ImportHistoryAsync()));
		file.DropDownItems.Add(new ToolStripSeparator());
		file.DropDownItems.Add(new ToolStripMenuItem("&Save Functions && Variables...", null, (_, _) => SaveDefinitionsAs()));
		file.DropDownItems.Add(new ToolStripMenuItem("&Load Functions && Variables...", null,
			async (_, _) => await LoadDefinitionsAsync()));
		file.DropDownItems.Add(new ToolStripSeparator());
		file.DropDownItems.Add(new ToolStripMenuItem("Export &Decks...", null, (_, _) => ExportDecks()));
		file.DropDownItems.Add(new ToolStripMenuItem("Import Dec&ks...", null, (_, _) => ImportDecks()));
		file.DropDownItems.Add(new ToolStripSeparator());
		file.DropDownItems.Add(new ToolStripMenuItem("E&xit", null, (_, _) => ExitForReal()));

		var view = new ToolStripMenuItem("&View");
		view.DropDownItems.Add(new ToolStripMenuItem("&Clear History", null, async (_, _) => await ClearHistoryAsync()));
		view.DropDownItems.Add(new ToolStripSeparator());
		AddViewItem(view, "&Numeric Calc", CalcView.Numeric);
		AddViewItem(view, "H&istory View", CalcView.History);
		AddViewItem(view, "&Advanced View", CalcView.Advanced);
		view.DropDownItems.Add(new ToolStripSeparator());
		AddSettingItem(view.DropDownItems, "base", "hex", "&Hexadecimal Output");
		AddSettingItem(view.DropDownItems, "base", "dec", "&Decimal Output");
		AddSettingItem(view.DropDownItems, "base", "oct", "&Octal Output");
		AddSettingItem(view.DropDownItems, "base", "bin", "&Binary Output");
		var wordSize = new ToolStripMenuItem("&Word Size");    // bits for twos(x) / signed(x)
		foreach (int bits in new[] { 8, 16, 32, 64 })
		{
			AddSettingItem(wordSize.DropDownItems, "word_size", bits, $"{bits} bits");
		}
		view.DropDownItems.Add(wordSize);
		view.DropDownItems.Add(new ToolStripSeparator());
		_showSamplesItem.Click += (_, _) =>
		{
			_showSamplesItem.Checked = !_showSamplesItem.Checked;
			ApplyView(_view);
		};
		view.DropDownItems.Add(_showSamplesItem);
		_onTopItem.Click += (_, _) => SetAlwaysOnTop(!_onTopItem.Checked);
		view.DropDownItems.Add(_onTopItem);
		_showRibbonItem.Click += (_, _) =>
		{
			_showRibbonItem.Checked = !_showRibbonItem.Checked;
			ApplyView(_view);
		};
		view.DropDownItems.Add(_showRibbonItem);
		view.DropDownItems.Add(new ToolStripMenuItem("C&ustomize Ribbon...", null, (_, _) => CustomizeRibbon()));
		var decimals = new ToolStripMenuItem("Deci&mal Places");
		decimals.DropDownItems.Add(new ToolStripMenuItem("&More", null, async (_, _) => await StepDecimalsAsync(+1)));
		decimals.DropDownItems.Add(new ToolStripMenuItem("&Fewer", null, async (_, _) => await StepDecimalsAsync(-1)));
		_allDigitsItem.Click += async (_, _) => await ChangeDecimalsAsync(null);
		decimals.DropDownItems.Add(_allDigitsItem);
		decimals.DropDownItems.Add(new ToolStripSeparator());
		_padZerosItem.Click += async (_, _) => await ChangeSettingAsync("pad_zeros", !_padZerosItem.Checked);
		decimals.DropDownItems.Add(_padZerosItem);
		view.DropDownItems.Add(decimals);
		var textSize = new ToolStripMenuItem("Te&xt Size");
		foreach (int percent in new[] { 100, 125, 150, 175, 200 })
		{
			var item = new ToolStripMenuItem($"{percent}%", null, (_, _) => SetTextFont(_prefs.TextFontFamily, _prefs.TextFontBase, percent));
			_textSizeItems[percent] = item;
			textSize.DropDownItems.Add(item);
		}
		textSize.DropDownItems.Add(new ToolStripSeparator());
		textSize.DropDownItems.Add(new ToolStripMenuItem("&Font...", null, (_, _) => ChooseTextFont()));
		view.DropDownItems.Add(textSize);
		_showHintsItem.Click += (_, _) =>
		{
			_showHintsItem.Checked = !_showHintsItem.Checked;
			LayoutInputRow();
			UpdateHint();
		};
		view.DropDownItems.Add(_showHintsItem);
		view.DropDownItems.Add(BuildThemeMenu());
		view.DropDownItems.Add(new ToolStripSeparator());
		var options = new ToolStripMenuItem("Advanced &Options");
		AddSettingItem(options.DropDownItems, "angle", "deg", "&Degrees");
		AddSettingItem(options.DropDownItems, "angle", "rad", "&Radians");
		AddSettingItem(options.DropDownItems, "angle", "grad", "&Grads");
		options.DropDownItems.Add(new ToolStripSeparator());
		AddSettingItem(options.DropDownItems, "rpn", true, "R&PN Mode");
		options.DropDownItems.Add(new ToolStripSeparator());
		AddSettingItem(options.DropDownItems, "precision", 32, "&Low Precision (32)");
		AddSettingItem(options.DropDownItems, "precision", 64, "&Medium Precision (64)");
		AddSettingItem(options.DropDownItems, "precision", 128, "&High Precision (128)");
		AddSettingItem(options.DropDownItems, "precision", 512, "&Extreme Precision (512) ** slow");
		view.DropDownItems.Add(options);

		var tools = new ToolStripMenuItem("&Tools");
		tools.DropDownItems.Add(new ToolStripMenuItem("&Graph...", null, (_, _) => OpenGraphWindow()));
		tools.DropDownItems.Add(new ToolStripMenuItem("&Compound Interest...", null, (_, _) => OpenCompoundWindow()));
		tools.DropDownItems.Add(new ToolStripMenuItem("&Random...", null, (_, _) => OpenRandomWindow()));
		tools.DropDownItems.Add(new ToolStripMenuItem("Cr&yptocurrency...", null, (_, _) => OpenCryptoWindow()));
		tools.DropDownItems.Add(new ToolStripMenuItem("S&topwatch && Timers...", null, (_, _) => OpenTimersWindow()));
		// the Tag keeps ribbon buttons made before 2026-12-16 (then "QR Code...")
		tools.DropDownItems.Add(new ToolStripMenuItem("&QR && Barcode...", null, (_, _) => OpenQrWindow()) { Tag = "QR Code" });

		_menu.Items.AddRange(new ToolStripItem[] { file, view, _functionsMenu, _conversionsMenu, tools });
	}

	private void AddViewItem(ToolStripMenuItem parent, string text, CalcView target)
	{
		var item = new ToolStripMenuItem(text, null, (_, _) => ApplyView(target));
		_viewItems[target.ToString()] = item;
		parent.DropDownItems.Add(item);
	}

	private void AddSettingItem(ToolStripItemCollection parent, string key, object value, string text)
	{
		var item = new ToolStripMenuItem(text);
		item.Click += async (_, _) => await ChangeSettingAsync(key, value);
		if (!_settingItems.TryGetValue(key, out var items))
		{
			items = new Dictionary<object, ToolStripMenuItem>();
			_settingItems[key] = items;
		}
		items[value] = item;
		parent.Add(item);
	}

	private void BuildCatalogMenus(Catalog catalog)
	{
		_functionsMenu.DropDownItems.Clear();
		foreach (var (group, names) in catalog.FunctionGroups)
		{
			var groupItem = new ToolStripMenuItem(group);
			AddFunctionItems(groupItem, names);
			// Functions > Matrix (owner 2026-11-25): the ten used most, a separator, then its submenus
			if (catalog.Subgroups?.GetValueOrDefault(group) is { Count: > 0 } subgroups)
			{
				groupItem.DropDownItems.Add(new ToolStripSeparator());
				foreach (var (subgroup, subnames) in subgroups)
				{
					var subItem = new ToolStripMenuItem(subgroup);
					AddFunctionItems(subItem, subnames);
					groupItem.DropDownItems.Add(subItem);
				}
			}
			_functionsMenu.DropDownItems.Add(groupItem);
		}
		_functionsMenu.DropDownItems.Add(new ToolStripSeparator());
		_functionsMenu.DropDownItems.Add(_userFunctionsMenu);

		FillConversions(_conversionsMenu.DropDownItems, catalog);
		RebuildRibbon();    // functions and conversion pairs can now be found
	}

	private void AddFunctionItems(ToolStripMenuItem parent, IEnumerable<string> names)
	{
		foreach (string name in names)
		{
			parent.DropDownItems.Add(new ToolStripMenuItem(name, null,
				async (_, _) => await InsertFunctionOrOperatorAsync(name)));
		}
	}

	private void FillConversions(ToolStripItemCollection items, Catalog catalog)
	{
		items.Clear();
		foreach (var (category, units) in catalog.ConversionGroups)
		{
			if (category == "Time zone" && catalog.CryptoGroups is { Count: > 0 })
			{
				items.Add(CryptoMenu(catalog.CryptoGroups, catalog.CryptoTargets ?? Array.Empty<string>()));
			}
			var categoryItem = new ToolStripMenuItem(category);
			foreach (string source in units)
			{
				var sourceItem = new ToolStripMenuItem(source);
				foreach (string target in units.Where(u => u != source))
				{
					sourceItem.DropDownItems.Add(new ToolStripMenuItem(target, null, async (_, _) =>
						await InsertFromMenuAsync(new JsonObject
						{
							["kind"] = "conversion", ["source"] = source, ["target"] = target,
						})));
				}
				categoryItem.DropDownItems.Add(sourceItem);
			}
			if (category == "Currency")
			{
				AddCurrencyHalves(categoryItem, catalog.Currencies);
			}
			items.Add(categoryItem);
		}
		var formats = new ToolStripMenuItem("Date Format");
		foreach (string name in catalog.Formats)
		{
			formats.DropDownItems.Add(new ToolStripMenuItem(name, null, async (_, _) =>
				await InsertFromMenuAsync(new JsonObject { ["kind"] = "format", ["name"] = name })));
		}
		items.Add(new ToolStripSeparator());
		items.Add(formats);
	}

	// Conversions > Cryptocurrency > coin > unit > target (owner 2026-11-24): the coin's other
	// units, then the other coins, then the common currencies
	private ToolStripMenuItem CryptoMenu(IReadOnlyList<KeyValuePair<string, IReadOnlyList<string>>> coins,
		IReadOnlyList<string> currencies)
	{
		var menu = new ToolStripMenuItem("Cryptocurrency");
		foreach (var (coin, units) in coins)
		{
			var coinItem = new ToolStripMenuItem(coin);
			foreach (string source in units)
			{
				var sourceItem = new ToolStripMenuItem(source);
				var others = coins.Where(c => c.Key != coin && c.Value.Count > 0).Select(c => c.Value[0]);
				foreach (var targets in new[] { units.Where(u => u != source), others, currencies })
				{
					if (sourceItem.DropDownItems.Count > 0 && targets.Any())
					{
						sourceItem.DropDownItems.Add(new ToolStripSeparator());
					}
					foreach (string target in targets)
					{
						sourceItem.DropDownItems.Add(new ToolStripMenuItem(target, null, async (_, _) =>
							await InsertFromMenuAsync(new JsonObject
							{
								["kind"] = "conversion", ["source"] = source, ["target"] = target,
							})));
					}
				}
				coinItem.DropDownItems.Add(sourceItem);
			}
			menu.DropDownItems.Add(coinItem);
		}
		return menu;
	}

	// Below the common pairs: From inserts " [THB", To inserts "->USD]" (owner 2026-11-06)
	private void AddCurrencyHalves(ToolStripMenuItem category, IReadOnlyList<string> codes)
	{
		category.DropDownItems.Add(new ToolStripSeparator());
		foreach (var (label, kind) in new[] { ("&From", "currency_from"), ("&To", "currency_to") })
		{
			var group = new ToolStripMenuItem(label);
			foreach (string code in codes)
			{
				group.DropDownItems.Add(new ToolStripMenuItem(code, null, async (_, _) =>
					await InsertFromMenuAsync(new JsonObject { ["kind"] = kind, ["code"] = code })));
			}
			category.DropDownItems.Add(group);
		}
	}

	private void BuildUserFunctionsMenu()
	{
		_userFunctionsMenu.DropDownItems.Clear();
		foreach (var fn in _state.Functions)
		{
			string label = $"{fn.Name}({string.Join(", ", fn.Parameters)})";
			_userFunctionsMenu.DropDownItems.Add(new ToolStripMenuItem(label, null, async (_, _) =>
				await InsertFromMenuAsync(new JsonObject { ["kind"] = "function", ["name"] = fn.Name }))
			{
				Tag = fn.Name,    // ribbon command id: the name, so new parameters keep the button
			});
		}
		_userFunctionsMenu.Enabled = _state.Functions.Count > 0;
		string names = string.Join(",", _state.Functions.Select(fn => fn.Name));
		if (names != _ribbonFunctions)
		{
			_ribbonFunctions = names;
			RebuildRibbon();
		}
	}

	private void ShowSettingChecks()
	{
		var settings = _session.Settings;
		foreach (var (key, items) in _settingItems)
		{
			var current = settings[key];
			foreach (var (value, item) in items)
			{
				item.Checked = current != null && current.ToJsonString() == JsonValue.Create(value)?.ToJsonString();
			}
		}
		_ribbon.ShowSettings(settings);
		_padZerosItem.Checked = (bool?)settings["pad_zeros"] == true;
		_allDigitsItem.Checked = settings["decimals"] == null;
		_history.ShortCells = settings["decimals"] == null;    // a set number of places shows as given
		bool rpn = (bool?)settings["rpn"] == true;
		_samples.Text = rpn ? Samples.Rpn : Samples.Infix;
		_inputBox.Text = rpn ? "Input  -  RPN mode" : "Input";    // visible in every view
		_keypad.SetModes((string?)settings["base"], (string?)settings["angle"]);
	}

	//==================================================================
	//  Engine actions
	//==================================================================
	private async Task StartEngineAsync()
	{
		_input.Enabled = false;
		try
		{
			await _session.StartAsync();
			await RestoreSessionAsync();
			_ribbonHeld = true;    // one ribbon build once catalog and user functions are in
			try
			{
				BuildCatalogMenus(await _session.CatalogAsync());
				await RefreshStateAsync();
			}
			finally
			{
				_ribbonHeld = false;
			}
			RebuildRibbon();
			ShowSettingChecks();
			_input.Enabled = true;
			_input.Focus();
			// from the program's start, as the web app's status line counts from the page's (owner 2026-11-30)
			var started = DateTime.Now - System.Diagnostics.Process.GetCurrentProcess().StartTime;
			_lineTime = LineTime.Ready(_session.Version, started, restarted: false);
			UpdateHint();
		}
		catch (Exception ex)
		{
			MessageBox.Show(this, "The calculation engine could not start.\r\n\r\n" + ex.Message,
				"SoftCalc", MessageBoxButtons.OK, MessageBoxIcon.Error);
		}
	}

	private async Task RefreshStateAsync()
	{
		_state = await _session.StateAsync();
		BuildUserFunctionsMenu();
		_graphPanel.UpdateFunctions(_state.Functions);
		_variablesPanel.UpdateValues(_state);
		if (_graphWindow != null && !_graphWindow.IsDisposed)
		{
			_graphWindow.UpdateFunctions(_state.Functions);
		}
	}

	// How long the last line took, shown in the hint line when it has nothing else (owner 2026-11-24)
	private string? _lineTime;

	private async Task SubmitAsync()
	{
		if (_busy || !_engineReady)
		{
			return;    // before start-up finishes, Enter waits; the typed text stays
		}
		_busy = true;
		_input.ReadOnly = true;
		var clock = System.Diagnostics.Stopwatch.StartNew();
		// past a second, the hint line counts while the line runs, so the window does not look stuck
		using var working = new System.Windows.Forms.Timer { Interval = 200 };
		working.Tick += (_, _) =>
		{
			if (clock.Elapsed >= LineTime.WorkingAfter && _showHintsItem.Checked)
			{
				_hint.Text = LineTime.Working(clock.Elapsed);
			}
		};
		working.Start();
		try
		{
			// ?word opens Help at it (owner 2026-11-26); the engine never sees the line
			if (HelpFind.IsHelpLine(_input.Text))
			{
				HelpWindow.OpenAt(HelpFind.Query(_input.Text), this);
				_input.Clear();
				return;
			}
			// :exit / :quit closes as the close button does, :restart starts a new engine (owner 2026-11-30)
			if (AppCommands.Of(_input.Text) is { } command)
			{
				_input.Clear();
				if (command == AppCommands.Exit)
					BeginInvoke(Close);    // after this handler is done with Input
				else
				{
					_hint.Text = "Restarting the engine...";
					await _session.RestartNowAsync("typed :restart");
				}
				return;
			}
			string? lastInput = _history.Entries.LastOrDefault(entry => entry.Kind != "notice")?.Input;
			string? line = InputRules.ResolveSubmit(_input.Text, lastInput);
			if (line == null)
			{
				return;
			}
			var reply = await _session.EvalAsync(line);
			_lineTime = LineTime.Took(clock.Elapsed);
			ShowFormats(reply.Formats);    // :fmt (MainForm.Formats.cs)
			if (reply.Kind == "empty")
			{
				return;
			}
			if (reply.Qr != null)
			{
				QrLine(line, reply);    // :qr (MainForm.Qr.cs)
				_recall.Reset();
				_history.SelectedIndex = -1;
				_input.Clear();
				return;
			}
			if (reply.Timer != null)
			{
				await TimerLineAsync(line, reply);    // :sw, :lap, :timer, :alarm (MainForm.Timers.cs)
				_recall.Reset();
				_history.SelectedIndex = -1;
				_input.Clear();
				return;
			}
			_history.Append(Stamp(new HistoryEntry(reply.Kind, reply.Input, reply.DisplayInput, reply.Text) { Note = reply.Note }));
			_recall.Reset();
			_history.SelectedIndex = -1;
			_lastWasResult = reply.Kind == "result";
			if (reply.Kind != "error")
			{
				_input.Clear();    // an error keeps the text for fixing [KEEP]
			}
			if (reply.SettingsChanged)
			{
				SettingsTyped();
			}
			if (reply.Kind == "definition")
			{
				await RefreshStateAsync();
			}
		}
		finally
		{
			working.Stop();
			_input.ReadOnly = false;
			_busy = false;
			_input.SelectionStart = _input.TextLength;
			UpdateHint();    // the time now, or the hint for the text an error kept
		}
	}

	private async Task ChangeSettingAsync(string key, object value)
	{
		if (!_engineReady)
		{
			return;
		}
		JsonNode? node = value switch
		{
			bool flag => JsonValue.Create(key == "rpn" ? !((bool?)_session.Settings["rpn"] == true) : flag),
			int number => JsonValue.Create(number),
			_ => JsonValue.Create((string)value),
		};
		await _session.ChangeSettingsAsync(new JsonObject { [key] = node });
		ShowSettingChecks();
		await RefreshStateAsync();    // constants and values follow precision and base
		_graphSettings.NotifyChanged();    // the angle unit changes trig plots
		NotifyToolWindows();
	}

	// A `:` line in Input changed the settings (owner 2026-11-26): as a menu's change shows it
	private void SettingsTyped()
	{
		ShowSettingChecks();
		_graphSettings.NotifyChanged();
		NotifyToolWindows();
	}

	private void NotifyToolWindows()
	{
		if (_compoundWindow != null && !_compoundWindow.IsDisposed)
		{
			_compoundWindow.SettingsChanged();    // amounts follow precision, base and decimals
		}
	}

	// E9 display decimals: More/Fewer step from the current setting (DecimalSteps)
	private async Task StepDecimalsAsync(int delta)
	{
		await ChangeDecimalsAsync(DecimalSteps.Next((int?)_session.Settings["decimals"], delta));
	}

	private async Task ChangeDecimalsAsync(int? decimals)
	{
		if (!_engineReady)
		{
			return;
		}
		await _session.ChangeSettingsAsync(new JsonObject { ["decimals"] = decimals });
		ShowSettingChecks();
		await RefreshStateAsync();
		NotifyToolWindows();
	}

	// One History line goes; a result line also leaves `$n`, so later ones renumber
	private async Task DeleteHistoryEntryAsync(HistoryEntry entry)
	{
		if (!_engineReady)
		{
			return;
		}
		int n = _history.ResultNumber(entry);
		if (n > 0)
		{
			try
			{
				await _session.DeleteResultAsync(n);
			}
			catch (EngineException ex)
			{
				AddNotice("(entry not deleted)", ex.Message);
				return;
			}
		}
		_history.RemoveEntry(entry);
		if (entry.Id.Length > 0)
		{
			_deletedIds[entry.Id] = entry.Time;    // merged at close so the file and other windows drop it too
			_sessionEntries.RemoveAll(e => e.Id == entry.Id);
		}
		_lastWasResult = _history.Entries.Count > 0 && _history.Entries[^1].Kind == "result";
	}

	private async Task ClearHistoryAsync()
	{
		if (!_engineReady)
		{
			return;
		}
		_history.ClearEntries();
		_clearedAt = DateTime.UtcNow;    // merged at close so other windows' older entries go too
		await _session.ClearHistoryAsync();
	}

	private async Task InsertFunctionOrOperatorAsync(string name)
	{
		if (name == "mod")
		{
			await InsertFromMenuAsync(new JsonObject { ["kind"] = "operator", ["symbol"] = " mod " });
		}
		else if (name.Length == 1 && OperatorSymbols.Contains(name[0]))
		{
			await InsertFromMenuAsync(new JsonObject { ["kind"] = "operator", ["symbol"] = name });
		}
		else
		{
			if (!(_functionsFromKeypad && WrapSelection("fn:" + name)))    // the keypad's func key: around a selection
			{
				_input.SelectedText = name + "(";    // at the caret (owner 2026-11-19: not around the line)
			}
			_input.Focus();
		}
	}

	private async Task InsertFromMenuAsync(JsonObject arguments)
	{
		arguments["text"] = _input.Text;
		arguments["caret"] = _input.SelectionStart;
		var (text, caret) = await _session.MenuInsertAsync(arguments);
		_input.Text = text;
		_input.SelectionStart = caret;
		_input.Focus();
	}

	// The standard edit commands (a custom menu replaces the system one) plus Clear Input
	private ContextMenuStrip BuildInputMenu()
	{
		var menu = new ContextMenuStrip();
		var undo = new ToolStripMenuItem("&Undo", null, (_, _) => _input.Undo());
		var cut = new ToolStripMenuItem("Cu&t", null, (_, _) => _input.Cut());
		var copy = new ToolStripMenuItem("&Copy", null, (_, _) => _input.Copy());
		var paste = new ToolStripMenuItem("&Paste", null, (_, _) => _input.Paste());
		var delete = new ToolStripMenuItem("&Delete", null, (_, _) => _input.SelectedText = "");
		var selectAll = new ToolStripMenuItem("Select &All", null, (_, _) => _input.SelectAll());
		var clear = new ToolStripMenuItem("C&lear Input", null, (_, _) =>
		{
			_input.Clear();
			_input.Focus();
		});
		// the selection, else the whole line (owner 2026-12-03)
		var qr = QrWindow.MenuItem(() => _input.SelectionLength > 0 ? _input.SelectedText : _input.Text);
		menu.Items.AddRange(new ToolStripItem[]
		{
			undo, new ToolStripSeparator(), cut, copy, paste, delete, new ToolStripSeparator(),
			selectAll, clear, new ToolStripSeparator(), qr,
		});
		menu.Items.AddRange(QrWindow.FormItems(() => _input.SelectionLength > 0 ? _input.SelectedText : _input.Text));
		menu.Opening += (_, _) =>
		{
			bool editable = !_input.ReadOnly;
			bool selection = _input.SelectionLength > 0;
			undo.Enabled = editable && _input.CanUndo;
			cut.Enabled = editable && selection;
			copy.Enabled = selection;
			paste.Enabled = editable && Clipboard.ContainsText();
			delete.Enabled = editable && selection;
			selectAll.Enabled = _input.TextLength > 0;
			clear.Enabled = editable && _input.TextLength > 0;
		};
		return menu;
	}

	// Only results insert; errors and definitions have no value to use
	private void InsertResult(HistoryEntry entry)
	{
		if (entry.Kind != "result")
		{
			return;
		}
		InsertValue(entry.Text);
	}

	// A result text into the Input at the caret (History Shift+click, Graph trace)
	private void InsertValue(string value)
	{
		bool rpn = (bool?)_session.Settings["rpn"] == true;
		var (text, caret) = InputRules.InsertResult(_input.Text, _input.SelectionStart, _input.SelectionLength, value, rpn);
		_input.Text = text;
		_input.SelectionStart = caret;
		_input.Focus();
	}

	// A Help example clicked: its line replaces Input
	internal void PutInInput(string line)
	{
		if (WindowState == FormWindowState.Minimized)
		{
			WindowState = FormWindowState.Normal;
		}
		Activate();
		_input.Text = line;
		_input.SelectionStart = _input.TextLength;
		_input.Focus();
	}

	// A click on a line: its expression in Input, and Up/Down go on from there; a second
	// click on the highlighted line only takes the highlight off (owner 2026-11-16)
	private void RecallEntry(HistoryEntry entry)
	{
		if (entry.Kind == "notice")
		{
			return;
		}
		var lines = RecallLines();
		int position = lines.IndexOf(entry);
		if (_recall.Position >= 0 && _recall.Position == position)
		{
			_recall.Edited();    // Input keeps the line
			_history.SelectedIndex = -1;
		}
		else
		{
			ShowRecalled(_recall.Jump(position, _input.Text));
		}
		_input.Focus();
	}

	// The History lines Up/Down walk through: the same list InputRecall reads
	private List<HistoryEntry> RecallLines()
	{
		return _history.Entries.Where(entry => entry.Kind != "notice").ToList();
	}

	private bool _showingRecall;    // Input set by the walk, not typed

	// A recalled line (or the draft back) into Input; the walk's line is the highlighted one
	private void ShowRecalled(string? text)
	{
		if (text != null)
		{
			_showingRecall = true;
			_input.Text = text;
			_input.SelectionStart = _input.TextLength;
			_showingRecall = false;
		}
		int position = _recall.Position;
		var lines = RecallLines();
		_history.SelectedIndex = position >= 0 && position < lines.Count ? _history.Entries.ToList().IndexOf(lines[position]) : -1;
	}

	// Typing ends the walk: the text typed is the draft now
	private void InputEdited()
	{
		if (_showingRecall || _recall.Position < 0)
		{
			return;
		}
		_recall.Edited();
		_history.SelectedIndex = -1;
	}

	//==================================================================
	//  Keyboard and keypad
	//==================================================================
	private async void OnInputKeyDown(object? sender, KeyEventArgs e)
	{
		if (e.KeyCode == Keys.Enter)
		{
			e.SuppressKeyPress = true;    // no beep from a single-line TextBox
			await SubmitAsync();
		}
		else if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down)
		{
			e.Handled = true;
			string? text = e.KeyCode == Keys.Up ? _recall.Up(_input.Text) : _recall.Down();
			if (text != null)
			{
				ShowRecalled(text);
			}
		}
		else if (e.KeyCode == Keys.Escape && DropAutoAnswer())
		{
			e.SuppressKeyPress = true;
		}
		else if (e.KeyCode == Keys.Escape && _recall.Position >= 0)
		{
			e.SuppressKeyPress = true;    // Esc: the highlight goes, the draft comes back
			ShowRecalled(_recall.Cancel());
		}
	}

	private void OnInputKeyPress(object? sender, KeyPressEventArgs e)
	{
		if (TypeOperator(e.KeyChar))
		{
			e.Handled = true;
		}
	}

	// Applies the answer auto-insert rule; true when it handled the character
	private bool TypeOperator(char symbol)
	{
		bool rpn = (bool?)_session.Settings["rpn"] == true;
		string? replaced = InputRules.AutoAnswer(_input.Text, _lastWasResult, rpn, symbol);
		if (replaced == null)
		{
			return false;
		}
		_input.Text = replaced;
		_input.SelectionStart = _input.TextLength;
		_autoAnswer = true;
		UpdateHint();    // says Esc or C takes it away
		return true;
	}

	// `answer` was put in front by the auto-insert rule, and is still there (owner 2026-11-26)
	private bool _autoAnswer;

	// Esc or the keypad's C: the auto-inserted `answer` goes, the operator stays; false when there is none
	private bool DropAutoAnswer()
	{
		if (!_autoAnswer || InputRules.DropAutoAnswer(_input.Text) is not { } rest)
		{
			return false;
		}
		int caret = Math.Max(0, _input.SelectionStart - InputRules.AutoAnswerName.Length);
		_autoAnswer = false;
		_input.Text = rest;
		_input.SelectionStart = caret;
		return true;
	}

	//==================================================================
	//  Numeric keypad (owner 2026-11-16): each key edits Input as text
	//==================================================================
	private async Task OnKeypad(string id, Rectangle where)
	{
		_input.Focus();
		bool rpn = (bool?)_session.Settings["rpn"] == true;
		if (rpn && (id == "=" || (id.Length == 1 && "+-*/".Contains(id[0]))))
		{
			await OnRpnKeypad(id == "=" ? "Ent" : id);
			return;
		}
		switch (id)
		{
			case "=":
				await SubmitAsync();
				break;
			case "AC":
				_input.Clear();
				break;
			case "C":
				if (!DropAutoAnswer())
				{
					SetInput(KeypadRules.ClearEntry(_input.Text));
				}
				break;
			case "M+":
			case "M-":
				await MemoryAddAsync(id == "M-");
				break;
			case "MC":
				await EvaluateDefinitionAsync(InputRules.MemoryClear);
				break;
			case "MR":
				_input.SelectedText = InputRules.MemoryRecall;
				break;
			case "base":
				await NextBaseAsync();
				break;
			case "angle":
				await ChangeSettingAsync("angle", (string?)_session.Settings["angle"] == "deg" ? "rad" : "deg");
				break;
			case "func":
				ShowMenuAt(_functionsMenu, where);
				break;
			case "units":
				ShowMenuAt(_conversionsMenu, where);
				break;
			default:
				if (WrapSelection(id))
				{
					break;
				}
				if (id.StartsWith("fn:", StringComparison.Ordinal))
				{
					await InsertFunctionOrOperatorAsync(id[3..]);
					break;
				}
				string text = id.StartsWith("ins:", StringComparison.Ordinal) ? id[4..] : id;
				if (text.Length > 0 && OperatorSymbols.Contains(text[0]) && TypeOperator(text[0]))
				{
					_input.SelectedText = text[1..];    // after the answer the rule put in
					break;
				}
				_input.SelectedText = text;
				break;
		}
	}

	// A keypad key with text selected in Input goes around it (owner 2026-11-27: keypad clicks only, not typed keys)
	private bool WrapSelection(string id)
	{
		if ((bool?)_session.Settings["rpn"] == true)
		{
			return false;
		}
		var wrapped = WrapRules.Wrap(_input.Text, _input.SelectionStart, _input.SelectionLength, id);
		if (wrapped == null)
		{
			return false;
		}
		_input.Text = wrapped.Value.Text;
		_input.SelectionStart = wrapped.Value.Caret;
		_input.SelectionLength = 0;
		return true;
	}

	private void SetInput(string text)
	{
		_input.Text = text;
		_input.SelectionStart = _input.TextLength;
	}

	// dec -> hex -> oct -> bin -> dec; a line in Input is then worked out in the new base and kept
	private async Task NextBaseAsync()
	{
		string next = (string?)_session.Settings["base"] switch
		{
			"dec" => "hex",
			"hex" => "oct",
			"oct" => "bin",
			_ => "dec",
		};
		await ChangeSettingAsync("base", next);
		string line = _input.Text;
		if (line.Trim().Length > 0)
		{
			await SubmitAsync();
			SetInput(line);    // the line stays for the next base (owner 2026-11-16)
		}
	}

	// func / units: the Functions or Conversions menu, opened under the key
	private void ShowMenuAt(ToolStripMenuItem menu, Rectangle where)
	{
		var popup = new ContextMenuStrip();
		_functionsFromKeypad = menu == _functionsMenu;
		var items = menu.DropDownItems.Cast<ToolStripItem>().ToList();
		popup.Items.AddRange(items.ToArray());    // moved for now: an item has one owner
		popup.Closed += (_, _) => BeginInvoke(() =>
		{
			_functionsFromKeypad = false;
			menu.DropDownItems.AddRange(popup.Items.Cast<ToolStripItem>().ToArray());
			popup.Dispose();
		});
		popup.Show(new Point(where.Left, where.Bottom));
	}

	// RPN keypad: Ent separates numbers, an operator is appended and evaluates the line
	private async Task OnRpnKeypad(string label)
	{
		if (label == "Ent")
		{
			var (text, submit) = InputRules.RpnEnter(_input.Text);
			_input.Text = text;
			_input.SelectionStart = _input.TextLength;
			if (submit)
			{
				await SubmitAsync();
			}
			return;
		}
		_input.Text = InputRules.RpnOperator(_input.Text, label[0]);
		_input.SelectionStart = _input.TextLength;
		await SubmitAsync();
	}

	private async Task MemoryAddAsync(bool subtract)
	{
		bool rpn = (bool?)_session.Settings["rpn"] == true;
		string operandText = _input.Text;
		if (rpn && operandText.Trim().Length > 0)
		{
			// An RPN line cannot sit inside an infix definition: evaluate it first, then use answer
			await SubmitAsync();
			if (!_lastWasResult)
			{
				return;
			}
			operandText = "";
		}
		bool hasMemory = _state.Variables.Any(v => string.Equals(v.Name, "memory", StringComparison.OrdinalIgnoreCase));
		await EvaluateDefinitionAsync(InputRules.MemoryAdd(operandText, hasMemory, subtract));
	}

	// Runs a memory definition through History like any typed definition
	private async Task EvaluateDefinitionAsync(string definition)
	{
		string kept = _input.Text;
		_input.Text = definition;
		await SubmitAsync();
		if (_input.TextLength > 0 && _input.Text == definition)
		{
			_input.Text = kept;    // the definition failed; give the user's text back
		}
		else
		{
			_input.Clear();
		}
	}
}
