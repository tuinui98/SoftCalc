// QrWindow.cs - A QR code of a text, a History line or a result (owner 2026-12-03)
//
// Opened by `:qr` in Input and by Send via QR code... in the History, Input,
// Variables and Graph menus (MenuItem builds that item for each). History
// and Result put a History line's whole line or its result in; ◀ ▶ go to the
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

using System.Diagnostics;
using SoftCalc.Engine;
using SoftCalc.Logic;

namespace SoftCalc.UI;

internal sealed class QrWindow : Form
{
	private const int SaveScale = 10;    // pixels a module in a saved picture
	private const int MinScale = 4;    // fewer pixels a module on screen: hard for a camera
	// owner 2026-12-03: a tablet's own scanner read 300 bytes at most, a phone camera and LINE up to 2400
	private const int LargeBytes = 300;

	private readonly Func<IReadOnlyList<HistoryEntry>> _results;
	private readonly CodeView _view = new() { Dock = DockStyle.Fill };
	private readonly TextBox _text = new()
	{
		Dock = DockStyle.Bottom, Multiline = true, Height = 54, ScrollBars = ScrollBars.Vertical, AcceptsReturn = true,
	};
	private readonly BytesBar _bar = new() { Dock = DockStyle.Bottom, Height = 8 };
	private readonly System.Windows.Forms.Timer _typed = new() { Interval = 200 };    // redraw after typing stops
	private readonly Label _info = new() { Dock = DockStyle.Bottom, Height = 36, TextAlign = ContentAlignment.MiddleLeft };
	private readonly Button _older = new() { Text = "◀", Width = 32 };
	private readonly Button _newer = new() { Text = "▶", Width = 32 };
	private readonly Button _save = new() { Text = "&Save as image...", AutoSize = true };
	private readonly Button _copy = new() { Text = "&Copy image", AutoSize = true };
	private readonly Button _act = new() { AutoSize = true, Visible = false };    // Open link, Copy password
	private readonly Button _toInput = new() { Text = "To &Input", AutoSize = true };
	private readonly Button _addDefs = new() { Text = "&Add to definitions", AutoSize = true, Visible = false };
	private readonly ComboBox _found = new() { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList, Visible = false };
	private QrFound? _kind;    // what the text holds
	private string? _readFrom;    // where the shown text was read from, or null when it was not read
	private bool _setting;    // the text set by the window, not typed
	private string? _error;    // why there is no code
	private HistoryEntry? _entry;    // the History line shown, or null for a text
	private bool _whole;    // the History line's expression and result, or its result only

