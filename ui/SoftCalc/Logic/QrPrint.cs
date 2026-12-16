// QrPrint.cs - Codes for a print run and how they sit on a page (round 6, owner 2026-12-08 and 2026-12-15)
//
// Copies of one text, each the same code or each another mask (the same text,
// codes that do not look the same: Auto's mask first, then the others from
// the lowest penalty up, round again past eight). A page holds as many as fit
// in rows and columns with a gap between them.

namespace SoftCalc.Logic;

internal static class QrPrint
{
	/// <summary>The codes to print: copies of the text, each another mask when differ is set.</summary>
	public static List<QrCode> Codes(string text, QrOptions options, int copies, bool differ)
	{
		var made = QrCode.Make(text, options);
		var codes = new List<QrCode>();
		if (made.Code is not { } first || copies < 1)
		{
			return codes;
		}
		if (!differ || !first.IsQr)    // a barcode has no masks
		{
			codes.AddRange(Enumerable.Repeat(first, copies));
			return codes;
		}
		var masks = made.Scores.OrderBy(score => score.Mask == first.Mask ? 0 : 1).ThenBy(score => score.Total)
			.ThenBy(score => score.Mask).Select(score => score.Mask).ToList();
		var byMask = new Dictionary<int, QrCode> { [first.Mask] = first };
		for (int i = 0; i < copies; i++)
		{
			int mask = masks[i % masks.Count];
			if (!byMask.TryGetValue(mask, out var code))
			{
				code = QrCode.Make(text, options with { Mask = mask, Version = first.Version, Level = first.Level }).Code!;
				byMask[mask] = code;
			}
			codes.Add(code);
		}
		return codes;
	}

	/// <summary>A styled code's whole picture in centimetres when the code itself (the dark modules' square, no quiet
	/// zone) is codeCm wide.</summary>
	public static SizeF PictureCm(QrCode code, QrStyle style, QrWords? caption, double codeCm)
	{
		var unit = QrArt.Layout(code, style, caption, 1, Point.Empty).Whole.Size;
		double module = codeCm / code.Span;
		return new SizeF((float)(unit.Width * module), (float)(unit.Height * module));
	}

	/// <summary>How many cells of a size fit in an area, rows and columns, with a gap between them. One rule for the
	/// window's count and the printed page, so they agree; a hair's tolerance for a grid that fits exactly.</summary>
	public static (int Columns, int Rows) Grid(SizeF area, SizeF cell, float gap)
	{
		const float Hair = 0.01f;
		int columns = cell.Width <= 0 ? 0 : (int)Math.Floor((area.Width + gap + Hair) / (cell.Width + gap));
		int rows = cell.Height <= 0 ? 0 : (int)Math.Floor((area.Height + gap + Hair) / (cell.Height + gap));
		return (Math.Max(0, columns), Math.Max(0, rows));
	}

	/// <summary>The pages a number of codes takes.</summary>
	public static int Pages(int copies, (int Columns, int Rows) grid)
	{
		int each = grid.Columns * grid.Rows;
		return each == 0 ? 0 : (copies + each - 1) / each;
	}
}
