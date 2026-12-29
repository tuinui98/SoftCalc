// QrGridTest.java - QrGrid on drawn pictures: strokes thinner than a module, tilted views, and no code at all

package io.github.tuinui98.softcalc;

import static org.junit.Assert.assertArrayEquals;
import static org.junit.Assert.assertNull;
import static org.junit.Assert.assertTrue;

import org.junit.Test;

import java.util.Random;

public class QrGridTest
{
	// "HTTP://EXAMPLE.ORG", level M, as zxing's writer makes it
	private static final String[] CODE = {
		"#######.##..#.#######",
		"#.....#.##.#..#.....#",
		"#.###.#.#..##.#.###.#",
		"#.###.#..#....#.###.#",
		"#.###.#.#..##.#.###.#",
		"#.....#..#....#.....#",
		"#######.#.#.#.#######",
		".....................",
		"#..#########.#..#.###",
		"#..#.#......##.#.....",
		"##.#.##..#.##....#...",
		".....#.#.#######..##.",
		"#.##.###.#.###..##.##",
		"........####...#.##..",
		"#######.#.##.##..###.",
		"#.....#.#.#.##.###.##",
		"#.###.#.#....#..#....",
		"#.###.#.##.####..#...",
		"#.###.#.....#.....###",
		"#.....#..#####...#.#.",
		"#######.#.##..#..#.#." };
	private static final int SIDE = 500;

	private static boolean[][] code()
	{
		boolean[][] modules = new boolean[21][21];
		for (int row = 0; row < 21; row++)
			for (int column = 0; column < 21; column++)
				modules[row][column] = CODE[row].charAt(column) == '#';
		return modules;
	}

	private static double[] corners(Random random, double tilt)
	{
		double[] corners = { 75, 75, 425, 75, 425, 425, 75, 425 };
		for (int i = 0; i < 8; i++)
			corners[i] += (random.nextDouble() - 0.5) * 2 * tilt;
		return corners;
	}

	// Outside the finders a dark module is only a spot of this part of its width
	private static byte[] draw(boolean[][] modules, double[] corners, double spot, Random random)
	{
		int size = modules.length;
		byte[] pixels = new byte[SIDE * SIDE];
		double[] back = inverse(corners, size);
		for (int y = 0; y < SIDE; y++)
		{
			for (int x = 0; x < SIDE; x++)
			{
				double w = back[6] * x + back[7] * y + back[8];
				double u = (back[0] * x + back[1] * y + back[2]) / w, v = (back[3] * x + back[4] * y + back[5]) / w;
				boolean dark = false;
				if (u >= 0 && v >= 0 && u < size && v < size && modules[(int) v][(int) u])
				{
					boolean finder = v < 7 && (u < 7 || u >= size - 7) || v >= size - 7 && u < 7;
					dark = finder || Math.max(Math.abs(u % 1 - 0.5), Math.abs(v % 1 - 0.5)) < spot / 2;
				}
				pixels[y * SIDE + x] = (byte) Math.max(0, Math.min(255, (dark ? 50 : 210) + random.nextGaussian() * 12));
			}
		}
		return pixels;
	}

	// Pixels back to modules: the inverse of the corners' map
	private static double[] inverse(double[] c, int size)
	{
		double dx1 = c[2] - c[4], dx2 = c[6] - c[4], dy1 = c[3] - c[5], dy2 = c[7] - c[5];
		double sx = c[0] - c[2] + c[4] - c[6], sy = c[1] - c[3] + c[5] - c[7], area = dx1 * dy2 - dx2 * dy1;
		double g = (sx * dy2 - dx2 * sy) / area, h = (dx1 * sy - sx * dy1) / area;
		double a = c[2] - c[0] + g * c[2], b = c[6] - c[0] + h * c[6], e = c[0];
		double d = c[3] - c[1] + g * c[3], f = c[7] - c[1] + h * c[7], i = c[1];
		double s = size;
		return new double[] {
			s * (f - i * h), s * (e * h - b), s * (b * i - e * f),
			s * (i * g - d), s * (a - e * g), s * (e * d - a * i),
			d * h - f * g, b * g - a * h, a * f - b * d };
	}

	@Test
	public void correctsWrongModules()
	{
		boolean[][] modules = code();
		assertArrayEquals(code(), QrGrid.correct(modules));
		for (int column = 13; column < 21; column++)    // two words' worth or so
			modules[12][column] = !modules[12][column];
		assertArrayEquals(code(), QrGrid.correct(modules));
	}

	@Test
	public void readsThinStrokesFromRoughCorners()
	{
		Random random = new Random(1);
		int read = 0, tries = 60;
		for (int i = 0; i < tries; i++)
		{
			double[] corners = corners(random, i % 3 * 12);
			byte[] pixels = draw(code(), corners, 0.45, random);
			double[] rough = corners.clone();
			for (int k = 0; k < 8; k++)
				rough[k] += (random.nextDouble() - 0.5) * (k == 4 || k == 5 ? 40 : 10);
			boolean[][] modules = QrGrid.read(pixels, SIDE, SIDE, rough);
			if (modules == null)
				continue;
			read++;
			assertArrayEquals(code(), modules);
		}
		assertTrue("read " + read + " of " + tries, read >= tries * 9 / 10);
	}

	@Test
	public void neverMakesUpACode()
	{
		Random random = new Random(2);
		for (int i = 0; i < 150; i++)
		{
			// the finders are there, the rest is chance: what a code cannot be
			boolean[][] modules = code();
			for (int row = 0; row < 21; row++)
				for (int column = 0; column < 21; column++)
					if (!(row < 8 && (column < 8 || column > 12) || row > 12 && column < 8))
						modules[row][column] = random.nextBoolean();
			double[] corners = corners(random, 8);
			assertNull(QrGrid.read(draw(modules, corners, 1, random), SIDE, SIDE, corners));
		}
		byte[] noise = new byte[SIDE * SIDE];
		random.nextBytes(noise);
		assertNull(QrGrid.read(noise, SIDE, SIDE, corners(random, 0)));
		assertNull(QrGrid.read(new byte[SIDE * SIDE], SIDE, SIDE, corners(random, 0)));
	}
}
