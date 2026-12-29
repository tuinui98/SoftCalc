// QrWindow.Style.cs - The Style tab of the QR window (round 5, owner 2026-12-15)
//
// A ready colour set, the six colours (click to pick, or drag a colour onto
// the code, where the part under the mouse takes it), dot and corner shapes,
// a logo (a file, or one dropped on the code while this tab is open; Auto
// level then takes H), a frame and a caption (typed, or from what the code
// holds). The code on screen, Copy image and Save as image all use it. A
// styled code is read back by ZXing; the info line says when it does not
// read. The style is kept in the settings.
//
// Round 8 (owner 2026-12-15): a text above and below (two lines each, typed
// or from the code), a font with bold and italic, a size (Auto or a share of
// the code's width), the space round the frame, and an icon for the code's
// kind beside the text below. Decorations: the Icons tab (QrWindow.Icons.cs).

using SoftCalc.Logic;

namespace SoftCalc.UI;

internal sealed partial class QrWindow
{
	private const string ColourFormat = "SoftCalc.QrColour";    // a dragged colour, #RRGGBB

	private readonly TabControl _tabs = new() { Dock = DockStyle.Right, Width = 344 };
	private readonly TabPage _styleTab = new("Style");
	private readonly ComboBox _palette = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
	private readonly ComboBox _dots = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill,
		Items = { "Square", "Rounded", "Circle" } };
	private readonly ComboBox _corners = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill,
		Items = { "Square", "Rounded", "Circle" } };
	private readonly ComboBox _frame = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill,
		Items = { "None", "Line", "Rounded", "Thick" } };
	private readonly TextBox _caption = new() { Dock = DockStyle.Fill, Multiline = true, AcceptsReturn = true, Height = 38 };
	private readonly CheckBox _captionFromCode = new() { Text = "From the &code", AutoSize = true };
	private readonly TextBox _topCaption = new() { Dock = DockStyle.Fill, Multiline = true, AcceptsReturn = true, Height = 38 };
	private readonly CheckBox _topFromCode = new() { Text = "From the code", AutoSize = true };
	private readonly Button _font = new() { AutoSize = true };
	private readonly ComboBox _textSize = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 70 };
	private readonly NumericUpDown _space = new() { Minimum = 2, Maximum = 10, Width = 48 };
	private readonly CheckBox _kindIcon = new() { Text = "Icon of the code's &kind by the text below", AutoSize = true };
	private readonly CheckBox _turned = new() { Text = "Tur&n a barcode 90°", AutoSize = true };
	private Control? _logoRow;
	private static readonly int[] TextSizes = { 0, 4, 5, 6, 8, 10, 12, 15, 20 };
	private readonly NumericUpDown _logoSize = new() { Minimum = 10, Maximum = 30, Width = 48 };
	private readonly Label _logoName = new() { AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new Padding(3, 7, 3, 0) };
	private readonly Dictionary<string, Swatch> _swatches = new();
	private Image? _logo;    // the logo's picture, read from its file
	private string? _styleWarning;    // the styled code does not read, or its colours are hard to read
	private bool _styling;    // the controls set from the style, not by the user

	// The six colours: their names in the style and on screen, and the part of the picture each colours
	private static readonly (string Part, string Label)[] Parts =
	{
		("dot", "Dots"), ("corner", "Corners"), ("background", "Background"),
		("frame", "Frame"), ("outside", "Outside"), ("caption", "Text"),
	};

	private static readonly Color[] Spares =
	{
		Color.Black, Color.White, Color.DimGray, Color.Firebrick, Color.DarkOrange, Color.Goldenrod,
		Color.ForestGreen, Color.Teal, Color.RoyalBlue, Color.Navy, Color.Purple, Color.MediumVioletRed,
	};

	//==================================================================
	//  The settings column: Code and Style tabs
	//==================================================================
	private Control SettingsTabs()
	{
		var code = CodeColumn();
		code.Dock = DockStyle.Fill;
		var codeTab = new TabPage("Code");
		codeTab.Controls.Add(code);
		_styleTab.Controls.Add(StyleColumn());
		_iconsTab.Controls.Add(IconsColumn());
		_savedTab.Controls.Add(SavedColumn());
		_tabs.TabPages.Add(codeTab);
		_tabs.TabPages.Add(_styleTab);
		_tabs.TabPages.Add(_iconsTab);
		_tabs.TabPages.Add(_savedTab);
		_view.StickersChanged += ShowStyled;
		_view.StickerMenu += ShowStickerMenu;
		_view.AllowDrop = true;
		_view.DragEnter += (_, e) => e.Effect = e.Data == null ? DragDropEffects.None
			: e.Data.GetDataPresent(ColourFormat) || e.Data.GetDataPresent(IconFormat) ? DragDropEffects.Copy
			: e.Data.GetDataPresent(DataFormats.FileDrop) || e.Data.GetDataPresent(DataFormats.Bitmap) ? DragDropEffects.Copy
			: DragDropEffects.None;
		_view.DragDrop += (_, e) => DroppedOnCode(e);
		return _tabs;
	}

	private Control StyleColumn()
	{
		var tips = new ToolTip();
		var style = _prefs.Style;
		var panel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, AutoScroll = true, Padding = new Padding(6) };
		panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
		void Row(string label, Control control)
		{
			panel.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left });
			panel.Controls.Add(control);
		}
		//==================================================================
		//  BLOCK 1 — Colours : a ready set, the six, spares to drag
		//==================================================================
		_palette.Items.Add("(choose a set)");
		foreach (var palette in QrPalette.All)
		{
			_palette.Items.Add(palette.Name);
		}
		_palette.SelectedIndex = 0;
		Row("Colour &set", _palette);
		var colours = new TableLayoutPanel { AutoSize = true, ColumnCount = 4, Dock = DockStyle.Fill, Margin = new Padding(0, 4, 0, 4) };
		foreach (var (part, label) in Parts)
		{
			var swatch = new Swatch { Margin = new Padding(3, 3, 2, 3) };
			swatch.Click += (_, _) => PickColour(part);
			swatch.ColourDropped += hex => SetColour(part, hex);
			tips.SetToolTip(swatch, $"{label}: click to pick a colour, or drag it onto the code");
			_swatches[part] = swatch;
			colours.Controls.Add(swatch);
			colours.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left });
		}
		panel.Controls.Add(colours);
		panel.SetColumnSpan(colours, 2);
		var spares = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true, Margin = new Padding(0) };
		foreach (var colour in Spares)
		{
			var swatch = new Swatch { Colour = colour, Width = 20, Height = 20, Margin = new Padding(1) };
			tips.SetToolTip(swatch, "Drag onto the code: the part under the mouse takes the colour; or onto a colour above");
			spares.Controls.Add(swatch);
		}
		panel.Controls.Add(spares);
		panel.SetColumnSpan(spares, 2);
		// end BLOCK 1

		//==================================================================
		//  BLOCK 2 — Shapes, logo, frame, caption
		//==================================================================
		Row("&Dots", _dots);
		Row("Co&rners", _corners);
		var logoRow = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true, Margin = new Padding(0) };
		var pickLogo = new Button { Text = "&Logo...", AutoSize = true };
		var removeLogo = new Button { Text = "&Remove", AutoSize = true };
		logoRow.Controls.AddRange(new Control[] { pickLogo, removeLogo, _logoSize, new Label { Text = "%", AutoSize = true, Margin = new Padding(0, 7, 0, 0) }, _logoName });
		Row("Logo", logoRow);
		_logoRow = logoRow;
		Row("&Frame", _frame);
		var spaceRow = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0) };
		spaceRow.Controls.AddRange(new Control[] { _space, new Label { Text = "modules round the frame", AutoSize = true, Margin = new Padding(0, 7, 0, 0) } });
		Row("&Space", spaceRow);
		panel.Controls.Add(new Label());
		panel.Controls.Add(_turned);
		Row("Text &above", _topCaption);
		panel.Controls.Add(new Label());
		panel.Controls.Add(_topFromCode);
		Row("&Text below", _caption);
		panel.Controls.Add(new Label());
		panel.Controls.Add(_captionFromCode);
		_textSize.Items.AddRange(TextSizes.Select(size => (object)(size == 0 ? "Auto" : $"{size}%")).ToArray());
		var fontRow = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0), WrapContents = true };
		var autoFont = new Button { Text = "A&uto", AutoSize = true };
		fontRow.Controls.AddRange(new Control[] { _font, autoFont, _textSize });
		Row("F&ont", fontRow);
		panel.Controls.Add(new Label());
		panel.Controls.Add(_kindIcon);
		var reset = new Button { Text = "Plain st&yle", AutoSize = true, Anchor = AnchorStyles.Left };
		panel.Controls.Add(new Label());
		panel.Controls.Add(reset);
		tips.SetToolTip(_dots, "The data modules' shape");
		tips.SetToolTip(_corners, "The three corner squares' shape: a scanner finds the code by them");
		tips.SetToolTip(pickLogo, "A picture in the middle of the code; a picture dropped on the code while this tab is open too."
			+ " Auto level takes H then, so 30% of the code can be covered");
		tips.SetToolTip(_logoSize, "The logo's width, a share of the code's");
		tips.SetToolTip(_frame, "A border round the code, with a margin outside it");
		tips.SetToolTip(_caption, "Under the code; two lines at most (Enter for the second)");
		tips.SetToolTip(_topCaption, "Above the code; two lines at most (Enter for the second)");
		tips.SetToolTip(_font, "The texts' font, bold and italic");
		tips.SetToolTip(autoFont, "Segoe UI bold (Leelawadee UI for Thai)");
		tips.SetToolTip(_textSize, "The letters' height, a share of the code's width; Auto: as large as fits."
			+ " A set size shrinks when a line would not fit");
		tips.SetToolTip(_space, "Room outside the frame, for decorations (Icons tab); without a frame, the ground round the code");
		tips.SetToolTip(_kindIcon, "A Wi-Fi, phone, mail, map pin... icon before the text below, by what the code holds");
		tips.SetToolTip(_turned, "A 1D or 2D code drawn a quarter turn, its bars across; the texts stay level");
		tips.SetToolTip(_captionFromCode, "The line from what the code holds: a network's name, a PromptPay payee and amount, a link's site");
		tips.SetToolTip(reset, "Black on white, square, no logo, frame or text");
		// end BLOCK 2

		//==================================================================
		//  BLOCK 3 — Events
		//==================================================================
		ShowStyle();
		_palette.SelectedIndexChanged += (_, _) =>
		{
			if (_styling || _palette.SelectedIndex <= 0)
			{
				return;
			}
			QrPalette.All[_palette.SelectedIndex - 1].ApplyTo(_prefs.Style);
			StyleChanged();
		};
		_dots.SelectedIndexChanged += (_, _) => Change(s => s.Dots = QrStyle.Shapes[_dots.SelectedIndex]);
		_corners.SelectedIndexChanged += (_, _) => Change(s => s.Corners = QrStyle.Shapes[_corners.SelectedIndex]);
		_frame.SelectedIndexChanged += (_, _) => Change(s => s.Frame = QrStyle.Frames[_frame.SelectedIndex]);
		_caption.TextChanged += (_, _) => Change(s => s.Caption = _caption.Text);
		_captionFromCode.CheckedChanged += (_, _) => Change(s => s.CaptionFromCode = _captionFromCode.Checked);
		_topCaption.TextChanged += (_, _) => Change(s => s.TopCaption = _topCaption.Text);
		_topFromCode.CheckedChanged += (_, _) => Change(s => s.TopFromCode = _topFromCode.Checked);
		_textSize.SelectedIndexChanged += (_, _) => Change(s => s.TextPercent = TextSizes[Math.Max(0, _textSize.SelectedIndex)]);
		_space.ValueChanged += (_, _) => Change(s => s.Space = (int)_space.Value);
		_kindIcon.CheckedChanged += (_, _) => Change(s => s.KindIcon = _kindIcon.Checked);
		_turned.CheckedChanged += (_, _) =>
		{
			if (!_styling)
			{
				_prefs.Style.Turned = _turned.Checked;
				Redraw();
			}
		};
		autoFont.Click += (_, _) => Change(s =>
		{
			s.Font = "";
			s.Bold = true;
			s.Italic = false;
		});
		_font.Click += (_, _) =>
		{
			var style = _prefs.Style;
			using var current = new Font(style.Font.Length > 0 ? style.Font : "Segoe UI", 12,
				(style.Bold ? FontStyle.Bold : 0) | (style.Italic ? FontStyle.Italic : 0));
			using var dialog = new FontDialog { Font = current, ShowEffects = false, AllowVerticalFonts = false, FontMustExist = true };
			if (dialog.ShowDialog(this) == DialogResult.OK)
			{
				Change(s =>
				{
					s.Font = dialog.Font.FontFamily.Name;
					s.Bold = dialog.Font.Bold;
					s.Italic = dialog.Font.Italic;
				});
			}
		};
		_logoSize.ValueChanged += (_, _) => Change(s => s.LogoPercent = (int)_logoSize.Value);
		pickLogo.Click += (_, _) =>
		{
			using var dialog = new OpenFileDialog
			{
				Title = "Logo", Filter = "Pictures (*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.ico)|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.ico|All files (*.*)|*.*",
			};
			if (dialog.ShowDialog(this) == DialogResult.OK)
			{
				SetLogo(dialog.FileName);
			}
		};
		removeLogo.Click += (_, _) => SetLogo("");
		reset.Click += (_, _) =>
		{
			_prefs.Style = new QrStyle();
			LoadLogo();
			ShowStyle();
			Redraw();
		};
		LoadLogo();
		ShowStyleFor(_isQr.Checked);
		// end BLOCK 3
		return panel;
	}

	// A barcode (round B): its bars square, no corners or logo; a turn for it only
	private void ShowStyleFor(bool qr)
	{
		_dots.Enabled = _corners.Enabled = qr;
		if (_logoRow != null)
		{
			_logoRow.Enabled = qr;
		}
		_turned.Enabled = !qr;
	}

	// The controls as the style says
	private void ShowStyle()
	{
		var style = _prefs.Style;
		_styling = true;
		_palette.SelectedIndex = 0;
		_dots.SelectedIndex = Array.IndexOf(QrStyle.Shapes, style.Dots);
		_corners.SelectedIndex = Array.IndexOf(QrStyle.Shapes, style.Corners);
		_frame.SelectedIndex = Array.IndexOf(QrStyle.Frames, style.Frame);
		if (_caption.Text != style.Caption.ReplaceLineEndings("\r\n"))
		{
			_caption.Text = style.Caption.ReplaceLineEndings("\r\n");
		}
		_captionFromCode.Checked = style.CaptionFromCode;
		_caption.Enabled = !style.CaptionFromCode;
		if (_topCaption.Text != style.TopCaption.ReplaceLineEndings("\r\n"))
		{
			_topCaption.Text = style.TopCaption.ReplaceLineEndings("\r\n");
		}
		_topFromCode.Checked = style.TopFromCode;
		_topCaption.Enabled = !style.TopFromCode;
		_font.Text = (style.Font.Length > 0 ? style.Font : "Auto") + (style.Bold ? ", bold" : "") + (style.Italic ? ", italic" : "");
		_textSize.SelectedIndex = Math.Max(0, Array.IndexOf(TextSizes, style.TextPercent));
		_space.Value = style.Space;
		_kindIcon.Checked = style.KindIcon;
		_turned.Checked = style.Turned;
		_logoSize.Value = style.LogoPercent;
		_logoName.Text = style.Logo.Length == 0 ? "" : Path.GetFileName(style.Logo);
		foreach (var (part, _) in Parts)
		{
			_swatches[part].Colour = QrStyle.ColorOf(ColourOf(part));
		}
		_styling = false;
	}

	private void Change(Action<QrStyle> change)
	{
		if (_styling)
		{
			return;
		}
		change(_prefs.Style);
		_caption.Enabled = !_prefs.Style.CaptionFromCode;
		_topCaption.Enabled = !_prefs.Style.TopFromCode;
		StyleChanged();
	}

	private void StyleChanged()
	{
		ShowStyle();
		ShowStyled();
	}

	private string ColourOf(string part)
	{
		var s = _prefs.Style;
		return part switch
		{
			"dot" => s.DotColor, "corner" => s.CornerColor, "background" => s.Background,
			"frame" => s.FrameColor, "outside" => s.Outside, _ => s.TextColor,
		};
	}

	private void SetColour(string part, string hex)
	{
		var s = _prefs.Style;
		switch (part)
		{
			case "dot": s.DotColor = hex; break;
			case "corner": s.CornerColor = hex; break;
			case "background": s.Background = hex; break;
			case "frame": s.FrameColor = hex; break;
			case "outside": s.Outside = hex; break;
			default: s.TextColor = hex; break;
		}
		StyleChanged();
	}

	private void PickColour(string part)
	{
		using var dialog = new ColorDialog { Color = QrStyle.ColorOf(ColourOf(part)), FullOpen = true };
		if (dialog.ShowDialog(this) == DialogResult.OK)
		{
			SetColour(part, QrStyle.Hex(dialog.Color));
		}
	}

	private void SetLogo(string path)
	{
		_prefs.Style.Logo = path;
		LoadLogo();
		ShowStyle();
		Redraw();    // Auto level: H with a logo
	}

	// The logo's picture from its file; a file gone or not a picture: no logo
	private void LoadLogo()
	{
		_logo?.Dispose();
		_logo = null;
		string path = _prefs.Style.Logo;
		if (path.Length == 0)
		{
			return;
		}
		try
		{
			using var stream = new MemoryStream(File.ReadAllBytes(path));
			using var read = Image.FromStream(stream);
			_logo = new Bitmap(read);
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or OutOfMemoryException)
		{
			_prefs.Style.Logo = "";
		}
	}

	private void DroppedOnCode(DragEventArgs e)
	{
		var point = _view.PointToClient(new Point(e.X, e.Y));
		if (e.Data?.GetData(ColourFormat) is string hex)
		{
			string part = _view.PartAt(point);
			if (part == "sticker" && _view.Code is { } code && _view.Current is { } layout)
			{
				int at = QrArt.StickerAt(_prefs.Style, layout, point);
				_prefs.Style.Stickers[at] = _prefs.Style.Stickers[at] with { Color = hex };
				StyleChanged();
			}
			else if (part.Length > 0)
			{
				SetColour(part, hex);
			}
			return;
		}
		if (e.Data?.GetData(IconFormat) is string icon)
		{
			AddSticker(new QrSticker { Icon = icon, Size = (double)_iconSize.Value / 100 }, point);
			return;
		}
		if (_tabs.SelectedTab is { } tab && (tab == _styleTab || tab == _iconsTab)
			&& e.Data?.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } files)
		{
			// on the code (Style tab): the logo; elsewhere, or in the Icons tab: a decoration
			bool onCode = _view.Current is { } at && at.Keep.Contains(point);
			if (tab == _styleTab && onCode)
			{
				SetLogo(files[0]);
			}
			else if (QrImages.Get(files[0]) != null)
			{
				AddSticker(new QrSticker { Image = files[0], Size = (double)_iconSize.Value / 100 }, point);
			}
			return;
		}
		ReadDropped(e.Data);
	}

	// No style: the SVG is the plain one, a path of rectangles, crisp at any size
	private bool Plain
	{
		get
		{
			var style = _prefs.Style;
			var plain = new QrStyle();
			return style.Dots == plain.Dots && style.Corners == plain.Corners && style.Frame == plain.Frame && _logo == null
				&& style.DotColor == plain.DotColor && style.CornerColor == plain.CornerColor && style.Background == plain.Background
				&& (_view.Caption?.Empty ?? true) && style.Stickers.Count == 0 && style.Space == plain.Space;
		}
	}

	// The texts above and below the code, and the kind's icon
	private QrWords? Words() => WordsOf(_prefs.Style, _drawn ?? "", _kind, _view.Code);

	// What a text holds, a barcode's by its kind (as the window works it out)
	internal static QrFound? KindOf(string text, QrCode? code) =>
		text.Length == 0 ? null : code is { IsQr: false } ? QrReader.Kind(code.Content ?? text, Enum.Parse<ZXing.BarcodeFormat>(code.Format))
			: QrReader.Kind(text);

	// The texts of a style for a code: typed, or from what the code holds (a kept code's for Print several)
	internal static QrWords? WordsOf(QrStyle style, string text, QrFound? kind, QrCode? code)
	{
		string? top = style.TopFromCode ? FromCode(text, kind, code) : style.TopCaption.Length > 0 ? style.TopCaption : null;
		string? bottom = style.CaptionFromCode ? FromCode(text, kind, code) : style.Caption.Length > 0 ? style.Caption : null;
		if (top == null && bottom == null)
		{
			return null;
		}
		return new QrWords(top, bottom, kind == null ? null : QrIconSet.ForKind(kind.Kind));
	}

	// A text from what the code holds
	private static string? FromCode(string text, QrFound? kind, QrCode? code)
	{
		if (text.Length == 0 || kind == null)
		{
			return null;
		}
		if (code is { IsQr: false } barcode)
		{
			return barcode.Content ?? text;    // a barcode's text under it, its check digit too
		}
		string caption = kind.Kind switch
		{
			QrKind.Wifi when kind.Network != null => "Wi-Fi: " + kind.Network,
			QrKind.Payment when PromptPay.Read(text) is { } pay =>
				"PromptPay " + PromptPay.Shown(pay) + (pay.Amount is { } baht ? $"  {baht:#,0.00} THB" : ""),
			QrKind.Link when Uri.TryCreate(text, UriKind.Absolute, out var uri) => uri.Host,
			QrKind.Phone or QrKind.Email or QrKind.Sms or QrKind.Contact or QrKind.Event or QrKind.Place
				=> QrReader.Brief(text) ?? text.ReplaceLineEndings(" "),
			_ => text.ReplaceLineEndings(" "),
		};
		return caption.Length > 48 ? caption[..47] + "…" : caption;
	}

	// The code on screen with the style, and whether it reads
	private void ShowStyled()
	{
		_view.Style = _prefs.Style;
		_view.Logo = _logo;
		_view.Caption = Words();
		_view.Invalidate();
		_styleWarning = null;
		if (_view.Code is { } code && _drawn != null)
		{
			string? colours = QrArt.ColourWarning(_prefs.Style);
			using var picture = QrArt.Picture(code, _prefs.Style, _logo, _view.Caption, 4);
			string expected = code.Content ?? _drawn;
			bool reads = QrReader.Read(picture, thin: false).Any(found => found.Text == expected || "0" + found.Text == expected);    // an EAN-13 of 0... reads as UPC-A
			_styleWarning = !reads ? "the styled code does not read back: change the style" : colours;
		}
		ShowInfo();
	}

	/// <summary>A colour to click or drag; it takes a colour dropped on it.</summary>
	private sealed class Swatch : Control
	{
		private Color _colour = Color.Black;
		private Point _down;

		public event Action<string>? ColourDropped;

		public Swatch()
		{
			Size = new Size(26, 20);
			Cursor = Cursors.Hand;
			SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
			AllowDrop = true;
			DragEnter += (_, e) => e.Effect = ColourDropped != null && e.Data?.GetDataPresent(ColourFormat) == true
				? DragDropEffects.Copy : DragDropEffects.None;
			DragDrop += (_, e) =>
			{
				if (e.Data?.GetData(ColourFormat) is string hex)
				{
					ColourDropped?.Invoke(hex);
				}
			};
		}

		[System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
		public Color Colour
		{
			get => _colour;
			set
			{
				_colour = value;
				Invalidate();
			}
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			_down = e.Location;
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			var drag = SystemInformation.DragSize;
			if (e.Button == MouseButtons.Left && (Math.Abs(e.X - _down.X) > drag.Width || Math.Abs(e.Y - _down.Y) > drag.Height))
			{
				DoDragDrop(new DataObject(ColourFormat, QrStyle.Hex(_colour)), DragDropEffects.Copy);
			}
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			using var brush = new SolidBrush(_colour);
			e.Graphics.FillRectangle(brush, 0, 0, Width - 1, Height - 1);
			e.Graphics.DrawRectangle(SystemPens.ControlDarkDark, 0, 0, Width - 1, Height - 1);
		}
	}
}
