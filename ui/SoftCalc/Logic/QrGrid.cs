// QrGrid.cs - Reads a 21x21 QR code drawn with strokes thinner than its modules (owner 2026-12-29)
//
// The desktop's twin of the Android app's QrGrid.java and the web's grid.ts:
// change all three. Handwriting that runs through the middle of each dark
// module defeats ZXing: it takes loops of the writing for finder patterns,
// and it does not look at every module near enough to its middle, as a
// version 1 code has no alignment pattern to place the fourth corner by.
// Here the three finder patterns are looked for with the right distance
// between them, the corners are fitted to them, then the fourth is moved in
// small steps until the code's own error correction agrees. The answer is
// the corrected modules, for ZXing to read as a clean picture.

using System.Numerics;

namespace SoftCalc.Logic;

internal sealed class QrGrid
{
	private const int Size = 21;
	private const int Words = 26;
	private const double MaxMisfit = 0.2;    // finder points on the wrong side of the middle grey
	private const double MinContrast = 30;
	private const int Reach = 5;    // the fourth corner's steps each way
	private const double Step = 0.1;    // of a module
	private const int Codes = 2;    // places tried in one picture

	private static readonly int[] CheckWords = [10, 7, 17, 13];    // by the level's two bits: M, L, H, Q
	private static readonly int[] MaxWrong = [4, 3, 8, 6];    // words corrected at most: as in ISO/IEC 18004, but L one more, as zxing
	private static readonly (int Column, int Row)[] Finders = [(0, 0), (Size - 7, 0), (0, Size - 7)];
	private static readonly double[] Levels = [0.6, 0.75, 0.45];    // dark below this part of dark to light
	private static readonly int[] Groups = [1, 2, 4, 8, 15, 3, 6, 12, 9];    // bits: the corners moved together in the fit
	private static readonly (double Column, double Row, bool Dark)[] Points = FinderPoints();
	private static readonly (int X, int Y)[] Shifts = NearestShifts();
	private static readonly (int[] Exp, int[] Log) Field = Powers();
	private static readonly int[] Formats = FormatBits();
	private static readonly (int Row, int Column)[] Order = DataOrder();    // of each data bit
	private static readonly (int Row, int Column)[][] FormatPlaces = FormatRuns();

	private sealed class Centre
	{
		public double X, Y;
		public double Module;    // along a scan line
		public int Lines;    // that crossed it
	}

	private readonly int[] _grey;
	private readonly int _width, _height;

	private QrGrid(byte[] pixels, int width, int height, int part)
	{
		_width = width / part;
		_height = height / part;
		_grey = Smooth(Smaller(pixels, width, part, _width, _height), _width, _height);
	}

	/// <summary>So that the shorter side comes to 500 to 1000 pixels.</summary>
	public static int Part(int width, int height) => Math.Max(1, Math.Min(width, height) / 500);

	/// <summary>The modules ([row, column], true dark) of such a code in a picture (its brightness, row by row), read
	/// at one part-th of its size; null when none reads.</summary>
	public static bool[,]? Read(byte[] pixels, int width, int height, int part)
	{
		var grid = new QrGrid(pixels, width, height, part);
		foreach (var corners in grid.Places().Take(Codes))
		{
			if (grid.Search(corners) is { } modules)
			{
				return modules;
			}
		}
		return null;
	}

