// QrGrid.java - Reads a 21x21 QR code drawn with strokes thinner than its modules
//
// Handwriting that runs through the middle of each dark module (owner
// 2026-12-29) defeats zxing-cpp twice: it takes loops of the writing for
// finder patterns, and it does not look at every module near enough to its
// middle, as a version 1 code has no alignment pattern to place the fourth
// corner by. Here the three finder patterns are looked for with the right
// distance between them, the corners are fitted to them, then the fourth is
// moved in small steps until the code's own error correction agrees. The
// answer is the corrected modules, for the ordinary reader to read as a
// clean picture.
//
// Plain Java, without Android's classes, so that it runs in the unit tests.
// Its twins are web/app/src/lib/qr/grid.ts and ui/SoftCalc/Logic/QrGrid.cs:
// change all three.

package io.github.tuinui98.softcalc;

import java.util.ArrayList;
import java.util.Arrays;
import java.util.List;

final class QrGrid
{
	static final int SIZE = 21;
	private static final int WORDS = 26;
	private static final int[] CHECK_WORDS = { 10, 7, 17, 13 };    // by the level's two bits: M, L, H, Q
	private static final int[] MAX_WRONG = { 4, 3, 8, 6 };    // words corrected at most: as in ISO/IEC 18004, but L one more, as zxing
	private static final int[][] FINDERS = { { 0, 0 }, { SIZE - 7, 0 }, { 0, SIZE - 7 } };    // column, row
	private static final double MAX_MISFIT = 0.2;    // finder points on the wrong side of the middle grey
	private static final double MIN_CONTRAST = 30;
	private static final double[] LEVELS = { 0.6, 0.75, 0.45 };    // dark below this part of dark to light
	private static final int REACH = 5;    // the fourth corner's steps each way
	private static final double STEP = 0.1;    // of a module
	private static final double[][] POINTS = finderPoints();    // column, row, 1 dark or 0 light
	private static final int[][] SHIFTS = shifts();
	private static final int[] EXP = new int[510];
	private static final int[] LOG = new int[256];
	private static final int[] FORMATS = new int[32];
	private static final int[][] ORDER = dataOrder();    // row, column of each data bit
	private static final int[][][] FORMAT_PLACES = formatPlaces();

	static
	{
		int x = 1;
		for (int i = 0; i < 255; i++)
		{
			EXP[i] = EXP[i + 255] = x;
			LOG[x] = i;
			x <<= 1;
			if (x > 255)
				x ^= 0x11d;
		}
		for (int data = 0; data < 32; data++)
		{
			int rest = data << 10;
			for (int i = 14; i >= 10; i--)
				if ((rest >> i & 1) != 0)
					rest ^= 0x537 << (i - 10);
			FORMATS[data] = (data << 10 | rest) ^ 0x5412;
		}
	}

	private static final int HALVED_OVER = 700;    // a larger picture is read at half its size
	private static final int CODES = 2;    // places tried in one picture

	private final int[] grey;
	private final int width, height;

	private QrGrid(int[] pixels, int width, int height)
	{
		this.width = width;
		this.height = height;
		grey = smooth(pixels, width, height);
	}

	// pixels: brightness, row by row. The modules ([row][column], true dark), or null when no code reads
	static boolean[][] read(byte[] pixels, int width, int height)
	{
		int part = Math.min(width, height) > HALVED_OVER ? 2 : 1;
		int w = width / part, h = height / part;
		int[] small = new int[w * h];
		for (int y = 0; y < h; y++)
		{
			for (int x = 0; x < w; x++)
			{
				int from = y * part * width + x * part;
				small[y * w + x] = part == 1 ? pixels[from] & 0xff
					: ((pixels[from] & 0xff) + (pixels[from + 1] & 0xff) + (pixels[from + width] & 0xff) + (pixels[from + width + 1] & 0xff)) / 4;
			}
		}
		QrGrid grid = new QrGrid(small, w, h);
		int tries = 0;
		for (double[] corners : grid.places())
		{
			boolean[][] modules = tries++ < CODES ? grid.search(corners) : null;
			if (modules != null)
				return modules;
		}
		return null;
	}

