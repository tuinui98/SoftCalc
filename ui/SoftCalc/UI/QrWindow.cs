// QrWindow.cs - A QR code of a text, a History line or a result (owner 2026-12-03)
//
// Opened by `:qr` in Input and by Send via QR code... in the History, Input,
// Variables and Graph menus (MenuItem builds that item for each). History
// and Result put a History line's whole line or its result in (now a list, below); ◀ ▶ went to the
// older and newer results. The text can be typed in: the code follows it, and
// a bar shows its bytes against 300 (some scanners stop there) and 2953.
// Wi-Fi... makes a network's code; Copy image; Save as image writes a PNG or
// an SVG (owner 2026-12-08, round 1).
//
// Round 2 (owner 2026-12-08): Read takes the codes in a picture on the
// clipboard (a screen clip) or in a picture file, or one dropped on the
// window; Ctrl+V in the text box does it too when the clipboard holds a
// picture and no text. Several codes: a list at the top picks one. The
// info line says what the text holds (Logic/QrReader.cs Kind); a link gets
// Open link (never opened by itself), a network Copy password. To Input
// puts a one-line text in the main window's Input, not worked out.
//
// Layout (owner 2026-12-09): an Input group (a History line from a list, its
// expression and result or its result only; Wi-Fi, PromptPay, Open file,
// Clipboard: paste, or Windows' clipboard history) and an Output group (To
// Input, Copy image, Save as image, Convert to, Open link / Copy password,
// Add to definitions) on top; the code, with a column kept for mask and
// penalty settings; the info line, the bytes bar and the text below. No
// Close button: Esc or the title bar. Full screen (Ctrl+F, Ctrl+Shift+F) and
// Screen region (Ctrl+R, Ctrl+Shift+R):
// QrWindow.Tools.cs.

using System.Diagnostics;
using SoftCalc.Engine;
using SoftCalc.Logic;
using SoftCalc.Persistence;

namespace SoftCalc.UI;

internal sealed partial class QrWindow : Form
{
	private const int SaveScale = 10;    // pixels a module in a saved picture
	private const int MinScale = 4;    // fewer pixels a module on screen: hard for a camera
	// owner 2026-12-03: a tablet's own scanner read 300 bytes at most, a phone camera and LINE up to 2400
	private const int LargeBytes = 300;