	//==================================================================
	//  Where a code may be
	//==================================================================
	// The corners (x, y of top left, top right, bottom right, bottom left) that three finder patterns
	// 14 modules apart give, the likeliest first
	private IEnumerable<double[]> Places()
	{
		var centres = Centres();
		var found = new List<(double Off, double[] Corners)>();
		foreach (var a in centres)
		{
			foreach (var b in centres)
			{
				foreach (var c in centres)
				{
					if (a == b || a == c || b == c)
					{
						continue;
					}
					// a the top left one, b to its right, c below
					double bx = b.X - a.X, by = b.Y - a.Y, cx = c.X - a.X, cy = c.Y - a.Y;
					double right = Math.Sqrt(bx * bx + by * by), down = Math.Sqrt(cx * cx + cy * cy);
					if ((bx * cy - by * cx) / (right * down) < 0.9)    // not square, or mirrored
					{
						continue;
					}
					// a scan line across a turned finder is longer by the angle
					double slant = Math.Max(Math.Abs(bx), Math.Abs(by)) / right;
					double module = (a.Module + b.Module + c.Module) / 3 * slant;
					double largest = Math.Max(a.Module, Math.Max(b.Module, c.Module));
					double smallest = Math.Min(a.Module, Math.Min(b.Module, c.Module));
					double off = Math.Abs(right / module / 14 - 1) + Math.Abs(down / module / 14 - 1)
						+ Math.Abs(right / down - 1) + largest / smallest - 1;
					if (off > 0.9)
					{
						continue;
					}
					double ux = bx / 14, uy = by / 14, vx = cx / 14, vy = cy / 14;
					double x = a.X - 3.5 * (ux + vx), y = a.Y - 3.5 * (uy + vy);
					found.Add((off, [x, y, x + Size * ux, y + Size * uy, x + Size * (ux + vx), y + Size * (uy + vy),
						x + Size * vx, y + Size * vy]));
				}
			}
		}
		return found.OrderBy(place => place.Off).Select(place => place.Corners);
	}

	// The finder patterns' middles, the ones most lines crossed first
	private List<Centre> Centres()
	{
		var dark = DarkerThanAround();
		var found = new List<Centre>();
		var runs = new int[5];
		for (int y = 1; y < _height; y += 2)
		{
			Array.Clear(runs);
			int count = 0, length = 0;    // runs ended so far on this line, the present one's length
			for (int x = 0; x < _width; x++)
			{
				length++;
				bool now = dark[y * _width + x];
				if (x + 1 < _width && dark[y * _width + x + 1] == now)
				{
					continue;
				}
				Array.Copy(runs, 1, runs, 0, 4);
				runs[4] = length;
				length = 0;
				count++;
				if (now && count >= 5 && FinderModule(runs) > 0)
				{
					AddCentre(found, dark, (int)(x + 1 - runs[4] - runs[3] - runs[2] / 2.0), y);
				}
			}
		}
		return found.OrderByDescending(centre => centre.Lines).Take(10).ToList();
	}

	// A line across a finder pattern was met at x, y: checked down and along, then joined to those met before
	private void AddCentre(List<Centre> found, bool[] dark, int x, int y)
	{
		if (Across(dark, x, y, 0, 1) is not { } down)
		{
			return;
		}
		double cy = y + 0.5 + down.Off;
		if (Across(dark, x, (int)cy, 1, 0) is not { } along
			|| Math.Max(along.Module, down.Module) > 1.6 * Math.Min(along.Module, down.Module))
		{
			return;
		}
		double cx = x + 0.5 + along.Off, module = (along.Module + down.Module) / 2;
		var same = found.Find(c => (c.X - cx) * (c.X - cx) + (c.Y - cy) * (c.Y - cy) <= 4 * module * module);
		if (same == null)
		{
			found.Add(new Centre { X = cx, Y = cy, Module = module, Lines = 1 });
			return;
		}
		int n = same.Lines++;
		same.X = (same.X * n + cx) / (n + 1);
		same.Y = (same.Y * n + cy) / (n + 1);
		same.Module = (same.Module * n + module) / (n + 1);
	}

	// The five runs through a dark point: how far their middle is from it, and the module size; null: no finder
	private (double Off, double Module)? Across(bool[] dark, int x, int y, int dx, int dy)
	{
		if (!dark[y * _width + x])
		{
			return null;
		}
		var runs = new int[5];
		runs[2] = 1;    // the point itself
		int before = 0;    // dark ones up to and with the point
		for (int way = -1; way <= 1; way += 2)
		{
			int px = x + way * dx, py = y + way * dy;
			for (int run = 2; run is >= 0 and < 5; run += way)
			{
				while (px >= 0 && py >= 0 && px < _width && py < _height && dark[py * _width + px] == (run % 2 == 0))
				{
					runs[run]++;
					px += way * dx;
					py += way * dy;
				}
				if (run == 2 && way < 0)
				{
					before = runs[2];
				}
			}
		}
		double module = FinderModule(runs);
		return module > 0 ? (runs[2] / 2.0 - before + 0.5, module) : null;
	}