	//==================================================================
	//  Where a code may be
	//==================================================================
	// The corners (x, y of top left, top right, bottom right, bottom left) that three finder patterns
	// 14 modules apart give, the likeliest first
	private List<double[]> places()
	{
		List<double[]> centres = centres();
		List<double[]> found = new ArrayList<>();    // eight corner values, then how far from a true square
		for (double[] a : centres)
		{
			for (double[] b : centres)
			{
				for (double[] c : centres)
				{
					if (a == b || a == c || b == c)
						continue;
					// a the top left one, b to its right, c below
					double bx = b[0] - a[0], by = b[1] - a[1], cx = c[0] - a[0], cy = c[1] - a[1];
					double right = Math.hypot(bx, by), down = Math.hypot(cx, cy);
					double turn = (bx * cy - by * cx) / (right * down);
					if (turn < 0.9)    // not square, or mirrored
						continue;
					// a scan line across a turned finder is longer by the angle
					double slant = Math.max(Math.abs(bx), Math.abs(by)) / right;
					double module = (a[2] + b[2] + c[2]) / 3 * slant;
					double off = Math.abs(right / module / 14 - 1) + Math.abs(down / module / 14 - 1) + Math.abs(right / down - 1)
						+ (Math.max(a[2], Math.max(b[2], c[2])) / Math.min(a[2], Math.min(b[2], c[2])) - 1);
					if (off > 0.9)
						continue;
					double ux = bx / 14, uy = by / 14, vx = cx / 14, vy = cy / 14;
					double x = a[0] - 3.5 * (ux + vx), y = a[1] - 3.5 * (uy + vy);
					found.add(new double[] { x, y, x + SIZE * ux, y + SIZE * uy, x + SIZE * (ux + vx), y + SIZE * (uy + vy),
						x + SIZE * vx, y + SIZE * vy, off });
				}
			}
		}
		found.sort((a, b) -> Double.compare(a[8], b[8]));
		return found;
	}

	// The finder patterns' middles: x, y, module size along a scan line, lines that crossed it
	private List<double[]> centres()
	{
		boolean[] dark = darkerThanAround();
		List<double[]> centres = new ArrayList<>();
		int[] runs = new int[5];
		for (int y = 1; y < height; y += 2)
		{
			Arrays.fill(runs, 0);
			int count = 0, length = 0;    // runs ended so far on this line, the present one's length
			for (int x = 0; x < width; x++)
			{
				length++;
				boolean now = dark[y * width + x];
				if (x + 1 < width && dark[y * width + x + 1] == now)
					continue;
				System.arraycopy(runs, 1, runs, 0, 4);
				runs[4] = length;
				length = 0;
				count++;
				if (!now || count < 5 || !finderRuns(runs))
					continue;
				add(centres, dark, x + 1 - runs[4] - runs[3] - runs[2] / 2.0, y);
			}
		}
		centres.sort((a, b) -> Double.compare(b[3], a[3]));
		return centres.size() > 10 ? centres.subList(0, 10) : centres;
	}

	// A line across a finder pattern was met at x, y: checked down and along, then joined to those met before
	private void add(List<double[]> centres, boolean[] dark, double x, int y)
	{
		double[] down = across(dark, (int) x, y, 0, 1);
		if (down == null)
			return;
		double cy = y + 0.5 + down[0];
		double[] along = across(dark, (int) x, (int) cy, 1, 0);
		if (along == null || Math.max(along[1], down[1]) > 1.6 * Math.min(along[1], down[1]))
			return;
		double cx = (int) x + 0.5 + along[0], module = (along[1] + down[1]) / 2;
		for (double[] centre : centres)
		{
			if (Math.hypot(centre[0] - cx, centre[1] - cy) > 2 * module)
				continue;
			double n = centre[3];
			centre[0] = (centre[0] * n + cx) / (n + 1);
			centre[1] = (centre[1] * n + cy) / (n + 1);
			centre[2] = (centre[2] * n + module) / (n + 1);
			centre[3]++;
			return;
		}
		centres.add(new double[] { cx, cy, module, 1 });
	}

