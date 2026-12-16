// QrArt.cs - A QR code drawn with a style: dot and corner shapes, colours, a logo, a frame and a caption
//
// Round 5 of the QR window (owner 2026-12-15). QrStyle is kept in the settings
// (QrPrefs.Style). QrArt lays the picture out in modules, then draws it on a
// canvas: GDI+ for the screen, Copy image and PNG, or SVG text. The same
// steps draw both, so a saved SVG looks like the window. A styled code is read
// back by ZXing (QrWindow), with a warning when it does not read.
//
// Layout in modules: the code (its quiet zone included); with a frame, a
// border round it and a margin outside (Space, 2 by default; without a
// frame Space - 2 of ground); a caption takes a band under the code, one
// module into the quiet zone, and a top caption one above it.
//
// Round 8 (owner 2026-12-15): a text above and below (two lines each), a
// font, bold and italic, a size (Auto: the largest that fits), the space
// round the frame, decorations (Phosphor icons in a colour, or pictures)
// placed anywhere but on the code (two modules of its quiet zone stay
// clear), and an icon for the code's kind beside the text below.

using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Text;

namespace SoftCalc.Logic;

/// <summary>How a code is drawn (kept in the settings). Colours are #RRGGBB.</summary>
internal sealed class QrStyle
{
	public static readonly string[] Shapes = { "square", "rounded", "circle" };
	public static readonly string[] Frames = { "none", "line", "rounded", "thick" };

	public string Dots { get; set; } = "square";
	public string Corners { get; set; } = "square";
	public string DotColor { get; set; } = "#000000";
	public string CornerColor { get; set; } = "#000000";
	public string Background { get; set; } = "#FFFFFF";
	public string FrameColor { get; set; } = "#000000";
	public string Outside { get; set; } = "#FFFFFF";
	public string TextColor { get; set; } = "#000000";
	public string Logo { get; set; } = "";    // a picture file's path; "" none
	public int LogoPercent { get; set; } = 20;    // of the code's width
	public string Frame { get; set; } = "none";
	public string Caption { get; set; } = "";    // the text below the code
	public bool CaptionFromCode { get; set; }
	public string TopCaption { get; set; } = "";    // round 8: the text above
	public bool TopFromCode { get; set; }
	public string Font { get; set; } = "";    // a font family; "" Segoe UI (Leelawadee UI for Thai)
	public bool Bold { get; set; } = true;
	public bool Italic { get; set; }
	public int TextPercent { get; set; }    // the letters' height, % of the code's width; 0 Auto
	public int Space { get; set; } = 2;    // modules round the frame (without a frame, Space - 2)
	public bool KindIcon { get; set; }    // an icon for the code's kind beside the text below
	public bool Turned { get; set; }    // round B: a barcode drawn a quarter turn (owner 2026-12-16)
	public List<QrSticker> Stickers { get; set; } = new();

	public const int MaxStickers = 40;

	public QrStyle Copy()
	{
		var copy = (QrStyle)MemberwiseClone();
		copy.Stickers = Stickers.Select(sticker => sticker with { }).ToList();
		return copy;
	}

	/// <summary>Puts a value read from the settings back in range.</summary>
	public void Check()
	{
		var plain = new QrStyle();
		Dots = Shapes.Contains(Dots) ? Dots : plain.Dots;
		Corners = Shapes.Contains(Corners) ? Corners : plain.Corners;
		Frame = Frames.Contains(Frame) ? Frame : plain.Frame;
		DotColor = Hex(DotColor) ?? plain.DotColor;
		CornerColor = Hex(CornerColor) ?? plain.CornerColor;
		Background = Hex(Background) ?? plain.Background;
		FrameColor = Hex(FrameColor) ?? plain.FrameColor;
		Outside = Hex(Outside) ?? plain.Outside;
		TextColor = Hex(TextColor) ?? plain.TextColor;
		Logo ??= "";
		Caption ??= "";
		TopCaption ??= "";
		Font ??= "";
		LogoPercent = Math.Clamp(LogoPercent, 10, 30);
		TextPercent = TextPercent == 0 ? 0 : Math.Clamp(TextPercent, 3, 20);
		Space = Math.Clamp(Space, 2, 10);
		Stickers = (Stickers ?? new()).Where(sticker => sticker != null && (QrIconSet.Has(sticker.Icon) || sticker.Image.Length > 0))
			.Take(MaxStickers).Select(sticker => sticker with
			{
				X = Math.Clamp(Finite(sticker.X), 0, 1), Y = Math.Clamp(Finite(sticker.Y), 0, 1),
				Size = Math.Clamp(Finite(sticker.Size, 0.15), 0.04, 0.6), Color = Hex(sticker.Color) ?? "",
				Icon = sticker.Icon ?? "", Image = sticker.Image ?? "",
			}).ToList();
	}