	// The module size when the runs are 1 : 1 : 3 : 1 : 1, dark first; else 0
	private static double FinderModule(int[] runs)
	{
		double module = (runs[0] + runs[1] + runs[2] + runs[3] + runs[4]) / 7.0;
		if (module < 2)
		{
			return 0;
		}
		for (int i = 0; i < 5; i++)
		{
			if (Math.Abs(runs[i] - (i == 2 ? 3 : 1) * module) > (i == 2 ? 1.2 : 0.6) * module)
			{
				return 0;
			}
		}
		return module;
	}

	// Against the mean of the square around, a quarter of the picture wide: uneven light does not matter
	private bool[] DarkerThanAround()
	{
		int reach = Math.Min(_width, _height) / 8, line = _width + 1;
		var sums = new long[line * (_height + 1)];
		for (int y = 0; y < _height; y++)
		{
			long sum = 0;
			for (int x = 0; x < _width; x++)
			{
				sum += _grey[y * _width + x];
				sums[(y + 1) * line + x + 1] = sums[y * line + x + 1] + sum;
			}
		}
		var dark = new bool[_width * _height];
		for (int y = 0; y < _height; y++)
		{
			int top = Math.Max(0, y - reach), bottom = Math.Min(_height, y + reach + 1);
			for (int x = 0; x < _width; x++)
			{
				int left = Math.Max(0, x - reach), right = Math.Min(_width, x + reach + 1);
				long area = (bottom - top) * (right - left);
				long sum = sums[bottom * line + right] - sums[top * line + right] - sums[bottom * line + left] + sums[top * line + left];
				dark[y * _width + x] = _grey[y * _width + x] * area < sum - 4 * area;
			}
		}
		return dark;
	}

	// Averaged to one part-th of the size
	private static int[] Smaller(byte[] pixels, int fullWidth, int part, int width, int height)
	{
		var small = new int[width * height];
		for (int y = 0; y < height; y++)
		{
			for (int x = 0; x < width; x++)
			{
				int sum = 0;
				for (int j = 0; j < part; j++)
				{
					int from = (y * part + j) * fullWidth + x * part;
					for (int i = 0; i < part; i++)
					{
						sum += pixels[from + i];
					}
				}
				small[y * width + x] = sum / (part * part);
			}
		}
		return small;
	}

	// Weights 1 2 3 2 1 along and down: a screen's own dots and the camera's noise go
	private static int[] Smooth(int[] pixels, int width, int height)
	{
		var along = new int[pixels.Length];
		var both = new int[pixels.Length];
		for (int y = 0; y < height; y++)
		{
			int row = y * width;
			for (int x = 0; x < width; x++)
			{
				along[row + x] = pixels[row + Math.Max(0, x - 2)] + 2 * pixels[row + Math.Max(0, x - 1)] + 3 * pixels[row + x]
					+ 2 * pixels[row + Math.Min(width - 1, x + 1)] + pixels[row + Math.Min(width - 1, x + 2)];
			}
		}
		for (int y = 0; y < height; y++)
		{
			int a = Math.Max(0, y - 2) * width, b = Math.Max(0, y - 1) * width, c = y * width;
			int d = Math.Min(height - 1, y + 1) * width, e = Math.Min(height - 1, y + 2) * width;
			for (int x = 0; x < width; x++)
			{
				both[c + x] = (along[a + x] + 2 * along[b + x] + 3 * along[c + x] + 2 * along[d + x] + along[e + x]) / 81;
			}
		}
		return both;
	}

