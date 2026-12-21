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
// Print several... of the Saved tab (owner 2026-12-21): kept codes on one
// sheet, each its copies and its own style; the code itself the same size
// for all, a cell as large as the largest picture, a smaller one centred.

using System.Drawing.Printing;
using SoftCalc.Logic;
using SoftCalc.Persistence;

namespace SoftCalc.UI;

/// <summary>A code to print: the window's, or a kept one with its own style.</summary>
internal sealed record QrPrintSource(string Name, string Text, QrOptions Options, QrStyle Style, Image? Logo, QrWords? Caption);

internal sealed class QrPrintDialog : Form
{
	private const int DrawScale = 100;    // layout units a module, before the page's scaling

	private readonly QrPrintSource[] _sources;
	private readonly bool _several;    // kept codes, each its copies
	private readonly NumericUpDown[] _counts;    // copies of each kept code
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
	private readonly QrMade[] _made;    // each code as chosen: the texts do not change here
	private Size? _paper;    // the paper in hundredths of an inch, portrait; read once, as a driver can take seconds
	private string _paperName = "";
	private string? _noPrinter;
	private List<(QrCode Code, int Source)> _codes = new();
	private int _next;    // the first code of the page being printed

	public QrPrintDialog(string text, QrOptions options, QrStyle style, Image? logo, QrWords? caption, QrPrefs prefs)
		: this(new[] { new QrPrintSource("", text, options, style, logo, caption) }, false, prefs)
	{
	}

	public QrPrintDialog(IReadOnlyList<QrPrintSource> sources, bool several, QrPrefs prefs)
	{
		_sources = sources.ToArray();
		_several = several;
		_prefs = prefs;
		_made = _sources.Select(s => QrCode.Make(s.Text, s.Options)).ToArray();
		_counts = _sources.Select(_ => new NumericUpDown { Minimum = 0, Maximum = 500, Width = 60, Value = 1 }).ToArray();
		Text = several ? "Print Saved QR Codes" : "Print QR Codes";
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
		_differ.Enabled = _sources.Any(s => s.Options.IsQr);    // round B: a barcode has no masks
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
		if (several)
		{
			// a copies box by each kept code's name, in the list's order
			var list = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Margin = new Padding(0) };
			for (int i = 0; i < _sources.Length; i++)
			{
				list.Controls.Add(_counts[i]);
				list.Controls.Add(new Label { Text = (_made[i].Code == null ? "(does not make) " : "") + _sources[i].Name.Replace("&", "&&"),
					AutoSize = true, Anchor = AnchorStyles.Left, MaximumSize = new Size(300, 0) });
			}
			var scroll = new Panel { AutoScroll = true, Width = 380, Height = Math.Min(220, list.PreferredSize.Height + 4), Margin = new Padding(0, 0, 0, 4) };
			scroll.Controls.Add(list);
			Whole(new Label { Text = "&Copies of each (0 leaves it out), each with its own style:", AutoSize = true });
			Whole(scroll);
			Row("Code &size (cm)", _width);
		}
		else
		{
			Row("&Copies", _copies);
			Row(_sources[0].Options.IsQr ? "&QR size (cm)" : "Code &width (cm)", _width);
		}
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
		foreach (var box in new[] { _copies, _width, _gap }.Concat(_margins).Concat(_counts))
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
			_codes = new();
			for (int i = 0; i < _sources.Length; i++)
			{
				if (_made[i].Code != null && Copies(i) > 0)
				{
					var source = _sources[i];
					_codes.AddRange(QrPrint.Codes(source.Text, source.Options, Copies(i), _differ.Checked && source.Options.IsQr)
						.Select(code => (code, i)));
				}
			}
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
			// a PDF printer offers the document's name: dated as the web's (owner 2026-12-21)
			_document.DocumentName = $"SoftCalc-qr-{(_several ? "codes-" : "")}{DateTime.Now:yyyy-MM-dd-HHmmss}";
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
		if (!_several)
		{
			_prefs.PrintCopies = (int)_copies.Value;
		}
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
		if (!_several && _made[0].Code == null)
		{
			_plan.Text = _made[0].Error ?? "";
			return;
		}
		int total = Enumerable.Range(0, _sources.Length).Where(i => _made[i].Code != null).Sum(Copies);
		if (total == 0)
		{
			_plan.Text = "Give a code one copy or more.";
			return;
		}
		var picture = Cell();
		var first = _sources[0];
		string size = _several
			? $"{total} cop{(total == 1 ? "y" : "ies")} of {Enumerable.Range(0, _sources.Length).Count(i => _made[i].Code != null && Copies(i) > 0)} codes."
				+ $" Each cell (the largest picture) {picture.Width:0.0} x {picture.Height:0.0} cm."
			: $"Each picture {picture.Width:0.0} x {picture.Height:0.0} cm with its quiet zone"
				+ (first.Style.Frame != "none" ? ", frame" : "") + (first.Caption?.Empty == false ? " and text" : "") + ".";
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
		int pages = QrPrint.Pages(total, grid);
		_plan.Text = (grid.Columns * grid.Rows == 0 ? "Too large for the paper inside the margins. "
			: $"{grid.Columns * grid.Rows} on a page ({grid.Columns} x {grid.Rows}), {pages} page{(pages == 1 ? "" : "s")} of {_paperName}. ")
			+ size;
	}

	private static SizeF Hundredths(SizeF cm) => new(cm.Width / 2.54f * 100, cm.Height / 2.54f * 100);

	private int Copies(int source) => _several ? (int)_counts[source].Value : (int)_copies.Value;

	// A code's whole picture in cm at the size asked
	private SizeF PictureOf(QrCode code, int source) =>
		QrPrint.PictureCm(code, _sources[source].Style, _sources[source].Caption, (double)_width.Value);

	// The cell: as large as the largest picture to print
	private SizeF Cell()
	{
		var cell = SizeF.Empty;
		for (int i = 0; i < _sources.Length; i++)
		{
			if (_made[i].Code is { } code && Copies(i) > 0)
			{
				var picture = PictureOf(code, i);
				cell = new SizeF(Math.Max(cell.Width, picture.Width), Math.Max(cell.Height, picture.Height));
			}
		}
		return cell;
	}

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
		var picture = Cell();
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
		var canvas = new GdiCanvas(g, scaled: true);
		for (int i = 0; i < onPage; i++)
		{
			var (code, index) = _codes[_next++];
			var source = _sources[index];
			// its own picture, centred in the cell (several kept codes differ in size)
			var own = PictureOf(code, index);
			var size = new SizeF(own.Width / 2.54f * dpiX, own.Height / 2.54f * dpiY);
			var layout = QrArt.Layout(code, source.Style, source.Caption, DrawScale, Point.Empty);
			float factor = size.Width / layout.Whole.Width;
			var state = g.Save();
			g.TranslateTransform(area.X + i % columns * (cell.Width + gapX) + (cell.Width - size.Width) / 2,
				area.Y + i / columns * (cell.Height + gapY) + (cell.Height - size.Height) / 2);
			g.ScaleTransform(factor, factor);
			QrArt.Draw(canvas, code, source.Style, source.Logo, source.Caption, layout);
			g.Restore(state);
		}
		// the guides over the pictures: a picture's own ground would hide them (owner 2026-12-21)
		Guides(g, area.Location, cell, new SizeF(gapX, gapY), usedColumns, usedRows, onPage, dpiX);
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
