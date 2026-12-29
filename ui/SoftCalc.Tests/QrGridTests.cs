// QrGridTests.cs - Small codes of thin strokes read, turned and tilted; nothing read where there is no code (Logic/QrGrid.cs)

using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using SoftCalc.Logic;

namespace SoftCalc.Tests;

public class QrGridTests
{
	private const string Text = "HTTP://EXAMPLE.ORG";
	private const int Side = 500;

	private static bool[,] Modules()
	{
		var made = QrCode.Make(Text, new QrOptions('M', null, QrOptions.StandardWeights)).Code!;
		Assert.Equal(1, made.Version);
		int edge = (made.Width - 21) / 2;
		var modules = new bool[21, 21];
		for (int row = 0; row < 21; row++)
		{
			for (int column = 0; column < 21; column++)
			{
				modules[row, column] = made.Modules[row + edge, column + edge];
			}
		}
		return modules;
	}

	private static bool InFinder(int row, int column, int size = 7) =>
		row < size && (column < size || column >= 21 - size) || row >= 21 - size && column < size;

	// Turned any way, and tilted: outside the finders a dark module is only a spot of this part of its width
	private static byte[] Draw(bool[,] modules, double spot, double tilt, Random random)
	{
		double turn = random.NextDouble() * 2 * Math.PI, way = random.NextDouble() * 2 * Math.PI, half = 165 / 10.5;
		var pixels = new byte[Side * Side];
		for (int i = 0; i < pixels.Length; i++)
		{
			double dx = i % Side - Side / 2, dy = i / Side - Side / 2;
			double w = 1 + tilt * (dx * Math.Cos(way) + dy * Math.Sin(way)) / Side;
			double u = (dx * Math.Cos(turn) + dy * Math.Sin(turn)) / w / half + 10.5;
			double v = (dy * Math.Cos(turn) - dx * Math.Sin(turn)) / w / half + 10.5;
			int row = (int)Math.Floor(v), column = (int)Math.Floor(u);
			bool dark = row is >= 0 and < 21 && column is >= 0 and < 21 && modules[row, column]
				&& (InFinder(row, column) || Math.Max(Math.Abs(u - column - 0.5), Math.Abs(v - row - 0.5)) < spot / 2);
			pixels[i] = (byte)((dark ? 50 : 210) + (random.NextDouble() + random.NextDouble() - 1) * 30);
		}
		return pixels;
	}

	private static Bitmap Picture(byte[] gray)
	{
		var picture = new Bitmap(Side, Side, PixelFormat.Format32bppArgb);
		var data = picture.LockBits(new Rectangle(0, 0, Side, Side), ImageLockMode.WriteOnly, picture.PixelFormat);
		Marshal.Copy(gray.Select(v => unchecked((int)0xff000000) | v << 16 | v << 8 | v).ToArray(), 0, data.Scan0, gray.Length);
		picture.UnlockBits(data);
		return picture;
	}

	[Fact]
	public void PutsWrongModulesRight()
	{
		var modules = Modules();
		Assert.Equal(modules, QrGrid.Correct(modules));
		var wrong = (bool[,])modules.Clone();
		for (int column = 13; column < 21; column++)
		{
			wrong[12, column] = !wrong[12, column];
		}
		Assert.Equal(modules, QrGrid.Correct(wrong));
	}

	[Fact]
	public void ReadsTurnedAndTiltedOnes()
	{
		var random = new Random(1);
		var modules = Modules();
		int read = 0;
		for (int i = 0; i < 40; i++)
		{
			if (QrGrid.Read(Draw(modules, 0.45, i % 3 * 0.12, random), Side, Side, 1) is { } found)
			{
				read++;
				Assert.Equal(modules, found);
			}
		}
		Assert.True(read >= 36, $"read {read} of 40");
	}

	[Fact]
	public void TheReaderGivesItsTextAndModules()
	{
		var random = new Random(3);
		int missed = 0, read = 0;
		for (int i = 0; i < 5; i++)
		{
			using var picture = Picture(Draw(Modules(), 0.3, 0.15, random));
			if (QrReader.Read(picture, thin: false).Count > 0)
			{
				continue;
			}
			missed++;
			if (QrReader.Read(picture) is [var found])
			{
				read++;
				Assert.Equal(Text, found.Text);
				Assert.Equal(Modules(), found.Read!.Modules);
			}
		}
		Assert.True(missed > 0 && read > 0, $"ZXing missed {missed}, of which {read} read");
	}

	[Fact]
	public void MakesNothingUp()
	{
		var random = new Random(2);
		for (int i = 0; i < 60; i++)
		{
			var modules = Modules();
			for (int row = 0; row < 21; row++)
			{
				for (int column = 0; column < 21; column++)
				{
					modules[row, column] = InFinder(row, column, 8) ? modules[row, column] : random.Next(2) == 0;
				}
			}
			Assert.Null(QrGrid.Read(Draw(modules, 1, 0.1, random), Side, Side, 1));
		}
		var noise = new byte[Side * Side];
		random.NextBytes(noise);
		Assert.Null(QrGrid.Read(noise, Side, Side, 1));
		Assert.Null(QrGrid.Read(new byte[Side * Side], Side, Side, 1));
		Assert.Null(QrGrid.Read(new byte[4], 2, 2, 1));
	}
}