	//==================================================================
	//  The code at one place
	//==================================================================
	private bool[,]? Search(double[] found)
	{
		double module = Math.Sqrt(Math.Pow(found[2] - found[0], 2) + Math.Pow(found[3] - found[1], 2)) / Size;
		if (module < 3)
		{
			return null;
		}
		var corners = Fit(found, module);
		if (MapTo(corners) is not { } map)
		{
			return null;
		}
		var seen = Points.Select(point => (Value: At(map, point.Column, point.Row), point.Dark)).ToList();
		double dark = seen.Where(point => point.Dark).Average(point => point.Value);
		double light = seen.Where(point => !point.Dark).Average(point => point.Value);
		if (light - dark < MinContrast
			|| seen.Count(point => point.Value < (dark + light) / 2 != point.Dark) > seen.Count * MaxMisfit)
		{
			return null;
		}

		var values = new int[Size, Size];
		var modules = new bool[Size, Size];
		var moved = (double[])corners.Clone();
		foreach (var (dx, dy) in Shifts)
		{
			moved[4] = corners[4] + dx * Step * module;
			moved[5] = corners[5] + dy * Step * module;
			if (MapTo(moved) is not { } placed)
			{
				continue;
			}
			for (int row = 0; row < Size; row++)
			{
				for (int column = 0; column < Size; column++)
				{
					values[row, column] = At(placed, column + 0.5, row + 0.5);
				}
			}
			foreach (double level in Levels)
			{
				double middle = dark + (light - dark) * level;
				for (int row = 0; row < Size; row++)
				{
					for (int column = 0; column < Size; column++)
					{
						modules[row, column] = values[row, column] < middle;
					}
				}
				if (Correct(modules) is { } corrected)
				{
					return corrected;
				}
			}
		}
		return null;
	}

	// The corners moved, in halving steps, while the finder patterns fit better
	private double[] Fit(double[] corners, double module)
	{
		var best = corners;
		long least = Misfit(best);
		for (double step = module; step > module * 0.03; step /= 2)
		{
			bool better = true;
			for (int round = 0; better && round < 20; round++)
			{
				better = false;
				foreach (int group in Groups)
				{
					for (int way = 0; way < 4; way++)
					{
						var next = (double[])best.Clone();
						for (int i = 0; i < 4; i++)
						{
							if ((group >> i & 1) != 0)
							{
								next[2 * i + way / 2] += way % 2 == 0 ? step : -step;
							}
						}
						long cost = Misfit(next);
						if (cost < least)
						{
							least = cost;
							best = next;
							better = true;
						}
					}
				}
			}
		}
		return best;
	}

	private long Misfit(double[] corners)
	{
		if (MapTo(corners) is not { } map)
		{
			return long.MaxValue;
		}
		long sum = 0;
		foreach (var (column, row, dark) in Points)
		{
			int value = At(map, column, row);
			sum += dark ? value : 255 - value;
		}
		return sum;
	}

	private int At(double[] map, double column, double row)
	{
		double w = map[6] * column + map[7] * row + 1;
		int x = (int)((map[0] * column + map[1] * row + map[2]) / w);
		int y = (int)((map[3] * column + map[4] * row + map[5]) / w);
		return _grey[Math.Clamp(y, 0, _height - 1) * _width + Math.Clamp(x, 0, _width - 1)];
	}

	// The perspective map from the module square to the four corners; null when they make none
	private static double[]? MapTo(double[] corners)
	{
		double x0 = corners[0], y0 = corners[1], x1 = corners[2], y1 = corners[3];
		double x2 = corners[4], y2 = corners[5], x3 = corners[6], y3 = corners[7];
		double dx1 = x1 - x2, dx2 = x3 - x2, dy1 = y1 - y2, dy2 = y3 - y2;
		double sx = x0 - x1 + x2 - x3, sy = y0 - y1 + y2 - y3;
		double area = dx1 * dy2 - dx2 * dy1;
		if (Math.Abs(area) < 1)
		{
			return null;
		}
		double g = (sx * dy2 - dx2 * sy) / area, h = (dx1 * sy - sx * dy1) / area;
		return
		[
			(x1 - x0 + g * x1) / Size, (x3 - x0 + h * x3) / Size, x0,
			(y1 - y0 + g * y1) / Size, (y3 - y0 + h * y3) / Size, y0,
			g / Size, h / Size,
		];
	}

	// Points on the three finder patterns and the light band around them: near and far from the edges
	// alike, or a shift of a quarter module would not show (spacing chosen on 193 pictures)
	private static (double Column, double Row, bool Dark)[] FinderPoints()
	{
		const int side = 26;
		var points = new List<(double, double, bool)>();
		foreach (var (column, row) in Finders)
		{
			for (int i = 0; i < side * side; i++)
			{
				double x = -0.875 + i / side * 0.35, y = -0.875 + i % side * 0.35;
				double far = Math.Max(Math.Abs(x - 3.5), Math.Abs(y - 3.5));
				points.Add((column + x, row + y, far is < 1.5 or > 2.5 and < 3.5));
			}
		}
		return points.ToArray();
	}