	private readonly Func<IReadOnlyList<HistoryEntry>> _results;
	private readonly CodeView _view = new() { Dock = DockStyle.Fill };
	private readonly TextBox _text = new()
	{
		Dock = DockStyle.Fill, Multiline = true, ScrollBars = ScrollBars.Vertical, AcceptsReturn = true,
	};
	private readonly BytesBar _bar = new() { Dock = DockStyle.Bottom, Height = 8 };
	private readonly System.Windows.Forms.Timer _typed = new() { Interval = 200 };    // redraw after typing stops
	private readonly Label _info = new() { Dock = DockStyle.Bottom, Height = 36, TextAlign = ContentAlignment.MiddleLeft };
	// owner 2026-12-09: History and Result became a list of History lines and what of a line to send
	private readonly ComboBox _lines = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 230, MaxDropDownItems = 20 };
	private readonly ComboBox _part = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 110, Items = { "Line", "Line = result", "Result" } };
	private readonly Button _save = new() { Text = "&Save as image...", AutoSize = true };
	private readonly Button _copy = new() { Text = "&Copy image", AutoSize = true };
	private readonly Button _print = new() { Text = "&Print...", AutoSize = true };
	private readonly Button _full = new() { Text = "Full scr&een", AutoSize = true };
	private readonly Button _act = new() { AutoSize = true, Visible = false };    // Open link, Copy password
	private readonly Button _toInput = new() { Text = "To &Input", AutoSize = true };
	private readonly Button _addDefs = new() { Text = "&Add to definitions", AutoSize = true, Visible = false };
	// owner 2026-12-17: the form a text came from, filled in (Logic/QrFields.cs); no letter left for a mnemonic
	private readonly Button _edit = new() { Text = "Edit...", AutoSize = true, Visible = false };
	private readonly ComboBox _found = new() { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList, Visible = false };
	private QrFound? _kind;    // what the text holds
	private string? _readFrom;    // where the shown text was read from, or null when it was not read
	// a QR code read from a picture, drawn as read until its text or a code setting changes (owner 2026-12-21)
	private QrAsRead? _asRead;
	private string? _asReadText;
	private int _readDiff;    // modules SoftCalc's own differs in at the read settings; -1 another size
	private bool _setting;    // the text set by the window, not typed
	private string? _error;    // why there is no code
	private string? _note;    // what was done to a barcode's text (a check digit added)
	private HistoryEntry? _entry;    // the History line shown, or null for a text
	// owner 2026-12-14: the Code column, level, mask, the masks' penalties and their weights
	private readonly QrPrefs _prefs;
	private readonly ComboBox _level = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill,
		Items = { "Auto (M, else L)", "L  7%", "M 15%", "Q 25%", "H 30%" } };
	private readonly ComboBox _mask = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill,
		Items = { "Auto", "0", "1", "2", "3", "4", "5", "6", "7" } };
	private readonly ComboBox _version = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
	private readonly ListView _scores = new()
	{
		Dock = DockStyle.Top, View = View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false,
		HeaderStyle = ColumnHeaderStyle.Nonclickable, Height = 190,
	};
	private readonly NumericUpDown[] _weights = Enumerable.Range(0, 4)
		.Select(_ => new NumericUpDown { Minimum = 0, Maximum = 999, Width = 52 }).ToArray();
	private readonly Label _maskNote = new() { Dock = DockStyle.Top, AutoSize = false, Height = 34, ForeColor = SystemColors.GrayText };
	// round B (owner 2026-12-16): QR, 1D or 2D; a barcode's kind, its height or shape
	private readonly RadioButton _isQr = new() { Text = "&QR", AutoSize = true };
	private readonly RadioButton _is1D = new() { Text = "&1D barcode", AutoSize = true };
	private readonly RadioButton _is2D = new() { Text = "&2D", AutoSize = true };
	private readonly ComboBox _kindBox = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
	private readonly NumericUpDown _height = new() { Minimum = 5, Maximum = 300, Width = 56 };
	private readonly Label _heightUnit = new() { AutoSize = true, Margin = new Padding(0, 7, 0, 0) };
	private readonly ComboBox _shape = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill,
		Items = { "Square", "Rectangle" } };
	private readonly Label _levelLabel = new() { Text = "&Level", AutoSize = true, Anchor = AnchorStyles.Left };
	private readonly Label _versionLabel = new() { Text = "&Version", AutoSize = true, Anchor = AnchorStyles.Left };
	private readonly Label _maskLabel = new() { Text = "&Mask", AutoSize = true, Anchor = AnchorStyles.Left };
	private readonly Label _heightLabel = new() { Text = "&Height", AutoSize = true, Anchor = AnchorStyles.Left };
	private readonly Label _shapeLabel = new() { Text = "S&hape", AutoSize = true, Anchor = AnchorStyles.Left };
	private readonly FlowLayoutPanel _heightRow = new() { AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0) };
	private Control? _weightsRow;
	private string? _drawn;    // the text of the code shown: a new text puts the mask back to Auto
	private QrMade? _made;
	private bool _showing;    // the column filled by the window, not changed by the user

	public QrWindow(Func<IReadOnlyList<HistoryEntry>> results, QrPrefs prefs)
	{
		_results = results;
		_prefs = prefs;
		Text = "QR & Barcode";    // owner 2026-12-16: barcodes are read too
		ShowInTaskbar = false;
		StartPosition = FormStartPosition.CenterParent;
		MinimizeBox = false;
		ClientSize = new Size(940, 600);
		MinimumSize = new Size(800, 540);
		KeyPreview = true;
		KeyDown += (_, e) =>
		{
			if (e.KeyCode == Keys.Escape && !_lines.DroppedDown && !_part.DroppedDown)
			{
				Close();
			}
			else if (e.KeyData is (Keys.Control | Keys.F) or (Keys.Control | Keys.Shift | Keys.F))    // owner 2026-12-16: no free F11; Ctrl+F back to a search if one comes
			{
				e.Handled = e.SuppressKeyPress = true;
				FullScreen();
			}
			else if (e.KeyData is (Keys.Control | Keys.R) or (Keys.Control | Keys.Shift | Keys.R))
			{
				e.Handled = e.SuppressKeyPress = true;
				ReadScreen();
			}
		};
		_part.SelectedIndex = (int)LinePart.Result;
		//==================================================================
		//  BLOCK 1 — Input : History lines, link, Wi-Fi, PromptPay, file, clipboard, Make
		//==================================================================
		// owner 2026-12-15: link, Wi-Fi, PromptPay, file and clipboard in view, the other kinds under Make
		var link = new Button { Text = "Lin&k...", AutoSize = true };
		var wifi = new Button { Text = "&Wi-Fi...", AutoSize = true };
		var promptPay = new Button { Text = "Prompt&Pay...", AutoSize = true };
		var openFile = new Button { Text = "&Open file...", AutoSize = true };
		var clip = new Button { Text = "&Clipboard ▾", AutoSize = true };
		var region = new Button { Text = "Screen re&gion...", AutoSize = true };    // owner 2026-12-16
		region.Click += (_, _) => ReadScreen();
		var clipMenu = new ContextMenuStrip();
		clipMenu.Items.Add("&Paste: a text, or a picture to read", null, (_, _) => PasteClipboard());
		clipMenu.Items.Add("Clipboard &history... (Win+V)", null, (_, _) => ClipboardHistory());
		clip.Click += (_, _) => clipMenu.Show(clip, new Point(0, clip.Height));
		var make = new Button { Text = "&Make ▾", AutoSize = true };
		var makeMenu = new ContextMenuStrip();
		foreach (var maker in QrMakeDialog.Makers)
		{
			makeMenu.Items.Add(maker.Menu, null, (_, _) => MakeCode(maker));
		}
		make.Click += (_, _) => makeMenu.Show(make, new Point(0, make.Height));
		link.Click += (_, _) => MakeCode(QrMakeDialog.Link);
		_lines.DropDown += (_, _) => FillLines();
		_lines.SelectedIndexChanged += (_, _) =>
		{
			if (!_setting && _lines.SelectedItem is LineItem item)
			{
				ShowEntry(item.Entry, (LinePart)_part.SelectedIndex);
			}
		};
		_part.SelectedIndexChanged += (_, _) =>
		{
			if (!_setting && _entry != null)
			{
				ShowEntry(_entry, (LinePart)_part.SelectedIndex);
			}
		};
		promptPay.Click += (_, _) =>
		{
			if (PromptPayDialog.Ask(this, Amount()) is { } code)
			{
				ShowText(code);
			}
		};
		wifi.Click += (_, _) => MakeWifi();
		openFile.Click += (_, _) => ReadFile();
		var linesRow = Row(new Label { Text = "&History:", AutoSize = true, Anchor = AnchorStyles.Left }, _lines, _part);
		var input = Group("Input", linesRow, Row(link, wifi, promptPay, openFile, clip, region, make));
		// end BLOCK 1

		//==================================================================
		//  BLOCK 2 — Output : the code to Input, as a picture, for other programs
		//==================================================================
		_save.Click += (_, _) => SaveImage();
		_copy.Click += (_, _) => CopyImage();
		_full.Click += (_, _) => FullScreen();
		// the text written for another program, in place (owner 2026-12-08)
		var form = new Button { Text = "Con&vert to ▾", AutoSize = true };
		var formMenu = new ContextMenuStrip();
		foreach (var (key, label) in Forms)
		{
			formMenu.Items.Add(label, null, async (_, _) =>
			{
				if (await WriteAsync(key, _text.Text, false) is { } written)
				{
					ShowText(written);
				}
			});
		}
		form.Click += (_, _) => formMenu.Show(form, new Point(0, form.Height));
		_act.Click += (_, _) => Act();
		_edit.Click += (_, _) => EditCode();
		_toInput.Click += (_, _) =>
		{
			if (OneLine() is { } line)
			{
				ToInput?.Invoke(line);
			}
		};
		_addDefs.Click += async (_, _) =>
		{
			if (AddDefinitions != null && Definitions(_text.Text) is { } lines)
			{
				_addDefs.Enabled = false;
				try
				{
					_info.Text = await AddDefinitions(lines);
				}
				finally
				{
					_addDefs.Enabled = true;
				}
			}
		};
		_print.Click += (_, _) =>
		{
			if (_drawn is { Length: > 0 } text && _view.Code != null)
			{
				using var dialog = new QrPrintDialog(text, Options(), _prefs.Style.Copy(), _logo, _view.Caption, _prefs);
				dialog.ShowDialog(this);
			}
		};
		var output = Group("Output", Row(_toInput, _copy, _save, _print, _full), Row(form, _act, _edit, _addDefs));
		// end BLOCK 2

		//==================================================================
		//  BLOCK 3 — Text : typed, pasted, read from a picture
		//==================================================================
		_text.TextChanged += (_, _) =>
		{
			if (_setting)
			{
				return;
			}
			_entry = null;    // typed: no longer a History line
			_readFrom = null;
			_asRead = null;
			_found.Visible = false;
			SelectLine(null);
			_bar.Bytes = System.Text.Encoding.UTF8.GetByteCount(_text.Text);
			_typed.Stop();
			_typed.Start();
		};
		_typed.Tick += (_, _) =>
		{
			_typed.Stop();
			Draw(_text.Text.ReplaceLineEndings("\n"), keepText: true);
		};
		FormClosed += (_, _) => _typed.Dispose();
		_found.SelectedIndexChanged += (_, _) =>
		{
			if (!_setting && _found.SelectedItem is FoundItem item)
			{
				ShowRead(item.Found);
			}
		};
		_text.KeyDown += (_, e) =>
		{
			// Ctrl+V with a picture and no text on the clipboard: read its codes
			if (e.KeyData == (Keys.Control | Keys.V) && !Clipboard.ContainsText() && Clipboard.ContainsImage())
			{
				e.SuppressKeyPress = true;
				ReadClipboard();
			}
		};
		AllowDrop = true;
		DragEnter += (_, e) => e.Effect = e.Data != null && (e.Data.GetDataPresent(DataFormats.FileDrop)
			|| e.Data.GetDataPresent(DataFormats.Bitmap)) ? DragDropEffects.Copy : DragDropEffects.None;
		DragDrop += (_, e) => ReadDropped(e.Data);
		// end BLOCK 3

		//==================================================================
		//  BLOCK 4 — Layout : groups on top, the code and a settings column, the text below
		//==================================================================
		var tips = new ToolTip();
		tips.SetToolTip(_lines, "A History line; the list beside it picks the line, the line and its result, or the result only");
		tips.SetToolTip(clip, "Paste the clipboard's text, or read the QR codes in its picture (a screen clip, Win+Shift+S);"
			+ " or pick from Windows' clipboard history");
		tips.SetToolTip(openFile, "Read the QR codes in a picture file; a picture dropped here is read too");
		tips.SetToolTip(form, "Write the text for another program: Wolfram, MATLAB, Python, LaTeX");
		tips.SetToolTip(_toInput, "Put the text in the main window's Input (one line)");
		tips.SetToolTip(wifi, "A code that joins a phone to a Wi-Fi network");
		tips.SetToolTip(link, "A code that opens a web page");
		tips.SetToolTip(make, "A code a phone acts on: call, text, e-mail, a contact to save, an event, a place on a map");
		tips.SetToolTip(promptPay, "A code to receive money by PromptPay; the amount from the result shown");
		tips.SetToolTip(_copy, "The code as a picture, to paste in a chat or a document");
		tips.SetToolTip(_print, "Copies of the code on paper, each the same or each with another mask");
		tips.SetToolTip(_bar, $"Bytes: past {LargeBytes} some scanners cannot read the code; {QrCode.MaxBytes} at most");
		var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, Padding = new Padding(4, 4, 4, 0) };
		top.Controls.AddRange(new Control[] { input, output });
		var settings = SettingsTabs();
		var middle = new Panel { Dock = DockStyle.Fill, Padding = new Padding(4) };
		middle.Controls.Add(_view);
		middle.Controls.Add(_found);
		middle.Controls.Add(settings);
		Controls.Add(middle);
		Controls.Add(top);
		Controls.Add(_info);
		Controls.Add(_bar);
		// owner 2026-12-09: a Clear button beside the text
		var clear = new Button { Text = "C&lear", Dock = DockStyle.Right, Width = 64 };
		clear.Click += (_, _) =>
		{
			ShowText("");
			_text.Focus();
		};
		var textRow = new Panel { Dock = DockStyle.Bottom, Height = 54 };
		textRow.Controls.Add(_text);
		textRow.Controls.Add(clear);
		Controls.Add(textRow);
		_view.Resize += (_, _) => ShowInfo();
		WindowMemory.Remember(this, "qr");    // owner 2026-12-03: its size and place kept
		// end BLOCK 4
	}

	/// <summary>The Wi-Fi form (the button, and `:qr wifi` alone); its code shown.</summary>
	public void MakeWifi()
	{
		if (WifiDialog.Ask(this) is { } network)
		{
			ShowText(network);
		}
	}

	// The text's own form, filled in from it; Make puts the new text in its place (owner 2026-12-17)
	private void EditCode()
	{
		if (QrFields.Read(_text.Text) is not { } edit)
		{
			return;
		}
		string? text = edit.Form switch
		{
			"wifi" => WifiDialog.Ask(this, edit),
			"promptpay" => PromptPayDialog.Ask(this, null, edit),
			"link" => QrMakeDialog.Ask(this, QrMakeDialog.Link, edit),
			_ => QrMakeDialog.Makers.FirstOrDefault(maker => maker.Key == edit.Form) is { } maker ? QrMakeDialog.Ask(this, maker, edit) : null,
		};
		if (text != null)
		{
			ShowText(text);
		}
	}

	private void MakeCode(QrMaker maker)
	{
		if (QrMakeDialog.Ask(this, maker) is { } text)
		{
			ShowText(text);
		}
	}

	/// <summary>Opens the window with a text: set by the main window (one a process).</summary>
	public static Action<string>? Send { get; set; }

	/// <summary>The "Send via QR code..." item for a menu: text gives what to send (null: nothing, the item is
	/// off); send, else Send, takes it.</summary>
	/// <summary>Other programs' forms (export_forms.py, owner 2026-12-08): the engine's key and the menu text.</summary>
	internal static readonly (string Key, string Label)[] Forms =
	{
		("wolfram", "&Wolfram Language"), ("wa", "Wolfram|&Alpha link"), ("matlab", "&MATLAB / Octave"),
		("python", "&Python (NumPy)"), ("latex", "&LaTeX"),
		("excel", "&Excel / Sheets (cells A1, B1...)"), ("lambda", "Excel / Sheets (LAMBDA)"),
		("geogebra", "&GeoGebra"), ("desmos", "&Desmos"), ("google", "G&oogle link (a graph)"),
		("unicode", "&Unicode text (x² + sin(x))"), ("word", "Wo&rd equation (UnicodeMath)"),
		("js", "&JavaScript"),
	};

	/// <summary>Writes a name or formula in a form (form, text, graph): set by the main window.</summary>
	public static Func<string, string, bool, Task<string>>? Export { get; set; }

	/// <summary>"Copy as" and "QR code as" submenus for a menu: text gives the name or formula (null: nothing,
	/// they are off); graph: it is from the Graph's list, where a text without '=' is y = text.</summary>
	public static ToolStripItem[] FormItems(Func<string?> text, bool graph = false)
	{
		var copy = new ToolStripMenuItem("Cop&y as");
		var send = new ToolStripMenuItem("QR code &as");
		foreach (var (key, label) in Forms)
		{
			copy.DropDownItems.Add(label, null, async (_, _) =>
			{
				if (await WriteAsync(key, text(), graph) is { } written)
				{
					Clipboard.SetText(written);
				}
			});
			send.DropDownItems.Add(label, null, async (_, _) =>
			{
				if (await WriteAsync(key, text(), graph) is { } written)
				{
					Send?.Invoke(written);
				}
			});
		}
		foreach (var item in new[] { copy, send })
		{
			item.OwnerChanged += (_, _) =>
			{
				if (item.Owner is ToolStripDropDown menu)
				{
					menu.Opening += (_, _) => item.Enabled = Export != null && text() is { Length: > 0 };
				}
			};
		}
		return new ToolStripItem[] { copy, send };
	}

	/// <summary>The text in a form, or null after saying why it cannot be written.</summary>
	private static async Task<string?> WriteAsync(string form, string? text, bool graph)
	{
		if (Export == null || text is not { Length: > 0 })
		{
			return null;
		}
		try
		{
			return await Export(form, text.Trim(), graph);
		}
		catch (EngineException ex)
		{
			MessageBox.Show(ex.Message, "SoftCalc", MessageBoxButtons.OK, MessageBoxIcon.Information);
			return null;
		}
	}

	public static ToolStripMenuItem MenuItem(Func<string?> text, Action<string>? send = null)
	{
		var item = new ToolStripMenuItem("Send via &QR code...");
		item.Click += (_, _) =>
		{
			if (text() is { Length: > 0 } shown)
			{
				(send ?? Send)?.Invoke(shown);
			}
		};
		item.OwnerChanged += (_, _) =>
		{
			if (item.Owner is ToolStripDropDown menu)
			{
				menu.Opening += (_, _) => item.Enabled = text() is { Length: > 0 };
			}
		};
		return item;
	}

	/// <summary>Adds definitions (and [Graph] equations) read from a code, giving what happened: set by the main
	/// window.</summary>
	public static Func<string, Task<string>>? AddDefinitions { get; set; }

	/// <summary>The text when it is definitions as `:qr defs` sends them: each line `name=...` or `f(x)=...`,
	/// a [Graph] line and equations after it; else null.</summary>
	internal static string? Definitions(string text)
	{
		string crlf = text.ReplaceLineEndings("\r\n");
		var (definitions, graph) = SoftCalc.Persistence.PcfFile.SplitGraph(crlf);
		var lines = definitions.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
		return (lines.Count > 0 || graph.Count > 0) && lines.All(l => DefinitionLine.IsMatch(l)) ? crlf : null;
	}

	private static readonly System.Text.RegularExpressions.Regex DefinitionLine =
		new(@"^[A-Za-z_]\w*\s*(\([^()]*\))?\s*=(?!=)");

	/// <summary>Puts a line in the main window's Input: set by the main window.</summary>
	public static Action<string>? ToInput { get; set; }

	/// <summary>A History line as the whole line gives it: the line as typed, then its result.</summary>
	public static string LineOf(HistoryEntry entry) => entry.Input.StartsWith(':') ? entry.DisplayInput : entry.Input;

	internal string TextShown => _text.Text;

	internal string? LinePicked => (_lines.SelectedItem as LineItem)?.ToString();

	public void ShowText(string text)
	{
		_entry = null;
		SelectLine(null);
		_readFrom = null;
		_found.Visible = false;
		Draw(text);
	}

	/// <summary>What of a History line goes in the code (owner 2026-12-09): the order of the list.</summary>
	public enum LinePart
	{
		Line,
		Whole,
		Result,
	}

	public void ShowEntry(HistoryEntry? entry, LinePart part)
	{
		_readFrom = null;
		_found.Visible = false;
		if (entry == null)
		{
			Draw("");
			return;
		}
		_entry = entry;
		_setting = true;
		_part.SelectedIndex = (int)part;
		_setting = false;
		SelectLine(entry);
		Draw(part switch
		{
			LinePart.Line => LineOf(entry),
			LinePart.Whole => $"{LineOf(entry)} = {entry.Text}",
			_ => entry.Text,
		});
	}

	private List<HistoryEntry> Results() => _results().Where(e => e.Kind == "result").ToList();

	// The History lines, newest first; the one shown stays picked
	private void FillLines()
	{
		_setting = true;
		_lines.BeginUpdate();
		_lines.Items.Clear();
		foreach (var entry in Enumerable.Reverse(Results()))
		{
			_lines.Items.Add(new LineItem(entry));
		}
		_lines.EndUpdate();
		_setting = false;
		SelectLine(_entry);
	}

	private void SelectLine(HistoryEntry? entry)
	{
		_setting = true;
		if (entry != null && !_lines.Items.Cast<LineItem>().Any(item => item.Entry == entry))
		{
			_lines.Items.Insert(0, new LineItem(entry));
		}
		_lines.SelectedItem = _lines.Items.Cast<LineItem>().FirstOrDefault(item => item.Entry == entry);
		if (entry == null)
		{
			_lines.SelectedIndex = -1;
		}
		_setting = false;
	}

	private sealed class LineItem(HistoryEntry entry)
	{
		public HistoryEntry Entry { get; } = entry;

		public override string ToString()
		{
			string text = $"{LineOf(Entry)} = {Entry.Text}".ReplaceLineEndings(" ");
			return text.Length > 90 ? text[..89] + "…" : text;
		}
	}

	private static FlowLayoutPanel Row(params Control[] controls)
	{
		var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
		row.Controls.AddRange(controls);
		return row;
	}

	private static GroupBox Group(string title, params Control[] rows)
	{
		var stack = new FlowLayoutPanel
		{
			Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false,
		};
		stack.Controls.AddRange(rows);
		var group = new GroupBox { Text = title, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(6, 4, 6, 4) };
		group.Controls.Add(stack);
		return group;
	}

	// The clipboard's text as a code, or the QR codes in its picture
	private void PasteClipboard()
	{
		if (Clipboard.ContainsText() && Clipboard.GetText() is { Length: > 0 } text)
		{
			ShowText(text);
		}
		else
		{
			ReadClipboard();
		}
	}

	// Windows' clipboard history (Win+V) over the text box, all of it picked: a text picked replaces it, a
	// picture comes as Ctrl+V and is read (owner 2026-12-09)
	private void ClipboardHistory()
	{
		_text.Focus();
		_text.SelectAll();
		const byte win = 0x5B, v = 0x56;
		const uint up = 0x0002;
		KeyEvent(win, 0, 0, UIntPtr.Zero);
		KeyEvent(v, 0, 0, UIntPtr.Zero);
		KeyEvent(v, 0, up, UIntPtr.Zero);
		KeyEvent(win, 0, up, UIntPtr.Zero);
	}

	[System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "keybd_event")]
	private static extern void KeyEvent(byte key, byte scan, uint flags, UIntPtr extra);

	//==================================================================
	//  The Code column (owner 2026-12-14): level, mask, the eight masks' penalties, their weights
	//==================================================================
	private GroupBox CodeColumn()
	{
		var tips = new ToolTip();
		var group = new GroupBox { Text = "Code", Dock = DockStyle.Right, Width = 330, Padding = new Padding(8, 4, 8, 4) };
		_level.SelectedIndex = _prefs.Level switch { "L" => 1, "M" => 2, "Q" => 3, "H" => 4, _ => 0 };
		_mask.SelectedIndex = 0;
		_version.Items.Add("Auto (the smallest)");
		for (int v = 1; v <= 40; v++)
		{
			int side = 17 + 4 * v;
			_version.Items.Add($"{v}  ({side} x {side})");
		}
		_version.SelectedIndex = 0;
		for (int i = 0; i < 4; i++)
		{
			_weights[i].Value = _prefs.Weights[i];
		}
		foreach (var (title, width) in new[] { ("Mask", 48), ("Dark %", 50), ("N1", 38), ("N2", 38), ("N3", 38), ("N4", 36), ("Total", 54) })
		{
			_scores.Columns.Add(title, width, title == "Mask" ? HorizontalAlignment.Left : HorizontalAlignment.Right);
		}
		var choices = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2 };
		choices.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		choices.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
		var types = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0), WrapContents = false };
		types.Controls.AddRange(new Control[] { _isQr, _is1D, _is2D });
		choices.Controls.Add(new Label { Text = "Type", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
		choices.Controls.Add(types, 1, 0);
		choices.Controls.Add(_levelLabel, 0, 1);
		var levelCell = new Panel { Dock = DockStyle.Fill, Height = _level.Height + 6, Margin = new Padding(3) };
		_kindBox.Dock = DockStyle.Fill;
		levelCell.Controls.Add(_level);
		levelCell.Controls.Add(_kindBox);
		choices.Controls.Add(levelCell, 1, 1);
		choices.Controls.Add(_versionLabel, 0, 2);
		choices.Controls.Add(_version, 1, 2);
		choices.Controls.Add(_maskLabel, 0, 3);
		choices.Controls.Add(_mask, 1, 3);
		_heightRow.Controls.AddRange(new Control[] { _height, _heightUnit });
		choices.Controls.Add(_heightLabel, 0, 4);
		choices.Controls.Add(_heightRow, 1, 4);
		choices.Controls.Add(_shapeLabel, 0, 5);
		choices.Controls.Add(_shape, 1, 5);
		var weights = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true };
		weights.Controls.Add(new Label { Text = "Penalty weights", AutoSize = true, Margin = new Padding(0, 6, 4, 0) });
		for (int i = 0; i < 4; i++)
		{
			weights.Controls.Add(new Label { Text = $"N{i + 1}", AutoSize = true, Margin = new Padding(0, 6, 0, 0) });
			weights.Controls.Add(_weights[i]);
		}
		var standard = new Button { Text = "S&tandard", AutoSize = true };
		weights.Controls.Add(standard);
		tips.SetToolTip(_isQr, "A QR code: level, version and mask");
		tips.SetToolTip(_is1D, "A barcode of bars: EAN, UPC, Code 128, Code 39...");
		tips.SetToolTip(_is2D, "Data Matrix, PDF417 or Aztec; Thai goes in as UTF-8");
		tips.SetToolTip(_kindBox, "The barcode's kind; the text is checked for it");
		tips.SetToolTip(_height, "A 1D code: the bars' height, a share of the code's width. PDF417: each row's height in modules");
		tips.SetToolTip(_shape, "A Data Matrix square, or a rectangle (for a short text)");
		tips.SetToolTip(_level, "How much of the code can be lost and still read; a higher level makes a larger code");
		tips.SetToolTip(_mask, "The pattern laid over the data; every mask reads, the size stays. Auto: the lowest penalty");
		tips.SetToolTip(_version, "The size in modules; a larger version holds more and leaves the rest as padding. It stays for the next text");
		tips.SetToolTip(_scores, "N1 runs of 5 or more, N2 2x2 blocks, N3 finder-like runs, N4 dark away from 50%. Click a row to use that mask");
		tips.SetToolTip(standard, "The standard's weights: 3, 3, 40, 10");
		for (int i = 0; i < 4; i++)
		{
			tips.SetToolTip(_weights[i], "How much this rule counts in the total (standard " + QrOptions.StandardWeights[i] + "); Auto picks by the total");
		}
		// Dock Top stacks the last added first
		group.Controls.Add(_maskNote);
		group.Controls.Add(weights);
		group.Controls.Add(_scores);
		group.Controls.Add(choices);
		_weightsRow = weights;
		//==================================================================
		//  Round B : the type, the barcode's kind, its height or shape
		//==================================================================
		(_prefs.Group switch { "1d" => _is1D, "2d" => _is2D, _ => _isQr }).Checked = true;
		_shape.SelectedIndex = _prefs.Rectangle ? 1 : 0;
		ShowType();
		foreach (var radio in new[] { _isQr, _is1D, _is2D })
		{
			radio.CheckedChanged += (_, _) =>
			{
				if (!radio.Checked || _showing)
				{
					return;
				}
				_prefs.Group = _is1D.Checked ? "1d" : _is2D.Checked ? "2d" : "qr";
				_asRead = null;
				ShowType();
				Redraw();
			};
		}
		_kindBox.SelectedIndexChanged += (_, _) =>
		{
			if (_showing || _kindBox.SelectedItem is not KindItem item)
			{
				return;
			}
			if (_is2D.Checked)
			{
				_prefs.Kind2D = item.Kind.Format;
			}
			else
			{
				_prefs.Kind1D = item.Kind.Format;
			}
			ShowType();
			Redraw();
		};
		_height.ValueChanged += (_, _) =>
		{
			if (_showing)
			{
				return;
			}
			if (_is2D.Checked)
			{
				_prefs.RowHeight = (int)_height.Value;
			}
			else
			{
				_prefs.BarHeight = (int)_height.Value;
			}
			Redraw();
		};
		_shape.SelectedIndexChanged += (_, _) =>
		{
			_prefs.Rectangle = _shape.SelectedIndex == 1;
			Redraw();
		};
		_level.SelectedIndexChanged += (_, _) =>
		{
			_prefs.Level = _level.SelectedIndex switch { 1 => "L", 2 => "M", 3 => "Q", 4 => "H", _ => "auto" };
			if (!_showing)
			{
				_asRead = null;    // Draw sets the mask back to Auto for a new text
			}
			Redraw();
		};
		_mask.SelectedIndexChanged += (_, _) =>
		{
			if (!_showing)
			{
				_asRead = null;    // Draw sets the mask back to Auto for a new text
			}
			Redraw();
		};
		_version.SelectedIndexChanged += (_, _) =>
		{
			if (!_showing)
			{
				_asRead = null;    // Draw sets the mask back to Auto for a new text
			}
			Redraw();
		};
		Shown += (_, _) => FitScores();
		_scores.ItemSelectionChanged += (_, e) =>
		{
			if (!_showing && e.IsSelected && e.Item?.Tag is int mask)
			{
				_mask.SelectedIndex = mask + 1;
			}
		};
		foreach (var box in _weights)
		{
			box.ValueChanged += (_, _) =>
			{
				for (int i = 0; i < 4; i++)
				{
					_prefs.Weights[i] = (int)_weights[i].Value;
				}
				Redraw();
			};
		}
		standard.Click += (_, _) =>
		{
			_showing = true;
			for (int i = 0; i < 4; i++)
			{
				_weights[i].Value = QrOptions.StandardWeights[i];
				_prefs.Weights[i] = QrOptions.StandardWeights[i];
			}
			_showing = false;
			Redraw();
		};
		return group;
	}

	private QrOptions Options() => new(
		_level.SelectedIndex switch { 1 => 'L', 2 => 'M', 3 => 'Q', 4 => 'H', _ => _logo != null ? 'H' : null },
		_mask.SelectedIndex > 0 ? _mask.SelectedIndex - 1 : null,
		(int[])_prefs.Weights.Clone(),
		_version.SelectedIndex > 0 ? _version.SelectedIndex : null)
	{
		Format = Format(), BarHeight = _prefs.BarHeight, RowHeight = _prefs.RowHeight, Rectangle = _prefs.Rectangle,
		Turned = _prefs.Style.Turned,
	};

	// The format the type and kind say
	private string Format() => _is1D.Checked ? _prefs.Kind1D : _is2D.Checked ? _prefs.Kind2D : Barcode.Qr;

	private sealed record KindItem(BarcodeKind Kind)
	{
		public override string ToString() => Kind.Name;
	}

	// The rows the type uses, the others hidden (owner 2026-12-16): QR level, version, mask and its table; a
	// barcode its kind, a 1D or PDF417 height, a Data Matrix shape
	private void ShowType()
	{
		_showing = true;
		bool qr = _isQr.Checked, two = _is2D.Checked;
		if (!qr)
		{
			string format = two ? _prefs.Kind2D : _prefs.Kind1D;
			var kinds = Barcode.Kinds.Where(kind => kind.Is2D == two).ToArray();
			if (_kindBox.Items.Count != kinds.Length || _kindBox.Items[0] is not KindItem first || first.Kind.Is2D != two)
			{
				_kindBox.Items.Clear();
				_kindBox.Items.AddRange(kinds.Select(kind => (object)new KindItem(kind)).ToArray());
			}
			int at = Array.FindIndex(kinds, kind => kind.Format == format);
			if (at < 0)    // a kind the settings had wrong
			{
				at = 0;
				if (two)
				{
					_prefs.Kind2D = kinds[0].Format;
				}
				else
				{
					_prefs.Kind1D = kinds[0].Format;
				}
			}
			_kindBox.SelectedIndex = at;
		}
		string chosen = Format();
		_levelLabel.Text = qr ? "&Level" : "&Kind";
		_level.Visible = qr;
		_kindBox.Visible = !qr;
		_versionLabel.Visible = _version.Visible = qr;
		_maskLabel.Visible = _mask.Visible = qr;
		_scores.Visible = qr;
		_maskNote.Visible = qr;
		if (_weightsRow != null)
		{
			_weightsRow.Visible = qr;
		}
		bool height = !qr && (!two || chosen == "PDF_417");
		_heightLabel.Visible = _heightRow.Visible = height;
		if (height)
		{
			bool rows = chosen == "PDF_417";
			_height.Minimum = rows ? 1 : 5;
			_height.Maximum = rows ? 10 : 300;
			_height.Value = Math.Clamp(rows ? _prefs.RowHeight : _prefs.BarHeight, (int)_height.Minimum, (int)_height.Maximum);
			_heightUnit.Text = rows ? "modules a row" : "% of the width";
		}
		_shapeLabel.Visible = _shape.Visible = chosen == "DATA_MATRIX";
		_showing = false;
		ShowStyleFor(qr);
	}

	// The table tall enough for all eight masks without a scroll bar (owner 2026-12-15)
	private void FitScores()
	{
		if (!_scores.IsHandleCreated || _scores.Items.Count == 0)
		{
			return;
		}
		var row = _scores.GetItemRect(0);
		int frame = _scores.Height - _scores.ClientSize.Height;
		_scores.Height = row.Top + 8 * row.Height + frame + 2;
	}

	// The same text again with the column's choices
	private void Redraw()
	{
		if (_showing || _drawn == null)
		{
			return;
		}
		Draw(_drawn, keepText: true);
	}

	private void ShowScores()
	{
		_showing = true;
		_scores.BeginUpdate();
		_scores.Items.Clear();
		var made = _made;
		if (made?.Code is { IsQr: true } code)    // a barcode has no masks (round B)
		{
			foreach (var score in made.Scores)
			{
				string mark = score.Mask == made.AutoMask ? " auto" : "";
				var item = new ListViewItem(new[]
				{
					score.Mask + mark, score.Dark.ToString("0.0"), score.N1.ToString(), score.N2.ToString(),
					score.N3.ToString(), score.N4.ToString(), score.Total.ToString("0.##"),
				}) { Tag = score.Mask };
				_scores.Items.Add(item);
			}
			_scores.Items[code.Mask].Selected = true;
			double worse = made.Scores[code.Mask].Total - made.Scores[made.AutoMask].Total;
			_maskNote.Text = code.Mask == made.AutoMask ? $"Mask {code.Mask}: the lowest penalty."
				: $"Mask {code.Mask}: worse than auto (mask {made.AutoMask}) by {worse:0.##}. It reads all the same; a high penalty can make it slower to scan.";
		}
		else
		{
			_maskNote.Text = "";
		}
		_scores.EndUpdate();
		_showing = false;
		FitScores();
	}

	private void Draw(string text, bool keepText = false)
	{
		_typed.Stop();
		if (text != _drawn)
		{
			_drawn = text;
			_showing = true;
			_mask.SelectedIndex = 0;    // Auto
			_showing = false;
		}
		var options = Options();
		QrCode? asRead = null;
		if (_asRead is { } read && text == _asReadText && options.IsQr)
		{
			// SoftCalc's own at the read settings: its mask scores, and how far it is from the code read
			options = options with { Level = read.Level, Mask = read.Mask, Version = read.Version };
			asRead = read.Code(text);
		}
		else
		{
			_asRead = null;
		}
		_made = QrCode.Make(text, options);
		var (code, error) = (_made.Code, _made.Error);
		if (asRead != null)
		{
			_readDiff = Differ(code, asRead);
			(code, error) = (asRead, null);
		}
		_note = _made.Note;
		_view.Code = code;
		ShowScores();
		if (!keepText)
		{
			_setting = true;
			_text.Text = text.ReplaceLineEndings("\r\n");
			_setting = false;
		}
		_bar.Bytes = System.Text.Encoding.UTF8.GetByteCount(text);
		_error = error;
		_kind = text.Length == 0 ? null : code is { IsQr: false } ? QrReader.Kind(code.Content ?? text, Enum.Parse<ZXing.BarcodeFormat>(code.Format)) : QrReader.Kind(text);
		_act.Text = _kind?.Kind switch
		{
			QrKind.Link => "Open &link",
			QrKind.Wifi when _kind.Password != null => "Cop&y password",
			QrKind.Place when QrMaps.Find(_kind.Text) != null => "Open &map ▾",
			_ => "",
		};
		_act.Visible = _act.Text.Length > 0;
		_edit.Visible = code is not { IsQr: false } && QrFields.Read(text) != null;
		_toInput.Enabled = OneLine() != null;
		_addDefs.Visible = Definitions(text) != null;
		ShowStyled();
		_save.Enabled = _copy.Enabled = _print.Enabled = _full.Enabled = code != null;
	}

	// The size, and a word when the modules are too small on screen for a camera (owner 2026-12-03: a tablet
	// could not read a large one)
	private void ShowInfo()
	{
		string what = _kind == null ? "" : _readFrom != null ? $"Read {_readFrom}: {_kind.Label}. " : $"{Capital(_kind.Label)}. ";
		if (_view.Code is not { } code)
		{
			_info.Text = what + (_error ?? "");
			return;
		}
		string info = code.IsQr
			? what + $"{code.Bytes} byte{(code.Bytes == 1 ? "" : "s")}, version {code.Version}, level {code.Level}, mask {code.Mask}"
			: what + $"{code.Span} modules wide" + (_note != null ? "; " + _note : "");
		if (_asRead != null && code.IsQr)
		{
			info += ". Drawn as read" + (_readDiff == 0 ? "; SoftCalc makes the same, every module"
				: _readDiff < 0 ? "; SoftCalc makes another size at these settings"
				: $"; SoftCalc's own differs in {_readDiff} module{(_readDiff == 1 ? "" : "s")} (the text split another way)")
				+ ". Edit the text or a setting to make SoftCalc's";
		}
		if (code.Bytes > LargeBytes)
		{
			info += "; large: some scanners cannot read it (a phone camera or LINE can)";
		}
		if (_view.ModulePixels < MinScale)
		{
			info += "; small: make the window larger or save the image";
		}
		_info.ForeColor = _styleWarning != null ? Color.Firebrick : SystemColors.ControlText;
		_info.Text = _styleWarning != null ? info + "; " + _styleWarning : info;
	}

	// The amount for PromptPay: the History result shown, else the newest, when it is a number
	private decimal? Amount()
	{
		string? shown = (_entry ?? Results().LastOrDefault())?.Text;
		return shown != null && decimal.TryParse(shown.Trim(), System.Globalization.NumberStyles.AllowDecimalPoint
			| System.Globalization.NumberStyles.AllowThousands, System.Globalization.CultureInfo.InvariantCulture, out decimal value)
			&& value > 0 && value <= PromptPay.MaxAmount ? decimal.Round(value, 2) : null;
	}

	// The modules two codes differ in; -1 when there is no code or their sizes differ
	private static int Differ(QrCode? own, QrCode read)
	{
		if (own == null || own.Width != read.Width || own.Height != read.Height)
		{
			return -1;
		}
		int count = 0;
		for (int y = 0; y < read.Height; y++)
		{
			for (int x = 0; x < read.Width; x++)
			{
				if (own.Modules[y, x] != read.Modules[y, x])
				{
					count++;
				}
			}
		}
		return count;
	}

	private static string Capital(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

	// The text when it is one line, for Input
	private string? OneLine()
	{
		string text = _text.Text.Trim();
		return text.Length > 0 && !text.Contains('\n') ? text : null;
	}

	private void Act()
	{
		switch (_kind?.Kind)
		{
			case QrKind.Link:
				// a link only, and only on this click (owner 2026-12-08: never opened by itself)
				if (Uri.TryCreate(_kind.Text.Trim(), UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
				{
					Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
				}
				break;
			case QrKind.Wifi when _kind.Password != null:
				Clipboard.SetText(_kind.Password);
				break;
			case QrKind.Place when QrMaps.Find(_kind.Text) is { } place:
				MapMenu(place).Show(_act, new Point(0, _act.Height));
				break;
		}
	}

	// Open map (owner 2026-12-15): the sites kept, in the browser only when one is picked; which are kept below
	private ContextMenuStrip MapMenu((string Lat, string Lon) place)
	{
		var menu = new ContextMenuStrip();
		foreach (var site in QrMaps.Sites.Where(site => _prefs.MapSites.Contains(site.Key)))
		{
			menu.Items.Add(site.Name, null, (_, _) =>
				Process.Start(new ProcessStartInfo(site.Link(place.Lat, place.Lon)) { UseShellExecute = true }));
		}
		menu.Items.Add(new ToolStripSeparator());
		menu.Items.Add("&Copy the latitude and longitude", null, (_, _) => Clipboard.SetText($"{place.Lat}, {place.Lon}"));
		var choose = new ToolStripMenuItem("&Sites in this menu");
		foreach (var site in QrMaps.Sites)
		{
			var item = new ToolStripMenuItem(site.Name.Replace("&", "")) { Checked = _prefs.MapSites.Contains(site.Key) };
			item.Click += (_, _) =>
			{
				var kept = QrMaps.Keys.Where(key => key == site.Key ? !item.Checked : _prefs.MapSites.Contains(key)).ToArray();
				if (kept.Length > 0)
				{
					_prefs.MapSites = kept;
				}
			};
			choose.DropDownItems.Add(item);
		}
		menu.Items.Add(choose);
		return menu;
	}

	//==================================================================
	//  Reading codes from a picture
	//==================================================================

	// The number of codes found in the clipboard's picture (0: none, or no picture)
	public int ReadClipboard()
	{
		if (!Clipboard.ContainsImage() || Clipboard.GetImage() is not Bitmap picture)
		{
			ShowNone("The clipboard holds no picture. Clip the code with Win+Shift+S, then Read again.");
			return 0;
		}
		using (picture)
		{
			var found = QrReader.Read(picture);
			ShowFound(found, "from the clipboard");
			return found.Count;
		}
	}

	private void ReadFile()
	{
		using var dialog = new OpenFileDialog
		{
			Title = "Read QR Codes", Filter = "Pictures (*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff)|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff|All files (*.*)|*.*",
		};
		if (dialog.ShowDialog(this) == DialogResult.OK)
		{
			ReadPath(dialog.FileName);
		}
	}

	private void ReadDropped(IDataObject? data)
	{
		if (data?.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } files)
		{
			ReadPath(files[0]);
		}
		else if (data?.GetData(DataFormats.Bitmap) is Bitmap picture)
		{
			ShowFound(QrReader.Read(picture), "from the picture dropped");
		}
	}

	private void ReadPath(string path)
	{
		try
		{
			using var picture = new Bitmap(path);
			ShowFound(QrReader.Read(picture), $"from {Path.GetFileName(path)}");
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or OutOfMemoryException)
		{
			ShowNone($"{Path.GetFileName(path)} could not be opened as a picture.");
		}
	}

	private void ShowFound(List<QrFound> found, string from)
	{
		if (found.Count == 0)
		{
			ShowNone($"No QR code or barcode found {from}. A sharp, whole code reads best.");
			return;
		}
		_setting = true;
		_found.Items.Clear();
		for (int i = 0; i < found.Count; i++)
		{
			_found.Items.Add(new FoundItem(found[i], i + 1, found.Count));
		}
		_found.SelectedIndex = 0;
		_found.Visible = found.Count > 1;
		_setting = false;
		_readFrom = found.Count > 1 ? $"{from} ({found.Count} codes)" : from;
		ShowRead(found[0]);
	}

	private void ShowRead(QrFound found)
	{
		_entry = null;
		string from = _readFrom ?? "";
		// drawn again as the kind it was read as (round B); QR for a kind not made here
		var kind = Barcode.FromName(found.Format);
		if (kind != null)
		{
			if (kind.Is2D)
			{
				_prefs.Kind2D = kind.Format;
			}
			else
			{
				_prefs.Kind1D = kind.Format;
			}
		}
		var radio = kind == null ? _isQr : kind.Is2D ? _is2D : _is1D;
		_showing = true;
		radio.Checked = true;
		_showing = false;
		_prefs.Group = kind == null ? "qr" : kind.Is2D ? "2d" : "1d";
		ShowType();
		_asRead = found.Read;    // drawn as read (QrReadBack), not as SoftCalc would make it
		_asReadText = found.Text;
		Draw(found.Text);
		_kind = found;    // a barcode's kind, not only its text's
		_readFrom = from;
		ShowInfo();
	}

	// Nothing read: the window keeps what it showed and says why
	private void ShowNone(string why)
	{
		_info.Text = why;
		System.Media.SystemSounds.Beep.Play();
	}

	private sealed record FoundItem(QrFound Found, int Number, int Count)
	{
		public override string ToString()
		{
			string text = Found.Text.ReplaceLineEndings(" ");
			return $"{Number} of {Count}: {Found.Label}: {(text.Length > 60 ? text[..60] + "..." : text)}";
		}
	}

	private void SaveImage()
	{
		if (_view.Code is not { } code)
		{
			return;
		}
		using var dialog = new SaveFileDialog
		{
			Title = "Save QR Code", Filter = "PNG picture (*.png)|*.png|SVG picture, sharp at any size (*.svg)|*.svg",
			DefaultExt = "png", FileName = "qr-code",
		};
		if (dialog.ShowDialog(this) != DialogResult.OK)
		{
			return;
		}
		try
		{
			if (Path.GetExtension(dialog.FileName).Equals(".svg", StringComparison.OrdinalIgnoreCase))
			{
				File.WriteAllText(dialog.FileName, Plain ? code.Svg() : QrArt.Svg(code, _prefs.Style, _logo, _view.Caption));
				return;
			}
			using var picture = QrArt.Picture(code, _prefs.Style, _logo, _view.Caption, SaveScale);
			picture.Save(dialog.FileName, System.Drawing.Imaging.ImageFormat.Png);
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Runtime.InteropServices.ExternalException)
		{
			MessageBox.Show(this, "The picture was not saved.\r\n\r\n" + ex.Message, "Save QR Code", MessageBoxButtons.OK, MessageBoxIcon.Warning);
		}
	}

	private void CopyImage()
	{
		if (_view.Code is not { } code)
		{
			return;
		}
		try
		{
			using var picture = QrArt.Picture(code, _prefs.Style, _logo, _view.Caption, SaveScale);
			Clipboard.SetImage(picture);
		}
		catch (System.Runtime.InteropServices.ExternalException ex)
		{
			MessageBox.Show(this, "The picture was not copied.\r\n\r\n" + ex.Message, "Copy QR Code", MessageBoxButtons.OK, MessageBoxIcon.Warning);
		}
	}

	// The text's bytes against the most a code holds, with a mark where some scanners stop
	private sealed class BytesBar : Control
	{
		private int _bytes;

		public BytesBar()
		{
			SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw
				| ControlStyles.UserPaint, true);
		}

		[System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
		public int Bytes
		{
			get => _bytes;
			set
			{
				_bytes = value;
				Invalidate();
			}
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			var area = new Rectangle(4, 1, Math.Max(0, ClientSize.Width - 8), Math.Max(0, ClientSize.Height - 2));
			e.Graphics.Clear(BackColor);
			using var track = new SolidBrush(SystemColors.ControlDark);
			e.Graphics.FillRectangle(track, area);
			var fill = _bytes > QrCode.MaxBytes ? Color.Firebrick : _bytes > LargeBytes ? Color.DarkOrange : Color.SeaGreen;
			using var brush = new SolidBrush(fill);
			int width = (int)(area.Width * Math.Min(1.0, _bytes / (double)QrCode.MaxBytes));
			e.Graphics.FillRectangle(brush, area.Left, area.Top, width, area.Height);
			int mark = area.Left + area.Width * LargeBytes / QrCode.MaxBytes;
			e.Graphics.DrawLine(SystemPens.ControlText, mark, 0, mark, ClientSize.Height);
		}
	}

	// The styled code, as large as fits in whole pixels a module
	private sealed class CodeView : Control
	{
		private QrCode? _code;

		public CodeView()
		{
			SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw
				| ControlStyles.UserPaint, true);
		}

		[System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
		public QrCode? Code
		{
			get => _code;
			set
			{
				_code = value;
				Invalidate();
			}
		}

		[System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
		public QrStyle Style { get; set; } = new();

		[System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
		public Image? Logo { get; set; }

		[System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
		public QrWords? Caption { get; set; }

		/// <summary>Pixels a module as drawn now.</summary>
		public int ModulePixels => Fit()?.Scale ?? 0;

		/// <summary>The layout as drawn now, or null with no code.</summary>
		public QrLayout? Current => Fit();

		/// <summary>A decoration was moved or sized (round 8): the window reads the code back.</summary>
		public event Action? StickersChanged;

		/// <summary>A decoration was right-clicked: its place in the list, and where.</summary>
		public event Action<int, Point>? StickerMenu;

		private int _moving = -1;    // the decoration being dragged
		private PointF _grip;    // the mouse's offset from its centre

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			if (_code == null || Fit() is not { } layout)
			{
				return;
			}
			int at = QrArt.StickerAt(Style, layout, e.Location);
			if (at < 0)
			{
				return;
			}
			if (e.Button == MouseButtons.Right)
			{
				StickerMenu?.Invoke(at, e.Location);
				return;
			}
			if (e.Button == MouseButtons.Left)
			{
				var box = QrArt.StickerBox(Style.Stickers[at], layout);
				_moving = at;
				_grip = new PointF(e.X - (box.X + box.Width / 2), e.Y - (box.Y + box.Height / 2));
				Capture = true;
			}
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			if (_code == null || Fit() is not { } layout)
			{
				return;
			}
			if (_moving >= 0 && _moving < Style.Stickers.Count)
			{
				Style.Stickers[_moving] = QrArt.Place(Style.Stickers[_moving], layout,
					new PointF(e.X - _grip.X, e.Y - _grip.Y));
				Invalidate();
				return;
			}
			Cursor = QrArt.StickerAt(Style, layout, e.Location) >= 0 ? Cursors.SizeAll : Cursors.Default;
		}

		protected override void OnMouseUp(MouseEventArgs e)
		{
			base.OnMouseUp(e);
			if (_moving >= 0)
			{
				_moving = -1;
				Capture = false;
				StickersChanged?.Invoke();
			}
		}

		// the wheel over a decoration sizes it, a tenth a notch
		protected override void OnMouseWheel(MouseEventArgs e)
		{
			base.OnMouseWheel(e);
			if (_code == null || Fit() is not { } layout)
			{
				return;
			}
			int at = QrArt.StickerAt(Style, layout, e.Location);
			if (at >= 0)
			{
				var sticker = Style.Stickers[at];
				double size = Math.Clamp(sticker.Size * (e.Delta > 0 ? 1.1 : 1 / 1.1), 0.04, 0.6);
				var box = QrArt.StickerBox(sticker, layout);
				Style.Stickers[at] = QrArt.Place(sticker with { Size = size }, layout,
					new PointF(box.X + box.Width / 2, box.Y + box.Height / 2));
				Invalidate();
				StickersChanged?.Invoke();
			}
		}

		/// <summary>The part of the code under a point: dot, corner, background, frame, outside, caption, or "".</summary>
		public string PartAt(Point point) => _code != null && Fit() is { } layout ? QrArt.PartAt(_code, Style, layout, point) : "";

		// The layout as large as fits, centred
		private QrLayout? Fit()
		{
			if (_code == null)
			{
				return null;
			}
			var area = ClientRectangle;
			area.Inflate(-8, -8);
			var unit = QrArt.Layout(_code, Style, Caption, 1, Point.Empty).Whole.Size;
			int scale = Math.Max(1, Math.Min(area.Width / unit.Width, area.Height / unit.Height));
			var origin = new Point(area.Left + (area.Width - unit.Width * scale) / 2, area.Top + (area.Height - unit.Height * scale) / 2);
			return QrArt.Layout(_code, Style, Caption, scale, origin);
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			e.Graphics.Clear(BackColor);
			if (_code != null && Fit() is { } layout && ClientSize.Width > 16 && ClientSize.Height > 16)
			{
				QrArt.Draw(new GdiCanvas(e.Graphics), _code, Style, Logo, Caption, layout);
			}
		}
	}
}
