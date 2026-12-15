// QrWindow.Icons.cs - The Icons tab of the QR window: decorations (round 8, owner 2026-12-15)
//
// 100 Phosphor icons, fill or line (Logic/QrIconSet.cs): drag one onto the
// picture, or click it to add it at the next free corner; a picture file
// dropped on the frame (or Picture file...) is a decoration too. A
// decoration never sits on the code: dropped there, it moves out past
// the nearest side. On the picture: drag to move, the wheel to size,
// right-click for its colour, front, or to remove it. A colour dragged
// onto one colours it. Icons take the frame's colour until given one.

using SoftCalc.Logic;

namespace SoftCalc.UI;

internal sealed partial class QrWindow
{
	private const string IconFormat = "SoftCalc.QrIcon";    // a dragged icon's key, "fill/wifi"

	private readonly TabPage _iconsTab = new("Icons");
	private readonly RadioButton _fill = new() { Text = "&Filled", AutoSize = true, Checked = true };
	private readonly RadioButton _line = new() { Text = "L&ine", AutoSize = true };
	private readonly NumericUpDown _iconSize = new() { Minimum = 4, Maximum = 60, Value = 15, Width = 48 };
	private readonly FlowLayoutPanel _iconGrid = new() { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(2) };

	private Control IconsColumn()
	{
		var tips = new ToolTip();
		//==================================================================
		//  BLOCK 1 — Options : weight, size, a picture file, remove all
		//==================================================================
		var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, Padding = new Padding(4) };
		var picture = new Button { Text = "&Picture file...", AutoSize = true };
		var clear = new Button { Text = "Remove &all", AutoSize = true };
		top.Controls.AddRange(new Control[]
		{
			_fill, _line, new Label { Text = "Size", AutoSize = true, Margin = new Padding(8, 7, 0, 0) }, _iconSize,
			new Label { Text = "%", AutoSize = true, Margin = new Padding(0, 7, 0, 0) }, picture, clear,
		});
		var hint = new Label
		{
			Dock = DockStyle.Bottom, AutoSize = true, ForeColor = SystemColors.GrayText, Padding = new Padding(4),
			MaximumSize = new Size(330, 0),
			Text = "Drag an icon onto the frame, or click it. On the picture: drag to move, the wheel to size, right-click for"
				+ " colour or remove. Give it room: Space in the Style tab.",
		};
		tips.SetToolTip(_iconSize, "A new decoration's width, a share of the code's");
		tips.SetToolTip(picture, "A picture as a decoration; a picture file dropped on the frame too");
		tips.SetToolTip(clear, "Take every decoration off");
		_fill.CheckedChanged += (_, _) => FillIconGrid();
		picture.Click += (_, _) =>
		{
			using var dialog = new OpenFileDialog
			{
				Title = "Decoration", Filter = "Pictures (*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.ico)|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.ico|All files (*.*)|*.*",
			};
			if (dialog.ShowDialog(this) == DialogResult.OK && QrImages.Get(dialog.FileName) != null)
			{
				AddSticker(new QrSticker { Image = dialog.FileName, Size = (double)_iconSize.Value / 100 }, null);
			}
		};
		clear.Click += (_, _) =>
		{
			_prefs.Style.Stickers.Clear();
			StyleChanged();
		};
		// end BLOCK 1
		FillIconGrid();
		var panel = new Panel { Dock = DockStyle.Fill };
		panel.Controls.Add(_iconGrid);
		panel.Controls.Add(hint);
		panel.Controls.Add(top);
		return panel;
	}

	// The 100 icons in the weight picked, to click or drag
	private void FillIconGrid()
	{
		var tips = new ToolTip();
		_iconGrid.SuspendLayout();
		foreach (Control old in _iconGrid.Controls)
		{
			old.Dispose();
		}
		_iconGrid.Controls.Clear();
		string weight = _fill.Checked ? "fill" : "regular";
		foreach (string name in QrIconSet.Names)
		{
			string key = weight + "/" + name;
			if (QrIconSet.Text(key) is not { } svg)
			{
				continue;
			}
			var tile = new PictureBox
			{
				Size = new Size(30, 30), Margin = new Padding(1), SizeMode = PictureBoxSizeMode.CenterImage, Cursor = Cursors.Hand,
				Image = SvgIcon.FromText(svg, 22, SystemColors.ControlText),
			};
			tips.SetToolTip(tile, name);
			var down = Point.Empty;
			tile.MouseDown += (_, e) => down = e.Location;
			tile.MouseMove += (_, e) =>
			{
				var drag = SystemInformation.DragSize;
				if (e.Button == MouseButtons.Left && (Math.Abs(e.X - down.X) > drag.Width || Math.Abs(e.Y - down.Y) > drag.Height))
				{
					tile.DoDragDrop(new DataObject(IconFormat, key), DragDropEffects.Copy);
				}
			};
			tile.Click += (_, _) => AddSticker(new QrSticker { Icon = key, Size = (double)_iconSize.Value / 100 }, null);
			_iconGrid.Controls.Add(tile);
		}
		_iconGrid.ResumeLayout();
	}

	// A decoration at a point on the picture, or (null) at the next of the frame's corners and sides
	private void AddSticker(QrSticker sticker, Point? at)
	{
		if (_view.Code is not { } code || _view.Current is not { } layout)
		{
			return;
		}
		if (_prefs.Style.Stickers.Count >= QrStyle.MaxStickers)
		{
			_info.Text = $"{QrStyle.MaxStickers} decorations at most";
			return;
		}
		PointF centre;
		if (at is { } point)
		{
			centre = point;
		}
		else
		{
			(double X, double Y)[] spots = { (0, 0), (1, 0), (0, 1), (1, 1), (0.5, 0), (0.5, 1), (0, 0.5), (1, 0.5) };
			var spot = spots[_prefs.Style.Stickers.Count % spots.Length];
			var whole = layout.Whole;
			centre = new PointF(whole.X + (float)(spot.X * whole.Width), whole.Y + (float)(spot.Y * whole.Height));
		}
		_prefs.Style.Stickers.Add(QrArt.Place(sticker, layout, code.Size, centre));
		StyleChanged();
	}

	private void ShowStickerMenu(int index, Point at)
	{
		var stickers = _prefs.Style.Stickers;
		if (index < 0 || index >= stickers.Count)
		{
			return;
		}
		var menu = new ContextMenuStrip();
		void Set(QrSticker changed)
		{
			stickers[index] = changed;
			StyleChanged();
		}
		var sticker = stickers[index];
		if (sticker.Icon.Length > 0)
		{
			menu.Items.Add("&Colour...", null, (_, _) =>
			{
				using var dialog = new ColorDialog
				{
					Color = QrStyle.ColorOf(sticker.Color.Length > 0 ? sticker.Color : _prefs.Style.FrameColor), FullOpen = true,
				};
				if (dialog.ShowDialog(this) == DialogResult.OK)
				{
					Set(sticker with { Color = QrStyle.Hex(dialog.Color) });
				}
			});
			menu.Items.Add("The &frame's colour", null, (_, _) => Set(sticker with { Color = "" }));
			string other = sticker.Icon.StartsWith("fill/", StringComparison.Ordinal)
				? "regular/" + sticker.Icon[5..] : "fill/" + sticker.Icon[(sticker.Icon.IndexOf('/') + 1)..];
			menu.Items.Add(other.StartsWith("fill/", StringComparison.Ordinal) ? "F&illed" : "L&ine", null,
				(_, _) => Set(sticker with { Icon = other }));
		}
		menu.Items.Add("To the f&ront", null, (_, _) =>
		{
			stickers.RemoveAt(index);
			stickers.Add(sticker);
			StyleChanged();
		});
		menu.Items.Add(new ToolStripSeparator());
		menu.Items.Add("&Remove", null, (_, _) =>
		{
			stickers.RemoveAt(index);
			StyleChanged();
		});
		menu.Show(_view, at);
	}
}