	private static (int X, int Y)[] NearestShifts() =>
		(from y in Enumerable.Range(-Reach, 2 * Reach + 1)
			from x in Enumerable.Range(-Reach, 2 * Reach + 1)
			orderby x * x + y * y
			select (x, y)).ToArray();

	//==================================================================
	//  The code itself (ISO/IEC 18004, version 1)
	//==================================================================
	/// <summary>The code these modules are, its errors corrected; null when there are too many.</summary>
	internal static bool[,]? Correct(bool[,] modules)
	{
		int format = 0, nearest = 4;    // a format is told apart up to 3 wrong bits
		foreach (var run in FormatPlaces)
		{
			int bits = run.Aggregate(0, (sum, place) => sum << 1 | (modules[place.Row, place.Column] ? 1 : 0));
			for (int data = 0; data < 32; data++)
			{
				int far = BitOperations.PopCount((uint)(bits ^ Formats[data]));
				if (far < nearest)
				{
					nearest = far;
					format = data;
				}
			}
		}
		if (nearest > 3)
		{
			return null;
		}
		var words = new int[Words];
		for (int i = 0; i < Order.Length; i++)
		{
			var (row, column) = Order[i];
			words[i / 8] = words[i / 8] << 1 | (modules[row, column] != Masked(format & 7, row, column) ? 1 : 0);
		}
		return CorrectWords(words, CheckWords[format >> 3], MaxWrong[format >> 3]) ? Build(words, format) : null;
	}

	// The whole symbol of these words; format: the level's two bits, then the mask's three
	private static bool[,] Build(int[] words, int format)
	{
		var modules = new bool[Size, Size];
		foreach (var (left, top) in Finders)
		{
			for (int row = 0; row < 7; row++)
			{
				for (int column = 0; column < 7; column++)
				{
					modules[top + row, left + column] = Math.Max(Math.Abs(row - 3), Math.Abs(column - 3)) != 2;
				}
			}
		}
		for (int i = 8; i < Size - 8; i++)
		{
			modules[6, i] = modules[i, 6] = i % 2 == 0;
		}
		modules[Size - 8, 8] = true;    // the one always dark
		foreach (var run in FormatPlaces)
		{
			for (int i = 0; i < 15; i++)
			{
				modules[run[i].Row, run[i].Column] = (Formats[format] >> (14 - i) & 1) != 0;
			}
		}
		for (int i = 0; i < Order.Length; i++)
		{
			var (row, column) = Order[i];
			modules[row, column] = (words[i / 8] >> (7 - i % 8) & 1) != 0 != Masked(format & 7, row, column);
		}
		return modules;
	}

	// Reed-Solomon: the wrong words put right in place (Berlekamp-Massey, then the values by elimination)
	private static bool CorrectWords(int[] words, int checks, int maxWrong)
	{
		var signs = Syndromes(words, checks);
		if (signs.All(sign => sign == 0))
		{
			return true;
		}
		var locator = new int[checks + 1];
		locator[0] = 1;
		var before = (int[])locator.Clone();
		int wrong = 0, gap = 1, last = 1;
		for (int k = 0; k < checks; k++)
		{
			int off = signs[k];
			for (int i = 1; i <= wrong; i++)
			{
				off ^= Times(locator[i], signs[k - i]);
			}
			if (off == 0)
			{
				gap++;
				continue;
			}
			var kept = (int[])locator.Clone();
			int factor = Over(off, last);
			for (int i = 0; i + gap <= checks; i++)
			{
				locator[i + gap] ^= Times(factor, before[i]);
			}
			if (2 * wrong <= k)
			{
				wrong = k + 1 - wrong;
				before = kept;
				last = off;
				gap = 1;
			}
			else
			{
				gap++;
			}
		}
		if (wrong > maxWrong)
		{
			return false;
		}
		var powers = new List<int>();    // each wrong word, counted from the last
		for (int power = 0; power < words.Length; power++)
		{
			int sum = 0;
			for (int i = wrong; i >= 0; i--)
			{
				sum = Times(sum, Field.Exp[(255 - power) % 255]) ^ locator[i];
			}
			if (sum == 0)
			{
				powers.Add(power);
			}
		}
		if (powers.Count != wrong)
		{
			return false;
		}
		var rows = Enumerable.Range(0, wrong)
			.Select(i => powers.Select(power => Field.Exp[power * i % 255]).Append(signs[i]).ToArray()).ToArray();
		for (int i = 0; i < wrong; i++)
		{
			int pivot = Array.FindIndex(rows, i, row => row[i] != 0);
			if (pivot < 0)
			{
				return false;
			}
			(rows[i], rows[pivot]) = (rows[pivot], rows[i]);
			int first = rows[i][i];
			rows[i] = rows[i].Select(value => Over(value, first)).ToArray();
			for (int j = 0; j < wrong; j++)
			{
				int factor = rows[j][i];
				for (int k = i; j != i && k <= wrong; k++)
				{
					rows[j][k] ^= Times(factor, rows[i][k]);
				}
			}
		}
		for (int i = 0; i < wrong; i++)
		{
			words[words.Length - 1 - powers[i]] ^= rows[i][wrong];
		}
		return Syndromes(words, checks).All(sign => sign == 0);
	}

