// QrPrintDialog.cs - Print... of the QR window: copies of the code in a grid (round 6, owner 2026-12-15)
//
// Copies; the size of the code itself in centimetres (owner: a ruler on the
// dark square, not the quiet zone, frame or text, which the note gives as
// the whole picture's size); Each copy looks different: another mask a copy
// (Logic/QrPrint.cs). The page: margins, the gap between pictures,
// landscape, the grid centred or from the top left. Preview shows the
// pages; Print... picks the printer and its paper. The style of the window is
// used. The choices are kept.
//
// Printing draws each picture at 100 units a module and scales it to the
// size asked, so the size holds to a fraction of a module.

using System.Drawing.Printing;
using SoftCalc.Logic;
using SoftCalc.Persistence;

namespace SoftCalc.UI;

internal sealed class QrPrintDialog : Form
{
	private const int DrawScale = 100;    // layout units a module, before the page's scaling

	private readonly string _text;
	private readonly QrOptions _options;
	private readonly QrStyle _style;
	private readonly Image? _logo;
	private readonly QrWords? _caption;
	private readonly QrPrefs _prefs;
	private readonly NumericUpDown _copies = new() { Minimum = 1, Maximum = 500, Width = 70 };
	private readonly NumericUpDown _width = new() { Minimum = 1, Maximum = 25, DecimalPlaces = 1, Increment = 0.5m, Width = 70 };
	private readonly CheckBox _differ = new() { Text = "Each copy looks &different (another mask)", AutoSize = true };
	private readonly NumericUpDown _gap = new() { Minimum = 0, Maximum = 100, DecimalPlaces = 1, Increment = 1, Width = 70 };
	private readonly NumericUpDown[] _margins = Enumerable.Range(0, 4)
		.Select(_ => new NumericUpDown { Minimum = 0, Maximum = 100, DecimalPlaces = 1, Increment = 1, Width = 60 }).ToArray();
	private readonly RadioButton _portrait = new() { Text = "P&ortrait", AutoSize = true };
	private readonly RadioButton _landscape = new() { Text = "&Landscape", AutoSize = true };
	private readonly ComboBox _cut = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 140,
		Items = { "None", "Cut lines", "Crop marks" } };
	private static readonly string[] Cuts = { "none", "lines", "marks" };
	private readonly CheckBox _centre = new() { Text = "C&entre on the page", AutoSize = true };
	private readonly Label _plan = new() { AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new Padding(3, 8, 3, 4), MaximumSize = new Size(420, 0) };
	private readonly PrintDocument _document = new() { DocumentName = "QR codes" };
	private readonly QrMade _made;    // the code with the window's choices: the text does not change here
	private Size? _paper;    // the paper in hundredths of an inch, portrait; read once, as a driver can take seconds
	private string _paperName = "";
	private string? _noPrinter;
	private List<QrCode> _codes = new();
	private int _next;    // the first code of the page being printed

	public QrPrintDialog(string text, QrOptions options, QrStyle style, Image? logo, QrWords? caption, QrPrefs prefs)
	{
		_text = text;
		_options = options;
		_style = style;
		_logo = logo;
		_caption = caption;
		_prefs = prefs;
		_made = QrCode.Make(text, options);
		Text = "Print QR Codes";
		FormBorderStyle = FormBorderStyle.FixedDialog;
		MaximizeBox = MinimizeBox = false;
		ShowInTaskbar = false;
		StartPosition = FormStartPosition.CenterParent;
		AutoSize = true;
		AutoSizeMode = AutoSizeMode.GrowAndShrink;
		Padding = new Padding(10);
		//==================================================================
		//  BLOCK 1 — Controls : the codes, then the page
		//==================================================================
		_copies.Value = Math.Clamp(prefs.PrintCopies, 1, 500);
		_width.Value = Math.Clamp((decimal)prefs.PrintCm, _width.Minimum, _width.Maximum);
		_differ.Checked = prefs.PrintDiffer;
		_differ.Enabled = options.IsQr;    // round B: a barcode has no masks
		_gap.Value = Math.Clamp((decimal)prefs.PrintGapMm, _gap.Minimum, _gap.Maximum);
		for (int i = 0; i < 4; i++)
		{
			_margins[i].Value = Math.Clamp((decimal)prefs.PrintMarginsMm[i], 0, 100);
		}
		_landscape.Checked = prefs.PrintLandscape;
		_portrait.Checked = !prefs.PrintLandscape;
		_cut.SelectedIndex = Math.Max(0, Array.IndexOf(Cuts, prefs.PrintCut));
		_centre.Checked = prefs.PrintCentre;
		var table = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Dock = DockStyle.Fill };
		void Row(string label, Control control)
		{
			table.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left });
			table.Controls.Add(control);
		}
		void Whole(Control control)
		{
			table.Controls.Add(control);
			table.SetColumnSpan(control, 2);
		}
		Row("&Copies", _copies);
		Row(options.IsQr ? "&QR size (cm)" : "Code &width (cm)", _width);
		Whole(_differ);
		Row("&Gap (mm)", _gap);
		var margins = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
		string[] sides = { "Left", "Right", "Top", "Bottom" };
		for (int i = 0; i < 4; i++)
		{
			margins.Controls.Add(new Label { Text = sides[i], AutoSize = true, Margin = new Padding(i == 0 ? 3 : 8, 6, 2, 0) });
			margins.Controls.Add(_margins[i]);
		}
		Row("&Margins (mm)", margins);
		var page = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
		var orientation = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 12, 0) };
		orientation.Controls.AddRange(new Control[] { _portrait, _landscape });
		page.Controls.AddRange(new Control[] { orientation, _centre });
		Row("Page", page);
		Row("C&utting", _cut);
		Whole(_plan);
		var preview = new Button { Text = "Pre&view...", AutoSize = true };
		var print = new Button { Text = "&Print...", AutoSize = true };
		var close = new Button { Text = "Close", AutoSize = true, DialogResult = DialogResult.Cancel };
		var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
		buttons.Controls.AddRange(new Control[] { close, print, preview });
		Whole(buttons);
		Controls.Add(table);
		CancelButton = close;
		var tips = new ToolTip();
		tips.SetToolTip(_width, "The code's own width, as a ruler measures its dark square; the quiet zone, frame and text add to the picture");
		tips.SetToolTip(_differ, "The same text, codes that do not look the same: the mask shown first, then the others; past eight they repeat");
		tips.SetToolTip(_gap, "Between the pictures, across and down");
		tips.SetToolTip(_centre, "The grid in the middle of the page; off: from the top left margin");
		tips.SetToolTip(_cut, "Guides to cut the pictures apart: dashed lines through the gaps, or marks at each picture's corners");
		// end BLOCK 1

		//==================================================================
		//  BLOCK 2 — Events
		//==================================================================
		foreach (var box in new[] { _copies, _width, _gap }.Concat(_margins))
		{
			box.ValueChanged += (_, _) => Changed();
		}
		foreach (var check in new ButtonBase[] { _differ, _landscape, _centre })
		{
			check.Click += (_, _) => Changed();
		}
		_portrait.CheckedChanged += (_, _) => Changed();
		_cut.SelectedIndexChanged += (_, _) => Changed();
		_document.BeginPrint += (_, _) =>
		{
			_codes = QrPrint.Codes(_text, _options, (int)_copies.Value, _differ.Checked);
			_next = 0;
		};
		_document.PrintPage += PrintPage;
		preview.Click += (_, _) =>
		{
			using var dialog = new PrintPreviewDialog { Document = _document, Width = 900, Height = 700, UseAntiAlias = true };
			Try(() => dialog.ShowDialog(this));
		};
		print.Click += (_, _) =>
		{
			using var dialog = new PrintDialog { Document = _document, UseEXDialog = true };
			if (dialog.ShowDialog(this) == DialogResult.OK)
			{
				Try(_document.Print);
			}
		};
		Changed();
		// The paper from the printer once, off the window's thread (owner 2026-12-15: changing a margin lagged)
		Shown += async (_, _) =>
		{
			var settings = _document.DefaultPageSettings;
			try
			{
				var (paper, name) = await Task.Run(() =>
				{
					var size = settings.PaperSize;
					return (new Size(size.Width, size.Height), size.PaperName);
				});
				_paper = paper;
				_paperName = name;
			}
			catch (InvalidPrinterException)
			{
				_noPrinter = "No printer is set up.";
			}
			if (!IsDisposed)
			{
				Changed();
			}
		};
		// end BLOCK 2
	}

	private static int Hundredths(double mm) => (int)Math.Round(mm / 25.4 * 100);

	// The choices kept and set on the page, and what they make: a picture's size, how many fit, the pages
	private void Changed()
	{
		_prefs.PrintCopies = (int)_copies.Value;
		_prefs.PrintCm = (double)_width.Value;
		_prefs.PrintDiffer = _differ.Checked;
		_prefs.PrintGapMm = (double)_gap.Value;
		for (int i = 0; i < 4; i++)
		{
			_prefs.PrintMarginsMm[i] = (double)_margins[i].Value;
		}
		_prefs.PrintLandscape = _landscape.Checked;
		_prefs.PrintCentre = _centre.Checked;
		_prefs.PrintCut = Cuts[Math.Max(0, _cut.SelectedIndex)];
		if (_made.Code is not { } code)
		{
			_plan.Text = _made.Error ?? "";
			return;
		}
		var picture = QrPrint.PictureCm(code, _style, _caption, (double)_width.Value);
		string size = $"Each picture {picture.Width:0.0} x {picture.Height:0.0} cm with its quiet zone"
			+ (_style.Frame != "none" ? ", frame" : "") + (_caption?.Empty == false ? " and text" : "") + ".";
		// owner 2026-12-15: the size a piece comes out at when cut on the guides
		float gapCm = (float)_gap.Value / 10;
		size += _cut.SelectedIndex switch
		{
			1 => $" Cut on the lines, each piece {picture.Width + gapCm:0.0} x {picture.Height + gapCm:0.0} cm (half the gap each side).",
			2 => $" Cut on the marks, each piece {picture.Width:0.0} x {picture.Height:0.0} cm.",
			_ => "",
		};
		// set on the page only: reading the page back asks the driver
		var settings = _document.DefaultPageSettings;
		var m = _prefs.PrintMarginsMm;
		settings.Landscape = _landscape.Checked;
		settings.Margins = new Margins(Hundredths(m[0]), Hundredths(m[1]), Hundredths(m[2]), Hundredths(m[3]));
		if (_noPrinter != null || _paper is not { } paper)
		{
			_plan.Text = (_noPrinter ?? "Reading the printer's paper...") + " " + size;
			return;
		}
		var page = _landscape.Checked ? new SizeF(paper.Height, paper.Width) : new SizeF(paper.Width, paper.Height);
		var area = new SizeF(page.Width - settings.Margins.Left - settings.Margins.Right,
			page.Height - settings.Margins.Top - settings.Margins.Bottom);
		var grid = QrPrint.Grid(area, Hundredths(picture), (float)_gap.Value / 25.4f * 100);
		int pages = QrPrint.Pages((int)_copies.Value, grid);
		_plan.Text = (grid.Columns * grid.Rows == 0 ? "Too large for the paper inside the margins. "
			: $"{grid.Columns * grid.Rows} on a page ({grid.Columns} x {grid.Rows}), {pages} page{(pages == 1 ? "" : "s")} of {_paperName}. ")
			+ size;
	}

	private static SizeF Hundredths(SizeF cm) => new(cm.Width / 2.54f * 100, cm.Height / 2.54f * 100);

	private void PrintPage(object? sender, PrintPageEventArgs e)
	{
		var g = e.Graphics!;
		g.PageUnit = GraphicsUnit.Pixel;
		float dpiX = g.DpiX, dpiY = g.DpiY;
		var margin = e.MarginBounds;    // hundredths of an inch, from the paper's edge
		// a printer draws from its printable area, a preview from the paper's corner (owner 2026-12-15: the preview
		// sat up and left by the hard margin)
		bool preview = _document.PrintController?.IsPreview == true;
		float hardX = preview ? 0 : e.PageSettings.HardMarginX, hardY = preview ? 0 : e.PageSettings.HardMarginY;
		var area = new RectangleF((margin.X - hardX) * dpiX / 100, (margin.Y - hardY) * dpiY / 100,
			margin.Width * dpiX / 100, margin.Height * dpiY / 100);
		if (_codes.Count == 0)
		{
			e.HasMorePages = false;
			return;
		}
		//==================================================================
		//  The grid in device pixels: a picture at its size in cm, the gap
		//==================================================================
		var picture = QrPrint.PictureCm(_codes[0], _style, _caption, (double)_width.Value);
		var cell = new SizeF(picture.Width / 2.54f * dpiX, picture.Height / 2.54f * dpiY);
		float gapX = (float)_gap.Value / 25.4f * dpiX, gapY = (float)_gap.Value / 25.4f * dpiY;
		// the count by the window's rule, in hundredths of an inch, so the page holds what the window said
		var (columns, rows) = QrPrint.Grid(margin.Size, Hundredths(picture), (float)_gap.Value / 25.4f * 100);
		if (columns * rows == 0)
		{
			e.HasMorePages = false;
			return;
		}
		int onPage = Math.Min(columns * rows, _codes.Count - _next);
		int usedRows = (onPage + columns - 1) / columns, usedColumns = Math.Min(columns, onPage);
		if (_centre.Checked)
		{
			area.X += (area.Width - (usedColumns * cell.Width + (usedColumns - 1) * gapX)) / 2;
			area.Y += (area.Height - (usedRows * cell.Height + (usedRows - 1) * gapY)) / 2;
		}
		var unit = QrArt.Layout(_codes[0], _style, _caption, DrawScale, Point.Empty).Whole.Size;
		float factor = cell.Width / unit.Width;
		Guides(g, area.Location, cell, new SizeF(gapX, gapY), usedColumns, usedRows, onPage, dpiX);
		var canvas = new GdiCanvas(g, scaled: true);
		for (int i = 0; i < onPage; i++)
		{
			var code = _codes[_next++];
			var state = g.Save();
			g.TranslateTransform(area.X + i % columns * (cell.Width + gapX), area.Y + i / columns * (cell.Height + gapY));
			g.ScaleTransform(factor, factor);
			QrArt.Draw(canvas, code, _style, _logo, _caption, QrArt.Layout(code, _style, _caption, DrawScale, Point.Empty));
			g.Restore(state);
		}
		e.HasMorePages = _next < _codes.Count;
	}

	// Cut guides (owner 2026-12-15): dashed lines through the middle of the gaps and round the grid, or marks
	// at each picture's corners, pointing out from it
	private void Guides(Graphics g, PointF origin, SizeF cell, SizeF gap, int columns, int rows, int count, float dpi)
	{
		if (_prefs.PrintCut == "none")
		{
			return;
		}
		float mm = dpi / 25.4f;
		using var pen = new Pen(Color.Gray, 0.25f * mm);
		g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
		if (_prefs.PrintCut == "lines")
		{
			pen.DashPattern = new[] { 6f, 4f };
			float left = origin.X - gap.Width / 2, top = origin.Y - gap.Height / 2;
			float right = origin.X + columns * (cell.Width + gap.Width) - gap.Width / 2;
			float bottom = origin.Y + rows * (cell.Height + gap.Height) - gap.Height / 2;
			for (int c = 0; c <= columns; c++)
			{
				float x = left + c * (cell.Width + gap.Width);
				g.DrawLine(pen, x, top, x, bottom);
			}
			for (int r = 0; r <= rows; r++)
			{
				float y = top + r * (cell.Height + gap.Height);
				g.DrawLine(pen, left, y, right, y);
			}
			return;
		}
		float length = 3 * mm, away = 1 * mm;
		for (int i = 0; i < count; i++)
		{
			float x0 = origin.X + i % columns * (cell.Width + gap.Width), y0 = origin.Y + i / columns * (cell.Height + gap.Height);
			foreach (var (x, y, dx, dy) in new[] { (x0, y0, -1, -1), (x0 + cell.Width, y0, 1, -1), (x0, y0 + cell.Height, -1, 1),
				(x0 + cell.Width, y0 + cell.Height, 1, 1) })
			{
				g.DrawLine(pen, x + dx * away, y, x + dx * (away + length), y);
				g.DrawLine(pen, x, y + dy * away, x, y + dy * (away + length));
			}
		}
	}

	private void Try(Action action)
	{
		try
		{
			action();
		}
		catch (Exception ex) when (ex is InvalidPrinterException or System.ComponentModel.Win32Exception)
		{
			MessageBox.Show(this, "The codes were not printed.\r\n\r\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
		}
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			_document.Dispose();
		}
		base.Dispose(disposing);
	}
}