	// The five runs through a dark point: how far their middle is from it, and the module size; null: no finder
	private double[] across(boolean[] dark, int x, int y, int dx, int dy)
	{
		if (!dark[y * width + x])
			return null;
		int[] runs = new int[5];
		for (int way = -1; way <= 1; way += 2)
		{
			int px = x + way * dx, py = y + way * dy;
			for (int run = 2; run != 2 + 3 * way; run += way)
			{
				while (px >= 0 && py >= 0 && px < width && py < height && dark[py * width + px] == (run % 2 == 0))
				{
					runs[run]++;
					px += way * dx;
					py += way * dy;
				}
			}
			if (way < 0)
				runs[2]++;    // the point itself
		}
		if (!finderRuns(runs))
			return null;
		int before = 0;
		for (int px = x, py = y; px >= 0 && py >= 0 && dark[py * width + px]; px -= dx, py -= dy)
			before++;
		return new double[] { runs[2] / 2.0 - before + 0.5, (runs[0] + runs[1] + runs[2] + runs[3] + runs[4]) / 7.0 };
	}

	// 1 : 1 : 3 : 1 : 1, dark first
	private static boolean finderRuns(int[] runs)
	{
		double module = (runs[0] + runs[1] + runs[2] + runs[3] + runs[4]) / 7.0;
		if (module < 2)
			return false;
		for (int i = 0; i < 5; i++)
			if (Math.abs(runs[i] - (i == 2 ? 3 : 1) * module) > (i == 2 ? 1.2 : 0.6) * module)
				return false;
		return true;
	}

	// Against the mean of the square around, a quarter of the picture wide: uneven light does not matter
	private boolean[] darkerThanAround()
	{
		int reach = Math.min(width, height) / 8, line = width + 1;
		int[] sums = new int[line * (height + 1)];
		for (int y = 0; y < height; y++)
		{
			int sum = 0;
			for (int x = 0; x < width; x++)
			{
				sum += grey[y * width + x];
				sums[(y + 1) * line + x + 1] = sums[y * line + x + 1] + sum;
			}
		}
		boolean[] dark = new boolean[width * height];
		for (int y = 0; y < height; y++)
		{
			int top = Math.max(0, y - reach), bottom = Math.min(height, y + reach + 1);
			for (int x = 0; x < width; x++)
			{
				int left = Math.max(0, x - reach), right = Math.min(width, x + reach + 1);
				int sum = sums[bottom * line + right] - sums[top * line + right] - sums[bottom * line + left] + sums[top * line + left];
				dark[y * width + x] = grey[y * width + x] * (bottom - top) * (right - left) < sum - 4 * (bottom - top) * (right - left);
			}
		}
		return dark;
	}

	//==================================================================
	//  The code at one place
	//==================================================================

	private boolean[][] search(double[] found)
	{
		double module = Math.hypot(found[2] - found[0], found[3] - found[1]) / SIZE;
		if (module < 3)
			return null;
		double[] corners = fit(found, module);
		double[] map = mapTo(corners);
		if (map == null)
			return null;
		double dark = 0, light = 0;
		int darks = 0;
		for (double[] point : POINTS)
		{
			int value = at(map, point[0], point[1]);
			if (point[2] > 0)
			{
				dark += value;
				darks++;
			}
			else
				light += value;
		}
		dark /= darks;
		light /= POINTS.length - darks;
		if (light - dark < MIN_CONTRAST)
			return null;
		int wrong = 0;
		for (double[] point : POINTS)
			if (at(map, point[0], point[1]) < (dark + light) / 2 != point[2] > 0)
				wrong++;
		if (wrong > POINTS.length * MAX_MISFIT)
			return null;

		int[][] values = new int[SIZE][SIZE];
		boolean[][] modules = new boolean[SIZE][SIZE];
		double[] moved = corners.clone();
		for (int[] shift : SHIFTS)
		{
			moved[4] = corners[4] + shift[0] * STEP * module;
			moved[5] = corners[5] + shift[1] * STEP * module;
			map = mapTo(moved);
			if (map == null)
				continue;
			for (int row = 0; row < SIZE; row++)
				for (int column = 0; column < SIZE; column++)
					values[row][column] = at(map, column + 0.5, row + 0.5);
			for (double level : LEVELS)
			{
				double middle = dark + (light - dark) * level;
				for (int row = 0; row < SIZE; row++)
					for (int column = 0; column < SIZE; column++)
						modules[row][column] = values[row][column] < middle;
				boolean[][] corrected = correct(modules);
				if (corrected != null)
					return corrected;
			}
		}
		return null;
	}

