// QrWindow.Tools.cs - Full screen and reading a screen region (owner 2026-12-16)
//
// Full screen (Ctrl+F or Ctrl+Shift+F; the owner has no free F11, and Ctrl+F
// goes back to a search if one comes): the code as drawn in the window,
// with its style, as large as the screen the window is on allows, on white;
// Esc, Enter, Space, Ctrl+F or a click closes it.
// Screen region (Ctrl+R or Ctrl+Shift+R): this window and the main window go
// see-through, the screens are taken as one picture, and a picker over it
// takes a drag around a code (a click alone, or Read every screen, reads
// them all); the part is read like a clipboard picture. Esc, Cancel or a
// right click cancels. A large banner at the top says so (owner 2026-12-16).

using System.Runtime.InteropServices;
using SoftCalc.Logic;

namespace SoftCalc.UI;

internal sealed partial class QrWindow
{
	//==================================================================
	//  Full screen
	//==================================================================

	private void FullScreen()
	{
		if (_view.Code is not { } code)
		{
			ShowNone("No code to show yet.");
			return;
		}
		using var view = new FullView(code, _prefs.Style, _logo, _view.Caption, Screen.FromControl(this).Bounds);
		view.ShowDialog(this);
	}

	private sealed class FullView : Form
	{
		private readonly QrCode _code;
		private readonly QrStyle _style;
		private readonly Image? _logo;
		private readonly QrWords? _caption;

		public FullView(QrCode code, QrStyle style, Image? logo, QrWords? caption, Rectangle screen)
		{
			_code = code;
			_style = style;
			_logo = logo;
			_caption = caption;
			FormBorderStyle = FormBorderStyle.None;
			StartPosition = FormStartPosition.Manual;
			ShowInTaskbar = false;
			TopMost = true;
			BackColor = Color.White;
			KeyPreview = true;
			Cursor = Cursors.Hand;
			Text = "QR & Barcode - full screen";
			Bounds = screen;
			SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw
				| ControlStyles.UserPaint, true);
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			base.OnKeyDown(e);
			if (e.KeyCode is Keys.Escape or Keys.Enter or Keys.Space
				|| e.KeyData is (Keys.Control | Keys.F) or (Keys.Control | Keys.Shift | Keys.F))
			{
				Close();
			}
		}