	public QrWindow(Func<IReadOnlyList<HistoryEntry>> results)
	{
		_results = results;
		Text = "QR Code";
		ShowInTaskbar = false;
		StartPosition = FormStartPosition.CenterParent;
		MinimizeBox = false;
		ClientSize = new Size(380, 480);
		MinimumSize = new Size(300, 360);
		var history = new Button { Text = "&History", AutoSize = true };
		var result = new Button { Text = "&Result", AutoSize = true };
		var close = new Button { Text = "Close", AutoSize = true, DialogResult = DialogResult.Cancel };
		var wifi = new Button { Text = "&Wi-Fi...", AutoSize = true };
		var promptPay = new Button { Text = "Prompt&Pay...", AutoSize = true };
		history.Click += (_, _) => ShowEntry(_entry ?? Results().LastOrDefault(), whole: true);
		result.Click += (_, _) => ShowEntry(_entry ?? Results().LastOrDefault(), whole: false);
		_older.Click += (_, _) => Step(-1);
		_newer.Click += (_, _) => Step(+1);
		_save.Click += (_, _) => SaveImage();
		promptPay.Click += (_, _) =>
		{
			if (PromptPayDialog.Ask(this, Amount()) is { } code)
			{
				ShowText(code);
			}
		};
		_copy.Click += (_, _) => CopyImage();
		wifi.Click += (_, _) =>
		{
			if (WifiDialog.Ask(this) is { } network)
			{
				ShowText(network);
			}
		};
		_text.TextChanged += (_, _) =>
		{
			if (_setting)
			{
				return;
			}
			_entry = null;    // typed: no longer a History line
			_readFrom = null;
			_found.Visible = false;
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
		close.Click += (_, _) => Close();
		var read = new Button { Text = "Rea&d ▾", AutoSize = true };
		var readMenu = new ContextMenuStrip();
		readMenu.Items.Add("From the &clipboard", null, (_, _) => ReadClipboard());
		readMenu.Items.Add("From a &picture file...", null, (_, _) => ReadFile());
		read.Click += (_, _) => readMenu.Show(read, new Point(0, read.Height));
		// the text written for another program, in place (owner 2026-12-08)
		var form = new Button { Text = "&Form ▾", AutoSize = true };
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
		new ToolTip().SetToolTip(read, "Read the QR codes in a picture: a screen clip (Win+Shift+S) on the clipboard, or a file;"
			+ " a picture dropped here too");
		new ToolTip().SetToolTip(_toInput, "Put the text in the main window's Input (one line)");
		new ToolTip().SetToolTip(history, "A History line: its expression and result");
		new ToolTip().SetToolTip(result, "A History line's result");
		new ToolTip().SetToolTip(_older, "The result before");
		new ToolTip().SetToolTip(_newer, "The result after");
		new ToolTip().SetToolTip(wifi, "A code that joins a phone to a Wi-Fi network");
		new ToolTip().SetToolTip(promptPay, "A code to receive money by PromptPay; the amount from the result shown");
		new ToolTip().SetToolTip(_copy, "The code as a picture, to paste in a chat or a document");
		new ToolTip().SetToolTip(_bar, $"Bytes: past {LargeBytes} some scanners cannot read the code; {QrCode.MaxBytes} at most");
		var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, WrapContents = true, Padding = new Padding(4) };
		buttons.Controls.AddRange(new Control[] { history, result, _older, _newer, wifi, promptPay, read, form, _act, _toInput, _addDefs, _copy, _save, close });
		Controls.Add(_view);
		Controls.Add(_found);
		Controls.Add(_info);
		Controls.Add(_bar);
		Controls.Add(_text);
		Controls.Add(buttons);
		CancelButton = close;
		_view.Resize += (_, _) => ShowInfo();
		WindowMemory.Remember(this, "qr");    // owner 2026-12-03: its size and place kept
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

	public void ShowText(string text)
	{
		_entry = null;
		_readFrom = null;
		_found.Visible = false;
		Draw(text);
	}

	public void ShowEntry(HistoryEntry? entry, bool whole)
	{
		_readFrom = null;
		_found.Visible = false;
		if (entry == null)
		{
			Draw("");
			return;
		}
		_entry = entry;
		_whole = whole;
		Draw(whole ? $"{LineOf(entry)} = {entry.Text}" : entry.Text);
	}

	private List<HistoryEntry> Results() => _results().Where(e => e.Kind == "result").ToList();

	private void Step(int by)
	{
		var list = Results();
		int at = _entry != null ? list.IndexOf(_entry) : list.Count;
		int to = Math.Clamp(at + by, 0, list.Count - 1);
		if (list.Count > 0)
		{
			ShowEntry(list[to], _whole);
		}
	}

	private void Draw(string text, bool keepText = false)
	{
		_typed.Stop();
		var (code, error) = QrCode.Make(text);
		_view.Code = code;
		if (!keepText)
		{
			_setting = true;
			_text.Text = text.ReplaceLineEndings("\r\n");
			_setting = false;
		}
		_bar.Bytes = System.Text.Encoding.UTF8.GetByteCount(text);
		_error = error;
		_kind = text.Length > 0 ? QrReader.Kind(text) : null;
		_act.Text = _kind?.Kind switch
		{
			QrKind.Link => "Open &link",
			QrKind.Wifi when _kind.Password != null => "Cop&y password",
			_ => "",
		};
		_act.Visible = _act.Text.Length > 0;
		_toInput.Enabled = OneLine() != null;
		_addDefs.Visible = Definitions(text) != null;
		ShowInfo();
		_save.Enabled = _copy.Enabled = code != null;
		var list = Results();
		int at = _entry != null ? list.IndexOf(_entry) : list.Count;
		_older.Enabled = at > 0 && list.Count > 0;
		_newer.Enabled = at >= 0 && at < list.Count - 1;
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
		string info = what + $"{code.Bytes} byte{(code.Bytes == 1 ? "" : "s")}, version {code.Version}, level {code.Level}";
		if (code.Bytes > LargeBytes)
		{
			info += "; large: some scanners cannot read it (a phone camera or LINE can)";
		}
		_info.Text = _view.ModulePixels < MinScale ? info + "; small: make the window larger or save the image" : info;
	}

	// The amount for PromptPay: the History result shown, else the newest, when it is a number
	private decimal? Amount()
	{
		string? shown = (_entry ?? Results().LastOrDefault())?.Text;
		return shown != null && decimal.TryParse(shown.Trim(), System.Globalization.NumberStyles.AllowDecimalPoint
			| System.Globalization.NumberStyles.AllowThousands, System.Globalization.CultureInfo.InvariantCulture, out decimal value)
			&& value > 0 && value <= PromptPay.MaxAmount ? decimal.Round(value, 2) : null;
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
		}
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
			ShowNone($"No QR code found {from}. A sharp, whole code reads best.");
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
		Draw(found.Text);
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
				File.WriteAllText(dialog.FileName, code.Svg());
				return;
			}
			using var picture = code.Picture(SaveScale);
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
			using var picture = code.Picture(SaveScale);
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

	// The code, as large as fits, on white whatever the theme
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

		/// <summary>Pixels a module as drawn now.</summary>
		public int ModulePixels => _code == null ? 0 : Math.Max(1, (Math.Min(ClientSize.Width, ClientSize.Height) - 16) / _code.Size);

		protected override void OnPaint(PaintEventArgs e)
		{
			e.Graphics.Clear(BackColor);
			var area = ClientRectangle;
			area.Inflate(-8, -8);
			if (_code != null && area.Width > 0 && area.Height > 0)
			{
				_code.Paint(e.Graphics, area);
			}
		}
	}
}