	//==================================================================
	//  The grid on the picture
	//==================================================================
	// The corners moved, in halving steps, while the finder patterns fit better
	private double[] fit(double[] corners, double module)
	{
		int[] groups = { 1, 2, 4, 8, 15, 3, 6, 12, 9 };    // bits: the corners moved together
		double[] best = corners.clone();
		double least = misfit(best);
		for (double step = module; step > module * 0.03; step /= 2)
		{
			boolean better = true;
			for (int round = 0; better && round < 20; round++)
			{
				better = false;
				for (int group : groups)
				{
					for (int way = 0; way < 4; way++)
					{
						double[] next = best.clone();
						for (int i = 0; i < 4; i++)
							if ((group >> i & 1) != 0)
								next[2 * i + way / 2] += way % 2 == 0 ? step : -step;
						double cost = misfit(next);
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

	private double misfit(double[] corners)
	{
		double[] map = mapTo(corners);
		if (map == null)
			return Double.MAX_VALUE;
		long sum = 0;
		for (double[] point : POINTS)
		{
			int value = at(map, point[0], point[1]);
			sum += point[2] > 0 ? value : 255 - value;
		}
		return sum;
	}

	private int at(double[] map, double column, double row)
	{
		double w = map[6] * column + map[7] * row + 1;
		int x = (int) ((map[0] * column + map[1] * row + map[2]) / w);
		int y = (int) ((map[3] * column + map[4] * row + map[5]) / w);
		x = Math.max(0, Math.min(width - 1, x));
		y = Math.max(0, Math.min(height - 1, y));
		return grey[y * width + x];
	}

	// The perspective map from the module square to the four corners; null when they make none
	private static double[] mapTo(double[] corners)
	{
		double x0 = corners[0], y0 = corners[1], x1 = corners[2], y1 = corners[3];
		double x2 = corners[4], y2 = corners[5], x3 = corners[6], y3 = corners[7];
		double dx1 = x1 - x2, dx2 = x3 - x2, dy1 = y1 - y2, dy2 = y3 - y2;
		double sx = x0 - x1 + x2 - x3, sy = y0 - y1 + y2 - y3;
		double area = dx1 * dy2 - dx2 * dy1;
		if (Math.abs(area) < 1)
			return null;
		double g = (sx * dy2 - dx2 * sy) / area, h = (dx1 * sy - sx * dy1) / area;
		return new double[] {
			(x1 - x0 + g * x1) / SIZE, (x3 - x0 + h * x3) / SIZE, x0,
			(y1 - y0 + g * y1) / SIZE, (y3 - y0 + h * y3) / SIZE, y0,
			g / SIZE, h / SIZE };
	}

	// Weights 1 2 3 2 1 along and down: a screen's own dots and the camera's noise go
	private static int[] smooth(int[] pixels, int width, int height)
	{
		int[] along = new int[width * height];
		int[] both = new int[width * height];
		for (int y = 0; y < height; y++)
		{
			int row = y * width;
			for (int x = 0; x < width; x++)
			{
				int a = row + Math.max(0, x - 2), b = row + Math.max(0, x - 1);
				int d = row + Math.min(width - 1, x + 1), e = row + Math.min(width - 1, x + 2);
				along[row + x] = pixels[a] + 2 * pixels[b] + 3 * pixels[row + x]
					+ 2 * pixels[d] + pixels[e];
			}
		}
		for (int y = 0; y < height; y++)
		{
			int a = Math.max(0, y - 2) * width, b = Math.max(0, y - 1) * width, c = y * width;
			int d = Math.min(height - 1, y + 1) * width, e = Math.min(height - 1, y + 2) * width;
			for (int x = 0; x < width; x++)
				both[c + x] = (along[a + x] + 2 * along[b + x] + 3 * along[c + x] + 2 * along[d + x] + along[e + x]) / 81;
		}
		return both;
	}

	// Points on the three finder patterns and the light band around them: near and far from the edges
	// alike, or a shift of a quarter module would not show (spacing chosen on 193 pictures)
	private static double[][] finderPoints()
	{
		int side = 26;
		double[][] points = new double[3 * side * side][];
		int count = 0;
		for (int[] finder : FINDERS)
		{
			for (int i = 0; i < side; i++)
			{
				for (int j = 0; j < side; j++)
				{
					double x = -0.875 + i * 0.35, y = -0.875 + j * 0.35;
					double out = Math.max(Math.abs(x - 3.5), Math.abs(y - 3.5));
					boolean dark = out < 1.5 || out > 2.5 && out < 3.5;
					points[count++] = new double[] { finder[0] + x, finder[1] + y, dark ? 1 : 0 };
				}
			}
		}
		return points;
	}

	// Nearest first
	private static int[][] shifts()
	{
		int side = 2 * REACH + 1;
		int[][] list = new int[side * side][];
		for (int i = 0; i < list.length; i++)
			list[i] = new int[] { i % side - REACH, i / side - REACH };
		Arrays.sort(list, (a, b) -> Integer.compare(a[0] * a[0] + a[1] * a[1], b[0] * b[0] + b[1] * b[1]));
		return list;
	}

	//==================================================================
	//  The code itself (ISO/IEC 18004, version 1)
	//==================================================================
	// The code these modules are, its errors corrected; null when there are too many
	static boolean[][] correct(boolean[][] modules)
	{
		int format = 0, nearest = 4;    // a format is told apart up to 3 wrong bits
		for (int[][] places : FORMAT_PLACES)
		{
			int bits = 0;
			for (int[] place : places)
				bits = bits << 1 | (modules[place[0]][place[1]] ? 1 : 0);
			for (int data = 0; data < 32; data++)
			{
				int far = Integer.bitCount(bits ^ FORMATS[data]);
				if (far < nearest)
				{
					nearest = far;
					format = data;
				}
			}
		}
		if (nearest > 3)
			return null;
		int[] words = new int[WORDS];
		for (int i = 0; i < ORDER.length; i++)
		{
			int row = ORDER[i][0], column = ORDER[i][1];
			words[i / 8] = words[i / 8] << 1 | (modules[row][column] != masked(format & 7, row, column) ? 1 : 0);
		}
		return correctWords(words, CHECK_WORDS[format >> 3], MAX_WRONG[format >> 3]) ? build(words, format) : null;
	}

	// The whole symbol of these words; format: the level's two bits, then the mask's three
	static boolean[][] build(int[] words, int format)
	{
		boolean[][] modules = new boolean[SIZE][SIZE];
		for (int[] finder : FINDERS)
		{
			for (int row = 0; row < 7; row++)
			{
				for (int column = 0; column < 7; column++)
				{
					int out = Math.max(Math.abs(row - 3), Math.abs(column - 3));
					modules[finder[1] + row][finder[0] + column] = out != 2;
				}
			}
		}
		for (int i = 8; i < SIZE - 8; i++)
			modules[6][i] = modules[i][6] = i % 2 == 0;
		modules[SIZE - 8][8] = true;    // the one always dark
		for (int[][] places : FORMAT_PLACES)
			for (int i = 0; i < 15; i++)
				modules[places[i][0]][places[i][1]] = (FORMATS[format] >> (14 - i) & 1) != 0;
		for (int i = 0; i < ORDER.length; i++)
		{
			int row = ORDER[i][0], column = ORDER[i][1];
			modules[row][column] = (words[i / 8] >> (7 - i % 8) & 1) != 0 != masked(format & 7, row, column);
		}
		return modules;
	}

	// Reed-Solomon: the wrong words put right in place (Berlekamp-Massey, then the values by elimination)
	static boolean correctWords(int[] words, int checks, int maxWrong)
	{
		int[] syndromes = syndromes(words, checks);
		if (allZero(syndromes))
			return true;
		int[] locator = new int[checks + 1], before = new int[checks + 1];
		locator[0] = before[0] = 1;
		int wrong = 0, gap = 1, last = 1;
		for (int k = 0; k < checks; k++)
		{
			int off = syndromes[k];
			for (int i = 1; i <= wrong; i++)
				off ^= times(locator[i], syndromes[k - i]);
			if (off == 0)
			{
				gap++;
				continue;
			}
			int[] kept = locator.clone();
			int factor = over(off, last);
			for (int i = 0; i + gap <= checks; i++)
				locator[i + gap] ^= times(factor, before[i]);
			if (2 * wrong <= k)
			{
				wrong = k + 1 - wrong;
				before = kept;
				last = off;
				gap = 1;
			}
			else
				gap++;
		}
		if (wrong > maxWrong)
			return false;
		int[] powers = new int[wrong];    // each wrong word, counted from the last
		int count = 0;
		for (int power = 0; power < words.length; power++)
		{
			int sum = 0;
			for (int i = wrong; i >= 0; i--)
				sum = times(sum, EXP[(255 - power) % 255]) ^ locator[i];
			if (sum == 0)
			{
				if (count == wrong)
					return false;
				powers[count++] = power;
			}
		}
		if (count != wrong)
			return false;
		int[][] rows = new int[wrong][wrong + 1];
		for (int i = 0; i < wrong; i++)
		{
			for (int j = 0; j < wrong; j++)
				rows[i][j] = EXP[powers[j] * i % 255];
			rows[i][wrong] = syndromes[i];
		}
		for (int i = 0; i < wrong; i++)
		{
			int pivot = i;
			while (pivot < wrong && rows[pivot][i] == 0)
				pivot++;
			if (pivot == wrong)
				return false;
			int[] row = rows[pivot];
			rows[pivot] = rows[i];
			rows[i] = row;
			int first = row[i];
			for (int k = i; k <= wrong; k++)
				row[k] = over(row[k], first);
			for (int j = 0; j < wrong; j++)
			{
				int factor = rows[j][i];
				if (j == i || factor == 0)
					continue;
				for (int k = i; k <= wrong; k++)
					rows[j][k] ^= times(factor, row[k]);
			}
		}
		for (int i = 0; i < wrong; i++)
			words[words.length - 1 - powers[i]] ^= rows[i][wrong];
		return allZero(syndromes(words, checks));
	}

	private static int[] syndromes(int[] words, int checks)
	{
		int[] list = new int[checks];
		for (int i = 0; i < checks; i++)
			for (int word : words)
				list[i] = times(list[i], EXP[i]) ^ word;
		return list;
	}

	private static boolean allZero(int[] list)
	{
		for (int value : list)
			if (value != 0)
				return false;
		return true;
	}

	private static int times(int a, int b)
	{
		return a == 0 || b == 0 ? 0 : EXP[LOG[a] + LOG[b]];
	}

	private static int over(int a, int b)
	{
		return a == 0 ? 0 : EXP[LOG[a] + 255 - LOG[b]];
	}

	private static boolean masked(int mask, int row, int column)
	{
		int product = row * column;
		switch (mask)
		{
			case 0:
				return (row + column) % 2 == 0;
			case 1:
				return row % 2 == 0;
			case 2:
				return column % 3 == 0;
			case 3:
				return (row + column) % 3 == 0;
			case 4:
				return (row / 2 + column / 3) % 2 == 0;
			case 5:
				return product % 2 + product % 3 == 0;
			case 6:
				return (product % 2 + product % 3) % 2 == 0;
			default:
				return ((row + column) % 2 + product % 3) % 2 == 0;
		}
	}

	private static boolean fixed(int row, int column)
	{
		return row == 6 || column == 6 || row < 9 && (column < 9 || column >= SIZE - 8) || row >= SIZE - 8 && column < 9;
	}

	// Two columns at a time from the right, up and down in turn
	private static int[][] dataOrder()
	{
		int[][] order = new int[WORDS * 8][];
		int count = 0;
		boolean up = true;
		for (int right = SIZE - 1; right > 0; right -= 2)
		{
			if (right == 6)
				right--;
			for (int i = 0; i < SIZE; i++)
			{
				int row = up ? SIZE - 1 - i : i;
				for (int column = right; column > right - 2; column--)
					if (!fixed(row, column))
						order[count++] = new int[] { row, column };
			}
			up = !up;
		}
		return order;
	}

	// row, column of the format's 15 bits, first bit first: around the top left finder, then by the other two
	private static int[][][] formatPlaces()
	{
		int[][][] places = new int[2][15][];
		for (int i = 0; i < 15; i++)
		{
			places[0][i] = i < 8 ? new int[] { 8, i < 6 ? i : i + 1 } : new int[] { i == 8 ? 7 : 14 - i, 8 };
			places[1][i] = i < 7 ? new int[] { SIZE - 1 - i, 8 } : new int[] { 8, SIZE - 15 + i };
		}
		return places;
	}
}
