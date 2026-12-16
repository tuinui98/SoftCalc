// QrWindow.Tools.cs - Full screen and reading a screen region (owner 2026-12-16)
//
// Full screen (Ctrl+Shift+F; the owner has no free F11): the code as drawn
// in the window, with its style, as large as the screen the window is on
// allows, on white; Esc, Enter, Space, the same keys or a click closes it.
// Screen region is Ctrl+Shift+R. Screen region: this window and the main window go see-through,
// the screens are taken as one picture, and a picker over it takes a drag
// around a code (a click alone reads every screen); the part is read like a
// clipboard picture. Esc or a right click cancels.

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
			Text = "QR Code - full screen";
			Bounds = screen;
			SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw
				| ControlStyles.UserPaint, true);
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			base.OnKeyDown(e);
			if (e.KeyCode is Keys.Escape or Keys.Enter or Keys.Space
				|| e.KeyData == (Keys.Control | Keys.Shift | Keys.F))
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

		/// <summary>The region picked, in the shot's pixels; empty for a click alone.</summary>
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
			Text = "Read a screen region";
			Bounds = bounds;
			SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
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
			if (e.Button == MouseButtons.Right)
			{
				DialogResult = DialogResult.Cancel;
				return;
			}
			_start = e.Location;
			_dragging = true;
			Area = Rectangle.Empty;
			Invalidate();    // the hint goes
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
			else
			{
				const string hint = "Drag around a code. A click reads every screen. Esc cancels.";
				using var font = new Font(SystemFonts.MessageBoxFont ?? Control.DefaultFont, FontStyle.Bold);
				var size = graphics.MeasureString(hint, font);
				var screen = Screen.FromPoint(Cursor.Position).Bounds;
				var at = new PointF(screen.Left - Bounds.Left + (screen.Width - size.Width) / 2, screen.Top - Bounds.Top + 24);
				using var back = new SolidBrush(Color.FromArgb(200, 0, 0, 0));
				graphics.FillRectangle(back, at.X - 10, at.Y - 6, size.Width + 20, size.Height + 12);
				graphics.DrawString(hint, font, Brushes.White, at);
			}
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				_dim.Dispose();
			}
			base.Dispose(disposing);
		}
	}
}
