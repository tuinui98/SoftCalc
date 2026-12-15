// QrPrintDialog.cs - Print... of the QR window: copies of the code in a grid (round 6, owner 2026-12-15)
//
// Copies, the width of each picture in centimetres (frame and text
// included), and Each copy looks different: another mask a copy
// (Logic/QrPrint.cs). Preview shows the pages; Print... picks the printer
// and its paper. The style of the window is used. The choices are kept.

using System.Drawing.Printing;
using SoftCalc.Logic;
using SoftCalc.Persistence;

namespace SoftCalc.UI;

internal sealed class QrPrintDialog : Form
{
	private const float GapMm = 5;

	private readonly string _text;
	private readonly QrOptions _options;
	private readonly QrStyle _style;
	private readonly Image? _logo;
	private readonly string? _caption;
	private readonly QrPrefs _prefs;
	private readonly NumericUpDown _copies = new() { Minimum = 1, Maximum = 500, Width = 70 };
	private readonly NumericUpDown _width = new() { Minimum = 1.5m, Maximum = 25, DecimalPlaces = 1, Increment = 0.5m, Width = 70 };
	private readonly CheckBox _differ = new() { Text = "Each copy looks &different (another mask)", AutoSize = true };
	private readonly Label _plan = new() { AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new Padding(3, 8, 3, 4) };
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
		_copies.Value = Math.Clamp(prefs.PrintCopies, 1, 500);
		_width.Value = Math.Clamp((decimal)prefs.PrintCm, _width.Minimum, _width.Maximum);
		_differ.Checked = prefs.PrintDiffer;
		var table = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Dock = DockStyle.Fill };
		table.Controls.Add(new Label { Text = "&Copies", AutoSize = true, Anchor = AnchorStyles.Left });
		table.Controls.Add(_copies);
		table.Controls.Add(new Label { Text = "&Width (cm)", AutoSize = true, Anchor = AnchorStyles.Left });
		table.Controls.Add(_width);
		table.Controls.Add(_differ);
		table.SetColumnSpan(_differ, 2);
		table.Controls.Add(_plan);
		table.SetColumnSpan(_plan, 2);
		var preview = new Button { Text = "Pre&view...", AutoSize = true };
		var print = new Button { Text = "&Print...", AutoSize = true };
		var close = new Button { Text = "Close", AutoSize = true, DialogResult = DialogResult.Cancel };
		var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
		buttons.Controls.AddRange(new Control[] { close, print, preview });
		table.Controls.Add(buttons);
		table.SetColumnSpan(buttons, 2);
		Controls.Add(table);
		CancelButton = close;
		var tips = new ToolTip();
		tips.SetToolTip(_width, "Each picture's width on paper, its frame and text included");
		tips.SetToolTip(_differ, "The same text, codes that do not look the same: Auto's mask first, then the others; past eight they repeat");
		_copies.ValueChanged += (_, _) => Changed();
		_width.ValueChanged += (_, _) => Changed();
		_differ.CheckedChanged += (_, _) => Changed();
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
	}

	// The choices kept, and how many pages they take on the printer's paper
	private void Changed()
	{
		_prefs.PrintCopies = (int)_copies.Value;
		_prefs.PrintCm = (double)_width.Value;
		_prefs.PrintDiffer = _differ.Checked;
		var made = QrCode.Make(_text, _options);
		if (made.Code is not { } code)
		{
			_plan.Text = made.Error ?? "";
			return;
		}
		try
		{
			var settings = _document.DefaultPageSettings;
			var bounds = settings.Bounds;
			var margins = settings.Margins;
			var area = new Size(bounds.Width - margins.Left - margins.Right, bounds.Height - margins.Top - margins.Bottom);
			var unit = QrArt.Layout(code, _style, _caption, 1, Point.Empty).Whole.Size;
			float width = (float)_width.Value / 2.54f * 100;    // hundredths of an inch
			var cell = new Size((int)width, (int)(width * unit.Height / unit.Width));
			var grid = QrPrint.Grid(area, cell, (int)(GapMm / 25.4f * 100));
			int pages = QrPrint.Pages((int)_copies.Value, grid);
			_plan.Text = grid.Columns * grid.Rows == 0 ? "Too wide for the paper"
				: $"{grid.Columns * grid.Rows} on a page ({grid.Columns} x {grid.Rows}), {pages} page{(pages == 1 ? "" : "s")} of {settings.PaperSize.PaperName}";
		}
		catch (InvalidPrinterException)
		{
			_plan.Text = "No printer is set up";
		}
	}

	private void PrintPage(object? sender, PrintPageEventArgs e)
	{
		var g = e.Graphics!;
		g.PageUnit = GraphicsUnit.Pixel;
		float dpiX = g.DpiX, dpiY = g.DpiY;
		var margin = e.MarginBounds;    // hundredths of an inch, from the paper's edge
		float hardX = e.PageSettings.HardMarginX, hardY = e.PageSettings.HardMarginY;
		var area = new Rectangle((int)((margin.X - hardX) * dpiX / 100), (int)((margin.Y - hardY) * dpiY / 100),
			(int)(margin.Width * dpiX / 100), (int)(margin.Height * dpiY / 100));
		if (_codes.Count == 0)
		{
			e.HasMorePages = false;
			return;
		}
		var unit = QrArt.Layout(_codes[0], _style, _caption, 1, Point.Empty).Whole.Size;
		int scale = Math.Max(1, (int)((float)_width.Value / 2.54f * dpiX / unit.Width));
		var cell = new Size(unit.Width * scale, unit.Height * scale);
		int gap = (int)(GapMm / 25.4f * dpiX);
		var grid = QrPrint.Grid(area.Size, cell, gap);
		if (grid.Columns * grid.Rows == 0)
		{
			e.HasMorePages = false;
			return;
		}
		int used = grid.Columns * cell.Width + (grid.Columns - 1) * gap;
		area.X += (area.Width - used) / 2;    // the grid centred across the page
		var canvas = new GdiCanvas(g);
		for (int row = 0; row < grid.Rows && _next < _codes.Count; row++)
		{
			for (int column = 0; column < grid.Columns && _next < _codes.Count; column++)
			{
				var origin = new Point(area.X + column * (cell.Width + gap), area.Y + row * (cell.Height + gap));
				var code = _codes[_next++];
				QrArt.Draw(canvas, code, _style, _logo, _caption, QrArt.Layout(code, _style, _caption, scale, origin));
			}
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