	private static int[] Syndromes(int[] words, int checks) =>
		Enumerable.Range(0, checks).Select(i => words.Aggregate(0, (sum, word) => Times(sum, Field.Exp[i]) ^ word)).ToArray();

	private static int Times(int a, int b) => a == 0 || b == 0 ? 0 : Field.Exp[Field.Log[a] + Field.Log[b]];

	private static int Over(int a, int b) => a == 0 ? 0 : Field.Exp[Field.Log[a] + 255 - Field.Log[b]];

	private static (int[] Exp, int[] Log) Powers()
	{
		var exp = new int[510];
		var log = new int[256];
		for (int i = 0, x = 1; i < 255; i++)
		{
			exp[i] = exp[i + 255] = x;
			log[x] = i;
			x <<= 1;
			if (x > 255)
			{
				x ^= 0x11d;
			}
		}
		return (exp, log);
	}

	private static int[] FormatBits() => Enumerable.Range(0, 32).Select(data =>
	{
		int rest = data << 10;
		for (int i = 14; i >= 10; i--)
		{
			if ((rest >> i & 1) != 0)
			{
				rest ^= 0x537 << (i - 10);
			}
		}
		return (data << 10 | rest) ^ 0x5412;
	}).ToArray();

	private static bool Masked(int mask, int row, int column)
	{
		int product = row * column;
		return mask switch
		{
			0 => (row + column) % 2 == 0,
			1 => row % 2 == 0,
			2 => column % 3 == 0,
			3 => (row + column) % 3 == 0,
			4 => (row / 2 + column / 3) % 2 == 0,
			5 => product % 2 + product % 3 == 0,
			6 => (product % 2 + product % 3) % 2 == 0,
			_ => ((row + column) % 2 + product % 3) % 2 == 0,
		};
	}

	// Two columns at a time from the right, up and down in turn, past the finders, the format and the timing lines
	private static (int Row, int Column)[] DataOrder()
	{
		var order = new List<(int, int)>();
		bool up = true;
		for (int right = Size - 1; right > 0; right -= 2)
		{
			if (right == 6)
			{
				right--;
			}
			for (int i = 0; i < Size; i++)
			{
				int row = up ? Size - 1 - i : i;
				for (int column = right; column > right - 2; column--)
				{
					bool isFixed = row == 6 || column == 6 || (row < 9 && (column < 9 || column >= Size - 8))
						|| (row >= Size - 8 && column < 9);
					if (!isFixed)
					{
						order.Add((row, column));
					}
				}
			}
			up = !up;
		}
		return order.ToArray();
	}

	// The format's 15 bits, first bit first: around the top left finder, then by the other two
	private static (int Row, int Column)[][] FormatRuns() =>
	[
		Enumerable.Range(0, 15).Select(i => i < 8 ? (8, i < 6 ? i : i + 1) : (i == 8 ? 7 : 14 - i, 8)).ToArray(),
		Enumerable.Range(0, 15).Select(i => i < 7 ? (Size - 1 - i, 8) : (8, Size - 15 + i)).ToArray(),
	];
}
