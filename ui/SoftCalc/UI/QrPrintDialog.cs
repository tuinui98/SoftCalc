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
	private readonly string? _caption;
	private readonly QrPrefs _prefs;
	private readonly NumericUpDown _copies = new() { Minimum = 1, Maximum = 500, Width = 70 };
	private readonly NumericUpDown _width = new() { Minimum = 1, Maximum = 25, DecimalPlaces = 1, Increment = 0.5m, Width = 70 };
	private readonly CheckBox _differ = new() { Text = "Each copy looks &different (another mask)", AutoSize = true };
	private readonly NumericUpDown _gap = new() { Minimum = 0, Maximum = 100, DecimalPlaces = 1, Increment = 1, Width = 70 };
	private readonly NumericUpDown[] _margins = Enumerable.Range(0, 4)
		.Select(_ => new NumericUpDown { Minimum = 0, Maximum = 100, DecimalPlaces = 1, Increment = 1, Width = 60 }).ToArray();
	private readonly CheckBox _landscape = new() { Text = "&Landscape", AutoSize = true };
	private readonly CheckBox _centre = new() { Text = "C&entre on the page", AutoSize = true };
	private readonly Label _plan = new() { AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new Padding(3, 8, 3, 4), MaximumSize = new Size(420, 0) };
	private readonly PrintDocument _document = new() { DocumentName = "QR codes" };
	private List<QrCode> _codes = new();
	private int _next;    // the first code of the page being printed

	public QrPrintDialog(string text, QrOptions options, QrStyle style, Image? logo, string? caption, QrPrefs prefs)
	{
		_text = text;
		_options = options;
		_style = style;
		_logo = logo;
		_caption = caption;
		_prefs = prefs;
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
		_gap.Value = Math.Clamp((decimal)prefs.PrintGapMm, _gap.Minimum, _gap.Maximum);
		for (int i = 0; i < 4; i++)
		{
			_margins[i].Value = Math.Clamp((decimal)prefs.PrintMarginsMm[i], 0, 100);
		}
		_landscape.Checked = prefs.PrintLandscape;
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
		Row("&QR size (cm)", _width);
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
		page.Controls.AddRange(new Control[] { _landscape, _centre });
		Row("Page", page);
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
		// end BLOCK 1

		//==================================================================
		//  BLOCK 2 — Events
		//==================================================================
		foreach (var box in new[] { _copies, _width, _gap }.Concat(_margins))
		{
			box.ValueChanged += (_, _) => Changed();
		}
		foreach (var check in new[] { _differ, _landscape, _centre })
		{
			check.CheckedChanged += (_, _) => Changed();
		}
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
		var made = QrCode.Make(_text, _options);
		if (made.Code is not { } code)
		{
			_plan.Text = made.Error ?? "";
			return;
		}
		var picture = QrPrint.PictureCm(code, _style, _caption, (double)_width.Value);
		string size = $"Each picture {picture.Width:0.0} x {picture.Height:0.0} cm with its quiet zone"
			+ (_style.Frame != "none" ? ", frame" : "") + (_caption != null ? " and text" : "") + ".";
		try
		{
			var settings = _document.DefaultPageSettings;
			settings.Landscape = _landscape.Checked;
			var m = _prefs.PrintMarginsMm;
			settings.Margins = new Margins(Hundredths(m[0]), Hundredths(m[1]), Hundredths(m[2]), Hundredths(m[3]));
			var bounds = settings.Bounds;
			var area = new Size(bounds.Width - settings.Margins.Left - settings.Margins.Right,
				bounds.Height - settings.Margins.Top - settings.Margins.Bottom);
			var cell = new Size((int)(picture.Width / 2.54f * 100), (int)(picture.Height / 2.54f * 100));
			var grid = QrPrint.Grid(area, cell, Hundredths((double)_gap.Value));
			int pages = QrPrint.Pages((int)_copies.Value, grid);
			_plan.Text = (grid.Columns * grid.Rows == 0 ? "Too large for the paper inside the margins. "
				: $"{grid.Columns * grid.Rows} on a page ({grid.Columns} x {grid.Rows}), {pages} page{(pages == 1 ? "" : "s")} of {settings.PaperSize.PaperName}. ")
				+ size;
		}
		catch (InvalidPrinterException)
		{
			_plan.Text = "No printer is set up. " + size;
		}
	}

	private void PrintPage(object? sender, PrintPageEventArgs e)
	{
		var g = e.Graphics!;
		g.PageUnit = GraphicsUnit.Pixel;
		float dpiX = g.DpiX, dpiY = g.DpiY;
		var margin = e.MarginBounds;    // hundredths of an inch, from the paper's edge
		float hardX = e.PageSettings.HardMarginX, hardY = e.PageSettings.HardMarginY;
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
		int columns = (int)((area.Width + gapX) / (cell.Width + gapX)), rows = (int)((area.Height + gapY) / (cell.Height + gapY));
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
