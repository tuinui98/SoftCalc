// QrWindow.cs - A QR code of a text, a History line or a result (owner 2026-12-03)
//
// Opened by `:qr` in Input and by Send via QR code... in the History, Input,
// Variables and Graph menus (MenuItem builds that item for each). History
// and Result put a History line's whole line or its result in; ◀ ▶ go to the
// older and newer results. Save as image writes a PNG. More of its UI later.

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
		Dock = DockStyle.Bottom, Multiline = true, ReadOnly = true, Height = 54, ScrollBars = ScrollBars.Vertical,
	};
	private readonly Label _info = new() { Dock = DockStyle.Bottom, Height = 36, TextAlign = ContentAlignment.MiddleLeft };
	private readonly Button _older = new() { Text = "◀", Width = 32 };
	private readonly Button _newer = new() { Text = "▶", Width = 32 };
	private readonly Button _save = new() { Text = "&Save as image...", AutoSize = true };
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
		history.Click += (_, _) => ShowEntry(_entry ?? Results().LastOrDefault(), whole: true);
		result.Click += (_, _) => ShowEntry(_entry ?? Results().LastOrDefault(), whole: false);
		_older.Click += (_, _) => Step(-1);
		_newer.Click += (_, _) => Step(+1);
		_save.Click += (_, _) => SaveImage();
		close.Click += (_, _) => Close();
		new ToolTip().SetToolTip(history, "A History line: its expression and result");
		new ToolTip().SetToolTip(result, "A History line's result");
		new ToolTip().SetToolTip(_older, "The result before");
		new ToolTip().SetToolTip(_newer, "The result after");
		var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, WrapContents = true, Padding = new Padding(4) };
		buttons.Controls.AddRange(new Control[] { history, result, _older, _newer, _save, close });
		Controls.Add(_view);
		Controls.Add(_info);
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

	/// <summary>A History line as the whole line gives it: the line as typed, then its result.</summary>
	public static string LineOf(HistoryEntry entry) => entry.Input.StartsWith(':') ? entry.DisplayInput : entry.Input;

	public void ShowText(string text)
	{
		_entry = null;
		Draw(text);
	}

	public void ShowEntry(HistoryEntry? entry, bool whole)
	{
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

	private void Draw(string text)
	{
		var (code, error) = QrCode.Make(text);
		_view.Code = code;
		_text.Text = text.ReplaceLineEndings("\r\n");
		_error = error;
		ShowInfo();
		_save.Enabled = code != null;
		var list = Results();
		int at = _entry != null ? list.IndexOf(_entry) : list.Count;
		_older.Enabled = at > 0 && list.Count > 0;
		_newer.Enabled = at >= 0 && at < list.Count - 1;
	}

	// The size, and a word when the modules are too small on screen for a camera (owner 2026-12-03: a tablet
	// could not read a large one)
	private void ShowInfo()
	{
		if (_view.Code is not { } code)
		{
			_info.Text = _error ?? "";
			return;
		}
		string info = $"{code.Bytes} byte{(code.Bytes == 1 ? "" : "s")}, version {code.Version}, level {code.Level}";
		if (code.Bytes > LargeBytes)
		{
			info += "; large: some scanners cannot read it (a phone camera or LINE can)";
		}
		_info.Text = _view.ModulePixels < MinScale ? info + "; small: make the window larger or save the image" : info;
	}

	private void SaveImage()
	{
		if (_view.Code is not { } code)
		{
			return;
		}
		using var dialog = new SaveFileDialog
		{
			Title = "Save QR Code", Filter = "PNG picture (*.png)|*.png", DefaultExt = "png", FileName = "qr-code.png",
		};
		if (dialog.ShowDialog(this) != DialogResult.OK)
		{
			return;
		}
		try
		{
			using var picture = code.Picture(SaveScale);
			picture.Save(dialog.FileName, System.Drawing.Imaging.ImageFormat.Png);
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Runtime.InteropServices.ExternalException)
		{
			MessageBox.Show(this, "The picture was not saved.\r\n\r\n" + ex.Message, "Save QR Code", MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