		protected override void OnMouseClick(MouseEventArgs e)
		{
			base.OnMouseClick(e);
			Close();
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			e.Graphics.Clear(BackColor);
			var area = ClientRectangle;
			area.Inflate(-area.Height / 20, -area.Height / 20);
			var unit = QrArt.Layout(_code, _style, _caption, 1, Point.Empty).Whole.Size;
			if (unit.Width <= 0 || unit.Height <= 0)
			{
				return;
			}
			int scale = Math.Max(1, Math.Min(area.Width / unit.Width, area.Height / unit.Height));
			var origin = new Point(area.Left + (area.Width - unit.Width * scale) / 2, area.Top + (area.Height - unit.Height * scale) / 2);
			QrArt.Draw(new GdiCanvas(e.Graphics), _code, _style, _logo, _caption, QrArt.Layout(_code, _style, _caption, scale, origin));
		}
	}

	//==================================================================
	//  Reading a screen region
	//==================================================================

	private async void ReadScreen()
	{
		var owner = Owner;
		double mine = Opacity, theirs = owner?.Opacity ?? 1;
		Bitmap shot;
		var bounds = SystemInformation.VirtualScreen;
		try
		{
			Opacity = 0;
			if (owner != null)
			{
				owner.Opacity = 0;
			}
			await Task.Delay(300);    // let the windows fade before the screens are taken
			shot = new Bitmap(bounds.Width, bounds.Height);
			using (var graphics = Graphics.FromImage(shot))
			{
				graphics.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size);
			}
		}
		catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or ArgumentException or ExternalException)
		{
			ShowNone("The screens could not be taken.");
			return;
		}
		finally
		{
			if (owner != null)
			{
				owner.Opacity = theirs;
			}
			Opacity = mine;
		}
		using (shot)
		{
			using var picker = new RegionPicker(shot, bounds);
			if (picker.ShowDialog(this) != DialogResult.OK)
			{
				return;
			}
			var area = picker.Area;
			if (area.Width < 8 || area.Height < 8)
			{
				ShowFound(QrReader.Read(shot), "on the screens");
				return;
			}
			using var part = shot.Clone(area, shot.PixelFormat);
			ShowFound(QrReader.Read(part), "in the screen region");
		}
	}

	private sealed class RegionPicker : Form
	{
		private readonly Bitmap _shot;
		private readonly Bitmap _dim;    // the shot darkened, drawn outside the region
		private Point _start;
		private bool _dragging;
		// owner 2026-12-16: a large banner says which program, what it does, how, and how to stop
		private const string Title = "SoftCalc: read a QR code or barcode on the screen";
		private const string Steps = "Drag a box around the code, then let go.\nA click alone reads every screen.  Esc or a right click cancels.";
		private readonly Font _titleFont = new("Segoe UI", 20, FontStyle.Bold);
		private readonly Font _stepsFont = new("Segoe UI", 13);
		private readonly Font _buttonFont = new("Segoe UI", 13, FontStyle.Bold);
		private readonly Rectangle _banner, _titleBox, _stepsBox, _everyButton, _cancelButton;
		private Rectangle _hot;    // the banner button under the mouse

		/// <summary>The region picked, in the shot's pixels; empty for a click alone or Read every screen.</summary>
		public Rectangle Area { get; private set; }

		public RegionPicker(Bitmap shot, Rectangle bounds)
		{
			_shot = shot;
			_dim = new Bitmap(shot.Width, shot.Height);
			using (var graphics = Graphics.FromImage(_dim))
			using (var shade = new SolidBrush(Color.FromArgb(110, 0, 0, 0)))
			{
				graphics.DrawImageUnscaled(shot, 0, 0);
				graphics.FillRectangle(shade, 0, 0, shot.Width, shot.Height);
			}
			AutoScaleMode = AutoScaleMode.None;
			FormBorderStyle = FormBorderStyle.None;
			StartPosition = FormStartPosition.Manual;
			ShowInTaskbar = false;
			TopMost = true;
			KeyPreview = true;
			Cursor = Cursors.Cross;
			Text = "SoftCalc - read a code on the screen";
			Bounds = bounds;
			SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
			//==================================================================
			//  The banner: at the top of the screen the mouse is on
			//==================================================================
			var screen = Screen.FromPoint(Cursor.Position).Bounds;
			screen.Offset(-bounds.Left, -bounds.Top);
			var flags = TextFormatFlags.NoPadding;
			var title = TextRenderer.MeasureText(Title, _titleFont, Size.Empty, flags);
			var steps = TextRenderer.MeasureText(Steps, _stepsFont, Size.Empty, flags);
			var every = TextRenderer.MeasureText("Read every screen", _buttonFont, Size.Empty, flags);
			var cancel = TextRenderer.MeasureText("Cancel (Esc)", _buttonFont, Size.Empty, flags);
			int pad = 18, gap = 12;
			int buttonHeight = every.Height + 16;
			int buttonsWidth = every.Width + 32 + gap + cancel.Width + 32;
			int width = Math.Max(Math.Max(title.Width, steps.Width), buttonsWidth) + 2 * pad;
			int height = pad + title.Height + gap + steps.Height + gap + buttonHeight + pad;
			_banner = new Rectangle(screen.Left + (screen.Width - width) / 2, screen.Top + 28, width, height);
			_titleBox = new Rectangle(_banner.Left + pad, _banner.Top + pad, width - 2 * pad, title.Height);
			_stepsBox = new Rectangle(_banner.Left + pad, _titleBox.Bottom + gap, width - 2 * pad, steps.Height);
			int left = _banner.Left + (width - buttonsWidth) / 2, top = _stepsBox.Bottom + gap;
			_everyButton = new Rectangle(left, top, every.Width + 32, buttonHeight);
			_cancelButton = new Rectangle(_everyButton.Right + gap, top, cancel.Width + 32, buttonHeight);
			// end BLOCK
		}

		private Rectangle Picked(Point to) => Rectangle.FromLTRB(Math.Min(_start.X, to.X), Math.Min(_start.Y, to.Y),
			Math.Max(_start.X, to.X), Math.Max(_start.Y, to.Y));

		protected override void OnKeyDown(KeyEventArgs e)
		{
			base.OnKeyDown(e);
			if (e.KeyCode == Keys.Escape)
			{
				DialogResult = DialogResult.Cancel;
			}
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			if (e.Button == MouseButtons.Right || _cancelButton.Contains(e.Location))
			{
				DialogResult = DialogResult.Cancel;
				return;
			}
			if (_everyButton.Contains(e.Location))
			{
				Area = Rectangle.Empty;
				DialogResult = DialogResult.OK;
				return;
			}
			_start = e.Location;
			_dragging = true;
			Area = Rectangle.Empty;
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			if (_dragging)
			{
				var old = Area;
				Area = Picked(e.Location);
				var dirty = Rectangle.Union(old, Area);
				dirty.Inflate(3, 3);
				Invalidate(dirty);
				return;
			}
			var hot = _everyButton.Contains(e.Location) ? _everyButton : _cancelButton.Contains(e.Location) ? _cancelButton : Rectangle.Empty;
			Cursor = hot.IsEmpty ? Cursors.Cross : Cursors.Hand;
			if (hot != _hot)
			{
				_hot = hot;
				Invalidate(_banner);
			}
		}

		protected override void OnMouseUp(MouseEventArgs e)
		{
			base.OnMouseUp(e);
			if (_dragging && e.Button == MouseButtons.Left)
			{
				_dragging = false;
				Area = Rectangle.Intersect(Picked(e.Location), new Rectangle(Point.Empty, _shot.Size));
				DialogResult = DialogResult.OK;
			}
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			var graphics = e.Graphics;
			graphics.DrawImage(_dim, e.ClipRectangle, e.ClipRectangle, GraphicsUnit.Pixel);
			if (Area.Width > 0 && Area.Height > 0)
			{
				graphics.DrawImage(_shot, Area, Area, GraphicsUnit.Pixel);
				using var pen = new Pen(Color.DeepSkyBlue, 2);
				graphics.DrawRectangle(pen, Area);
			}
			if (!e.ClipRectangle.IntersectsWith(_banner))
			{
				return;
			}
			using (var back = new SolidBrush(Color.FromArgb(235, 24, 24, 28)))
			using (var edge = new Pen(Color.DeepSkyBlue, 2))
			{
				graphics.FillRectangle(back, _banner);
				graphics.DrawRectangle(edge, _banner);
			}
			var flags = TextFormatFlags.NoPadding | TextFormatFlags.HorizontalCenter;
			TextRenderer.DrawText(graphics, Title, _titleFont, _titleBox, Color.White, flags);
			TextRenderer.DrawText(graphics, Steps, _stepsFont, _stepsBox, Color.Gainsboro, flags);
			Button(_everyButton, "Read every screen", Color.FromArgb(0, 120, 215));
			Button(_cancelButton, "Cancel (Esc)", Color.FromArgb(90, 90, 96));

			void Button(Rectangle box, string text, Color colour)
			{
				using var fill = new SolidBrush(box == _hot ? ControlPaint.Light(colour, 0.4f) : colour);
				graphics.FillRectangle(fill, box);
				TextRenderer.DrawText(graphics, text, _buttonFont, box, Color.White,
					TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
			}
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				_dim.Dispose();
				_titleFont.Dispose();
				_stepsFont.Dispose();
				_buttonFont.Dispose();
			}
			base.Dispose(disposing);
		}
	}
}