	private static double Finite(double value, double otherwise = 0.5) => double.IsFinite(value) ? value : otherwise;

	/// <summary>A colour as #RRGGBB, or null when it is not one.</summary>
	public static string? Hex(string? text) =>
		text is { Length: 7 } && text[0] == '#' && int.TryParse(text[1..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out _)
			? text.ToUpperInvariant() : null;

	public static string Hex(Color color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";

	public static Color ColorOf(string hex) => ColorTranslator.FromHtml(hex);
}

/// <summary>A decoration (round 8): a built-in icon ("fill/wifi", "regular/heart") in a colour ("" the frame's), or a
/// picture file; its centre as a share of the whole picture, its width as a share of the code's.</summary>
internal sealed record QrSticker
{
	public string Icon { get; init; } = "";
	public string Image { get; init; } = "";
	public string Color { get; init; } = "";
	public double X { get; init; } = 0.5;
	public double Y { get; init; } = 0.5;
	public double Size { get; init; } = 0.15;
}

/// <summary>The texts drawn with a code: above, below, and the kind's icon beside the one below.</summary>
internal sealed record QrWords(string? Top, string? Bottom, string? Icon = null)
{
	public static implicit operator QrWords(string? bottom) => new(null, bottom);

	public bool Empty => string.IsNullOrEmpty(Top) && string.IsNullOrEmpty(Bottom);
}

/// <summary>A ready set of the six colours: dots, corners, background, frame, outside the frame, caption.</summary>
internal sealed record QrPalette(string Name, string Dot, string Corner, string Background, string Frame, string Outside, string Text)
{
	public static readonly QrPalette[] All =
	{
		new("Classic", "#000000", "#000000", "#FFFFFF", "#000000", "#FFFFFF", "#000000"),
		new("Ink", "#1F2937", "#111827", "#FFFFFF", "#374151", "#F3F4F6", "#111827"),
		new("Navy", "#1E3A8A", "#1D4ED8", "#FFFFFF", "#1E3A8A", "#DBEAFE", "#1E3A8A"),
		new("Forest", "#14532D", "#15803D", "#FFFFFF", "#166534", "#DCFCE7", "#14532D"),
		new("Berry", "#701A75", "#BE185D", "#FFFFFF", "#86198F", "#FCE7F3", "#701A75"),
		new("Sunset", "#7C2D12", "#C2410C", "#FFFBEB", "#C2410C", "#FED7AA", "#7C2D12"),
		new("Cocoa", "#3E2723", "#6D4C41", "#FFF8E1", "#5D4037", "#EFEBE9", "#3E2723"),
	};

	public void ApplyTo(QrStyle style)
	{
		style.DotColor = Dot;
		style.CornerColor = Corner;
		style.Background = Background;
		style.FrameColor = Frame;
		style.Outside = Outside;
		style.TextColor = Text;
	}
}

/// <summary>A filled shape: a box with each corner's radius (top left, top right, bottom right, bottom left), or an
/// ellipse in the box.</summary>
internal readonly record struct Blob(RectangleF Box, float TopLeft = 0, float TopRight = 0, float BottomRight = 0,
	float BottomLeft = 0, bool Ellipse = false)
{
	public bool Plain => !Ellipse && TopLeft == 0 && TopRight == 0 && BottomRight == 0 && BottomLeft == 0;

	public static Blob Rounded(RectangleF box, float radius) => new(box, radius, radius, radius, radius);
}

/// <summary>Where a code's picture is drawn.</summary>
internal interface IQrCanvas
{
	/// <summary>Fills a shape, less a hole inside it.</summary>
	void Fill(Color color, Blob shape, Blob? hole = null);

	void Picture(Image image, RectangleF box);

	void Text(Color color, RectangleF box, string text, Font font);

	/// <summary>A one-colour SVG icon in a box.</summary>
	void Icon(string svg, Color color, RectangleF box);
}

/// <summary>The parts of a styled code in pixels: a scale (pixels a module) and an origin.</summary>
internal sealed record QrLayout(int Scale, Rectangle Whole, Rectangle Frame, int Border, Rectangle Code, Rectangle Caption,
	Rectangle LogoBox, int LogoModules, Rectangle Top = default)
{
	public int Span { get; init; }    // the code's own width in modules, no quiet zone
	public int KeepX { get; init; } = 2;    // the quiet zone's modules outside Keep
	public int KeepY { get; init; } = 2;

	/// <summary>Where no decoration goes: the code and two modules of its quiet zone.</summary>
	public Rectangle Keep => Rectangle.Inflate(Code, -KeepX * Scale, -KeepY * Scale);
}

internal static class QrArt
{
	private const int CaptionBand = 5;    // modules for a caption (one of them in the quiet zone)

	/// <summary>The layout at a scale, its top left at origin.</summary>
	public static QrLayout Layout(QrCode code, QrStyle style, QrWords? words, int scale, Point origin)
	{
		int border = style.Frame switch { "none" => 0, "thick" => 2, _ => 1 };
		int margin = style.Frame == "none" ? style.Space - 2 : style.Space;
		int across = code.Width, down = code.Height, span = code.Span;
		int bottomBand = Band(words?.Bottom, style, span), topBand = Band(words?.Top, style, span);
		int band = Math.Max(0, bottomBand - 1), top = Math.Max(0, topBand - 1);
		int width = across + 2 * (border + margin), height = down + 2 * (border + margin) + band + top;
		var whole = new Rectangle(origin.X, origin.Y, width * scale, height * scale);
		var frame = new Rectangle(origin.X + margin * scale, origin.Y + margin * scale, (across + 2 * border) * scale,
			(down + 2 * border + band + top) * scale);
		var codeBox = new Rectangle(frame.X + border * scale, frame.Y + (border + top) * scale, across * scale, down * scale);
		var captionBox = bottomBand == 0 ? Rectangle.Empty
			: new Rectangle(codeBox.X + scale, codeBox.Bottom - scale, codeBox.Width - 2 * scale, bottomBand * scale);
		var topBox = topBand == 0 ? Rectangle.Empty
			: new Rectangle(codeBox.X + scale, codeBox.Y - (topBand - 1) * scale, codeBox.Width - 2 * scale, topBand * scale);
		//==================================================================
		//  The logo: a share of the code's width, odd so it sits on the middle module, and one module clear round it
		//==================================================================
		var logoBox = Rectangle.Empty;
		int logoModules = 0;
		if (style.Logo.Length > 0 && code.IsQr)    // a logo on a QR code only: its level H mends what it hides
		{
			int data = span;
			logoModules = Math.Max(3, (int)Math.Round(data * style.LogoPercent / 100.0));
			logoModules += logoModules % 2 == data % 2 ? 0 : 1;
			int first = (across - logoModules) / 2;
			logoBox = new Rectangle(codeBox.X + first * scale, codeBox.Y + first * scale, logoModules * scale, logoModules * scale);
		}
		return new QrLayout(scale, whole, frame, border * scale, codeBox, captionBox, logoBox, logoModules, topBox)
		{
			Span = span, KeepX = Math.Max(0, code.QuietX - 2), KeepY = Math.Max(0, code.QuietY - 2),
		};
	}

	// A text's band in modules, one of them in the quiet zone: 5 a line at Auto, else from the letters' height
	private static int Band(string? text, QrStyle style, int span)
	{
		if (string.IsNullOrEmpty(text))
		{
			return 0;
		}
		int lines = Lines(text).Length;
		if (style.TextPercent == 0)
		{
			return lines == 1 ? CaptionBand : 4 * lines + 1;
		}
		double letters = span * style.TextPercent / 100.0;
		return (int)Math.Ceiling(letters * 1.35 * lines) + 2;
	}

	/// <summary>A text's lines, two at most.</summary>
	public static string[] Lines(string text) => text.ReplaceLineEndings("\n").Split('\n').Take(2).ToArray();

	/// <summary>Draws a styled code on a canvas.</summary>
	public static void Draw(IQrCanvas canvas, QrCode code, QrStyle style, Image? logo, QrWords? words, QrLayout layout)
	{
		float s = layout.Scale;
		var background = QrStyle.ColorOf(style.Background);
		//==================================================================
		//  BLOCK 1 — Ground : outside, the frame and its border
		//==================================================================
		if (style.Frame == "none")
		{
			canvas.Fill(background, new Blob(layout.Whole));
		}
		else
		{
			canvas.Fill(QrStyle.ColorOf(style.Outside), new Blob(layout.Whole));
			float radius = style.Frame == "line" ? 0 : 3 * s;
			var outer = Blob.Rounded(layout.Frame, radius);
			var inner = RectangleF.Inflate(layout.Frame, -layout.Border, -layout.Border);
			canvas.Fill(background, outer);
			canvas.Fill(QrStyle.ColorOf(style.FrameColor), outer, Blob.Rounded(inner, Math.Max(0, radius - layout.Border)));
		}
		// end BLOCK 1

		//==================================================================
		//  BLOCK 2 — Dots : every dark module but the corners' and the logo's
		//==================================================================
		int side = code.Width, rows = code.Height;
		var clear = layout.LogoModules == 0 ? Rectangle.Empty
			: new Rectangle((side - layout.LogoModules) / 2 - 1, (side - layout.LogoModules) / 2 - 1, layout.LogoModules + 2,
				layout.LogoModules + 2);
		bool Dark(int x, int y) => x >= 0 && y >= 0 && x < side && y < rows && code.Modules[y, x]
			&& !(code.IsQr && InCorner(side, x, y)) && !clear.Contains(x, y);
		var dot = QrStyle.ColorOf(style.DotColor);
		string dots = code.IsQr ? style.Dots : "square";    // a barcode's bars stay square
		for (int y = 0; y < rows; y++)
		{
			for (int x = 0; x < side; x++)
			{
				if (!Dark(x, y))
				{
					continue;
				}
				var box = new RectangleF(layout.Code.X + x * s, layout.Code.Y + y * s, s, s);
				switch (dots)
				{
					case "circle":
						box.Inflate(-s * 0.05f, -s * 0.05f);
						canvas.Fill(dot, new Blob(box, Ellipse: true));
						break;
					case "rounded":
						float r = s / 2;
						bool up = Dark(x, y - 1), down = Dark(x, y + 1), left = Dark(x - 1, y), right = Dark(x + 1, y);
						canvas.Fill(dot, new Blob(box, up || left ? 0 : r, up || right ? 0 : r, down || right ? 0 : r,
							down || left ? 0 : r));
						break;
					default:
						int run = 1;    // a row's dark run in one rectangle
						while (Dark(x + run, y))
						{
							run++;
						}
						canvas.Fill(dot, new Blob(new RectangleF(box.X, box.Y, run * s, s)));
						x += run - 1;
						break;
				}
			}
		}
		// end BLOCK 2

		//==================================================================
		//  BLOCK 3 — Corners : the three finder squares, a ring and its centre
		//==================================================================
		var corner = QrStyle.ColorOf(style.CornerColor);
		foreach (var (mx, my) in code.IsQr ? Corners(side) : Array.Empty<(int, int)>())
		{
			var ring = new RectangleF(layout.Code.X + mx * s, layout.Code.Y + my * s, 7 * s, 7 * s);
			var hole = RectangleF.Inflate(ring, -s, -s);
			var middle = RectangleF.Inflate(ring, -2 * s, -2 * s);
			switch (style.Corners)
			{
				case "circle":
					canvas.Fill(corner, new Blob(ring, Ellipse: true), new Blob(hole, Ellipse: true));
					canvas.Fill(corner, new Blob(middle, Ellipse: true));
					break;
				case "rounded":
					canvas.Fill(corner, Blob.Rounded(ring, 2.2f * s), Blob.Rounded(hole, 1.4f * s));
					canvas.Fill(corner, Blob.Rounded(middle, s));
					break;
				default:
					canvas.Fill(corner, new Blob(ring), new Blob(hole));
					canvas.Fill(corner, new Blob(middle));
					break;
			}
		}
		// end BLOCK 3

		//==================================================================
		//  BLOCK 4 — Logo and caption
		//==================================================================
		if (logo != null && layout.LogoModules > 0)
		{
			var patch = RectangleF.Inflate(layout.LogoBox, s * 0.5f, s * 0.5f);
			canvas.Fill(background, Blob.Rounded(patch, s));
			var fit = layout.LogoBox;
			double ratio = Math.Min(fit.Width / (double)logo.Width, fit.Height / (double)logo.Height);
			float w = (float)(logo.Width * ratio), h = (float)(logo.Height * ratio);
			canvas.Picture(logo, new RectangleF(fit.X + (fit.Width - w) / 2, fit.Y + (fit.Height - h) / 2, w, h));
		}
		var ink = QrStyle.ColorOf(style.TextColor);
		if (!string.IsNullOrEmpty(words?.Top) && !layout.Top.IsEmpty)
		{
			Words(canvas, style, words.Top, layout.Top, ink, layout.Span, layout.Scale, null);
		}
		if (!string.IsNullOrEmpty(words?.Bottom) && !layout.Caption.IsEmpty)
		{
			string? icon = style.KindIcon && words.Icon != null ? QrIconSet.Text("fill/" + words.Icon) : null;
			Words(canvas, style, words.Bottom, layout.Caption, ink, layout.Span, layout.Scale, icon);
		}
		// end BLOCK 4

		//==================================================================
		//  BLOCK 5 — Decorations : icons and pictures, the last on top
		//==================================================================
		var frameInk = QrStyle.ColorOf(style.FrameColor);
		foreach (var sticker in style.Stickers)
		{
			var box = StickerBox(sticker, layout);
			if (sticker.Icon.Length > 0 && QrIconSet.Text(sticker.Icon) is { } svg)
			{
				canvas.Icon(svg, sticker.Color.Length > 0 ? QrStyle.ColorOf(sticker.Color) : frameInk, box);
			}
			else if (sticker.Image.Length > 0 && QrImages.Get(sticker.Image) is { } picture)
			{
				double ratio = Math.Min(box.Width / picture.Width, box.Height / picture.Height);
				float w = (float)(picture.Width * ratio), h = (float)(picture.Height * ratio);
				canvas.Picture(picture, new RectangleF(box.X + (box.Width - w) / 2, box.Y + (box.Height - h) / 2, w, h));
			}
		}
		// end BLOCK 5
	}

	// A text in its band, a line at a time; the kind's icon before the first line
	private static void Words(IQrCanvas canvas, QrStyle style, string text, Rectangle band, Color ink, int span, int scale,
		string? icon)
	{
		var lines = Lines(text);
		float lineHeight = band.Height / (float)lines.Length;
		using var font = TextFont(style, lines, new SizeF(band.Width, lineHeight), span, scale, icon != null);
		for (int i = 0; i < lines.Length; i++)
		{
			var box = new RectangleF(band.X, band.Y + i * lineHeight, band.Width, lineHeight);
			if (i == 0 && icon != null)
			{
				float size = font.Size * 1.1f;
				float width = Measure(lines[0], font).Width;
				float left = box.X + (box.Width - (size + size * 0.3f + width)) / 2;
				canvas.Icon(icon, ink, new RectangleF(left, box.Y + (box.Height - size) / 2, size, size));
				box = new RectangleF(left + size * 1.3f, box.Y, width, box.Height);
			}
			if (lines[i].Length > 0)
			{
				canvas.Text(ink, box, lines[i], font);
			}
		}
	}

	private static SizeF Measure(string text, Font font) =>
		TextRenderer.MeasureText(text, font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);

	/// <summary>The font for a text: the style's family, bold and italic; at Auto the largest, up to 60% of a line's
	/// height, that fits every line in the width; a set size shrinks only when a line would not fit.</summary>
	public static Font TextFont(QrStyle style, string[] lines, SizeF line, int span, int scale, bool icon = false)
	{
		string family = style.Font.Length > 0 ? style.Font
			: lines.Any(l => l.Any(c => c >= '\u0E00' && c <= '\u0E7F')) ? "Leelawadee UI" : "Segoe UI";
		var weight = (style.Bold ? FontStyle.Bold : FontStyle.Regular) | (style.Italic ? FontStyle.Italic : FontStyle.Regular);
		float size = style.TextPercent == 0 ? line.Height * 0.6f : span * scale * style.TextPercent / 100f;
		size = Math.Max(4, size);
		while (true)
		{
			var font = new Font(family, size, weight, GraphicsUnit.Pixel);
			float extra = icon ? size * 1.4f : 0;
			if (lines.All(l => Measure(l, font).Width + extra <= line.Width) || size <= 4)
			{
				return font;
			}
			font.Dispose();
			size = Math.Max(4, size * 0.9f);
		}
	}

	/// <summary>A decoration's box in pixels.</summary>
	public static RectangleF StickerBox(QrSticker sticker, QrLayout layout)
	{
		float size = (float)(sticker.Size * layout.Span * layout.Scale);
		var whole = layout.Whole;
		return new RectangleF(whole.X + (float)(sticker.X * whole.Width) - size / 2, whole.Y + (float)(sticker.Y * whole.Height) - size / 2,
			size, size);
	}

	/// <summary>The topmost decoration at a point, or -1.</summary>
	public static int StickerAt(QrStyle style, QrLayout layout, Point point)
	{
		for (int i = style.Stickers.Count - 1; i >= 0; i--)
		{
			if (StickerBox(style.Stickers[i], layout).Contains(point))
			{
				return i;
			}
		}
		return -1;
	}

	/// <summary>A decoration moved to centre on a point: inside the picture and off the code (out past the nearest
	/// side of it when the point is on it).</summary>
	public static QrSticker Place(QrSticker sticker, QrLayout layout, PointF centre)
	{
		var whole = layout.Whole;
		float size = (float)(sticker.Size * layout.Span * layout.Scale), half = size / 2;
		float x = Math.Clamp(centre.X, whole.Left + half, Math.Max(whole.Left + half, whole.Right - half));
		float y = Math.Clamp(centre.Y, whole.Top + half, Math.Max(whole.Top + half, whole.Bottom - half));
		var keep = layout.Keep;
		if (new RectangleF(x - half, y - half, size, size).IntersectsWith(keep))
		{
			// the nearest way out: left, right, up or down
			var ways = new (float X, float Y)[]
			{
				(keep.Left - half, y), (keep.Right + half, y), (x, keep.Top - half), (x, keep.Bottom + half),
			};
			var best = ways.Where(w => w.X - half >= whole.Left - 0.5f && w.X + half <= whole.Right + 0.5f
					&& w.Y - half >= whole.Top - 0.5f && w.Y + half <= whole.Bottom + 0.5f)
				.OrderBy(w => Math.Abs(w.X - x) + Math.Abs(w.Y - y)).Cast<(float X, float Y)?>().FirstOrDefault();
			if (best is { } way)
			{
				(x, y) = way;
			}
		}
		return sticker with { X = (x - whole.Left) / whole.Width, Y = (y - whole.Top) / whole.Height };
	}

	/// <summary>The top left module of each finder square.</summary>
	public static (int X, int Y)[] Corners(int side) => new[] { (4, 4), (side - 11, 4), (4, side - 11) };

	private static bool InCorner(int side, int x, int y) =>
		Corners(side).Any(c => x >= c.X && x < c.X + 7 && y >= c.Y && y < c.Y + 7);

	/// <summary>The styled code as a picture, scale pixels a module.</summary>
	public static Bitmap Picture(QrCode code, QrStyle style, Image? logo, QrWords? caption, int scale)
	{
		var layout = Layout(code, style, caption, scale, Point.Empty);
		var picture = new Bitmap(layout.Whole.Width, layout.Whole.Height, PixelFormat.Format24bppRgb);
		using var g = Graphics.FromImage(picture);
		Draw(new GdiCanvas(g), code, style, logo, caption, layout);
		return picture;
	}

	/// <summary>The styled code as SVG, 10 units a module.</summary>
	public static string Svg(QrCode code, QrStyle style, Image? logo, QrWords? caption)
	{
		var layout = Layout(code, style, caption, 10, Point.Empty);
		var canvas = new SvgCanvas();
		Draw(canvas, code, style, logo, caption, layout);
		return canvas.Document(layout.Whole.Size);
	}

	/// <summary>What part of the picture a point is on: sticker, outside, frame, caption, corner, dot or background.</summary>
	public static string PartAt(QrCode code, QrStyle style, QrLayout layout, Point point)
	{
		if (!layout.Whole.Contains(point))
		{
			return "";
		}
		if (StickerAt(style, layout, point) >= 0)
		{
			return "sticker";
		}
		if (!layout.Top.IsEmpty && layout.Top.Contains(point))
		{
			return "caption";
		}
		if (style.Frame != "none" && !layout.Frame.Contains(point))
		{
			return "outside";
		}
		if (!layout.Caption.IsEmpty && layout.Caption.Contains(point))
		{
			return "caption";
		}
		var inner = Rectangle.Inflate(layout.Frame, -layout.Border, -layout.Border);
		if (style.Frame != "none" && !inner.Contains(point))
		{
			return "frame";
		}
		int x = (point.X - layout.Code.X) / layout.Scale, y = (point.Y - layout.Code.Y) / layout.Scale;
		if (!layout.Code.Contains(point))
		{
			return "background";
		}
		if (code.IsQr && InCorner(code.Size, x, y))
		{
			return "corner";
		}
		return code.Modules[y, x] ? "dot" : "background";
	}

	/// <summary>A word on colours a scanner may not read: light dots on a dark ground, or too little contrast.</summary>
	public static string? ColourWarning(QrStyle style)
	{
		double dot = Luminance(QrStyle.ColorOf(style.DotColor)), ground = Luminance(QrStyle.ColorOf(style.Background));
		double corner = Luminance(QrStyle.ColorOf(style.CornerColor));
		if (dot > ground || corner > ground)
		{
			return "light dots on a darker ground: some scanners cannot read it";
		}
		double ratio = (ground + 0.05) / (Math.Max(dot, corner) + 0.05);
		return ratio < 3 ? $"low contrast ({ratio:0.0}:1): some scanners cannot read it" : null;
	}

	// The relative luminance (WCAG)
	private static double Luminance(Color color)
	{
		static double Channel(int value)
		{
			double c = value / 255.0;
			return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
		}
		return 0.2126 * Channel(color.R) + 0.7152 * Channel(color.G) + 0.0722 * Channel(color.B);
	}

	public static GraphicsPath Path(Blob shape)
	{
		var path = new GraphicsPath();
		var b = shape.Box;
		if (shape.Ellipse)
		{
			path.AddEllipse(b);
			return path;
		}
		if (shape.Plain)
		{
			path.AddRectangle(b);
			return path;
		}
		// clockwise from the top left; a radius 0 adds the corner point
		AddCorner(path, b.Left, b.Top, shape.TopLeft, 180);
		AddCorner(path, b.Right - 2 * shape.TopRight, b.Top, shape.TopRight, 270, b.Right, b.Top);
		AddCorner(path, b.Right - 2 * shape.BottomRight, b.Bottom - 2 * shape.BottomRight, shape.BottomRight, 0, b.Right, b.Bottom);
		AddCorner(path, b.Left, b.Bottom - 2 * shape.BottomLeft, shape.BottomLeft, 90, b.Left, b.Bottom);
		path.CloseFigure();
		return path;
	}

	private static void AddCorner(GraphicsPath path, float x, float y, float r, float start, float? px = null, float? py = null)
	{
		if (r > 0)
		{
			path.AddArc(x, y, 2 * r, 2 * r, start, 90);
		}
		else
		{
			float cx = px ?? x, cy = py ?? y;
			path.AddLine(cx, cy, cx, cy);
		}
	}
}

/// <summary>Draws with GDI+: curves smoothed, plain boxes sharp. Text by GDI (TextRenderer, crisp on screen), or by
/// GDI+ when the graphics is scaled (printing), which GDI does not follow.</summary>
internal sealed class GdiCanvas : IQrCanvas
{
	private readonly Graphics _g;
	private readonly bool _scaled;

	public GdiCanvas(Graphics g, bool scaled = false)
	{
		_g = g;
		_scaled = scaled;
		_g.PixelOffsetMode = PixelOffsetMode.Half;
		_g.InterpolationMode = InterpolationMode.HighQualityBicubic;
	}

	public void Fill(Color color, Blob shape, Blob? hole = null)
	{
		using var brush = new SolidBrush(color);
		if (shape.Plain && hole == null)
		{
			_g.SmoothingMode = SmoothingMode.None;
			_g.FillRectangle(brush, shape.Box);
			return;
		}
		_g.SmoothingMode = shape.Plain && (hole?.Plain ?? true) ? SmoothingMode.None : SmoothingMode.AntiAlias;
		using var path = QrArt.Path(shape);
		if (hole is { } inner)
		{
			using var holePath = QrArt.Path(inner);
			path.AddPath(holePath, false);
			path.FillMode = FillMode.Alternate;
		}
		_g.FillPath(brush, path);
	}

	public void Picture(Image image, RectangleF box) => _g.DrawImage(image, box);

	public void Icon(string svg, Color color, RectangleF box)
	{
		// drawn at its size on the page: in pixels, or in the printer's units when scaled
		int size = Math.Max(4, (int)Math.Ceiling(Math.Max(box.Width, box.Height) * Math.Max(1, _g.Transform.Elements[0])));
		_g.DrawImage(UI.SvgIcon.FromText(svg, Math.Min(size, 2048), color), box);
	}

	public void Text(Color color, RectangleF box, string text, Font font)
	{
		if (_scaled)
		{
			using var brush = new SolidBrush(color);
			using var format = new StringFormat(StringFormat.GenericTypographic)
			{
				Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap,
			};
			_g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
			_g.DrawString(text, font, brush, box, format);
			return;
		}
		TextRenderer.DrawText(_g, text, font, Rectangle.Round(box), color,
			TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
	}
}

/// <summary>Writes SVG: one path a run of fills in the same colour, so the order of the layers stays.</summary>
internal sealed class SvgCanvas : IQrCanvas
{
	private readonly StringBuilder _body = new();
	private readonly StringBuilder _path = new();
	private Color _color = Color.Empty;

	public void Fill(Color color, Blob shape, Blob? hole = null)
	{
		if (color != _color)
		{
			Flush();
			_color = color;
		}
		_path.Append(Path(shape));
		if (hole is { } inner)
		{
			_path.Append(Path(inner));
		}
	}

	public void Picture(Image image, RectangleF box)
	{
		Flush();
		using var memory = new MemoryStream();
		image.Save(memory, ImageFormat.Png);
		_body.Append(CultureInfo.InvariantCulture, $"<image x=\"{N(box.X)}\" y=\"{N(box.Y)}\" width=\"{N(box.Width)}\" height=\"{N(box.Height)}\" ")
			.Append("href=\"data:image/png;base64,").Append(Convert.ToBase64String(memory.ToArray())).Append("\"/>\n");
	}

	public void Text(Color color, RectangleF box, string text, Font font)
	{
		Flush();
		string escaped = System.Security.SecurityElement.Escape(text) ?? "";
		_body.Append($"<text x=\"{N(box.X + box.Width / 2)}\" y=\"{N(box.Y + box.Height / 2)}\" text-anchor=\"middle\" ")
			.Append($"dominant-baseline=\"central\" font-family=\"{font.FontFamily.Name}, sans-serif\" ")
			.Append(font.Bold ? "font-weight=\"bold\" " : "").Append(font.Italic ? "font-style=\"italic\" " : "")
			.Append($"font-size=\"{N(font.Size)}\" fill=\"{QrStyle.Hex(color)}\">{escaped}</text>\n");
	}

	public void Icon(string svg, Color color, RectangleF box)
	{
		Flush();
		// the icon's own drawing, in a nested svg with its viewBox, filled in the colour
		var root = UI.SvgIcon.Parse(svg).Root!;
		string view = (string?)root.Attribute("viewBox") ?? "0 0 256 256";
		string inner = string.Concat(root.Elements().Select(element =>
		{
			var copy = new System.Xml.Linq.XElement(element);
			foreach (var node in copy.DescendantsAndSelf())
			{
				node.Name = node.Name.LocalName;
				node.Attributes().Where(a => a.IsNamespaceDeclaration).ToList().ForEach(a => a.Remove());
			}
			return copy.ToString(System.Xml.Linq.SaveOptions.DisableFormatting);
		}));
		_body.Append($"<svg x=\"{N(box.X)}\" y=\"{N(box.Y)}\" width=\"{N(box.Width)}\" height=\"{N(box.Height)}\" ")
			.Append($"viewBox=\"{view}\" fill=\"{QrStyle.Hex(color)}\">{inner}</svg>\n");
	}

	public string Document(Size size)
	{
		Flush();
		return $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {size.Width} {size.Height}\" width=\"{size.Width}\" "
			+ $"height=\"{size.Height}\">\n{_body}</svg>\n";
	}

	private void Flush()
	{
		if (_path.Length > 0)
		{
			_body.Append($"<path fill=\"{QrStyle.Hex(_color)}\" fill-rule=\"evenodd\" d=\"{_path}\"/>\n");
			_path.Clear();
		}
		_color = Color.Empty;
	}

	private static string N(float value) => Math.Round(value, 2).ToString(CultureInfo.InvariantCulture);

	// A shape as path data, clockwise from the top left
	private static string Path(Blob shape)
	{
		var b = shape.Box;
		if (shape.Ellipse)
		{
			float rx = b.Width / 2, ry = b.Height / 2;
			return $"M{N(b.Left)} {N(b.Top + ry)}a{N(rx)} {N(ry)} 0 1 0 {N(b.Width)} 0a{N(rx)} {N(ry)} 0 1 0 {N(-b.Width)} 0z";
		}
		float tl = shape.TopLeft, tr = shape.TopRight, br = shape.BottomRight, bl = shape.BottomLeft;
		var d = new StringBuilder($"M{N(b.Left + tl)} {N(b.Top)}H{N(b.Right - tr)}");
		if (tr > 0)
		{
			d.Append($"A{N(tr)} {N(tr)} 0 0 1 {N(b.Right)} {N(b.Top + tr)}");
		}
		d.Append($"V{N(b.Bottom - br)}");
		if (br > 0)
		{
			d.Append($"A{N(br)} {N(br)} 0 0 1 {N(b.Right - br)} {N(b.Bottom)}");
		}
		d.Append($"H{N(b.Left + bl)}");
		if (bl > 0)
		{
			d.Append($"A{N(bl)} {N(bl)} 0 0 1 {N(b.Left)} {N(b.Bottom - bl)}");
		}
		d.Append($"V{N(b.Top + tl)}");
		if (tl > 0)
		{
			d.Append($"A{N(tl)} {N(tl)} 0 0 1 {N(b.Left + tl)} {N(b.Top)}");
		}
		return d.Append('z').ToString();
	}
}
