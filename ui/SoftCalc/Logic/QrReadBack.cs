// QrReadBack.cs - A QR code's own modules and settings as read from a picture (owner 2026-12-21)
//
// ZXing.Net's result gives the text, not the code: the QR detectors are run
// again on the picture's black and white matrix, each symbol they sample is
// decoded once more to match it to its text, and its level and mask come
// from the format bits (the standard's BCH code, the closest of the 32 within
// 3 bits, as ZXing reads them). The window then draws the code as read, like
// the web and the APK (zxing-wasm gives its symbol). A mirrored code is put
// right; a code the detectors miss keeps SoftCalc's own drawing.

using ZXing;
using ZXing.Common;
using ZXing.QrCode.Internal;

namespace SoftCalc.Logic;

/// <summary>A QR code as read: its modules (no quiet zone), version, level and mask.</summary>
internal sealed record QrAsRead(bool[,] Modules, int Version, char Level, int Mask)
{
	/// <summary>The code to draw: the modules in the 4-module quiet zone, the bytes the text takes.</summary>
	public QrCode Code(string text)
	{
		int side = Modules.GetLength(0), all = side + 8;
		var modules = new bool[all, all];
		for (int y = 0; y < side; y++)
		{
			for (int x = 0; x < side; x++)
			{
				modules[y + 4, x + 4] = Modules[y, x];
			}
		}
		return new QrCode(modules, Level, Version, System.Text.Encoding.UTF8.GetByteCount(text), Mask);
	}
}

internal static class QrReadBack
{
	private const int MostWrongBits = 3;
	private static readonly int[] FormatCodes = Enumerable.Range(0, 32).Select(Masked).ToArray();

	/// <summary>Every QR symbol the detectors find in the black and white picture, by the text it holds.</summary>
	public static void Collect(BitMatrix black, IDictionary<DecodeHintType, object> hints, IDictionary<string, QrAsRead> into)
	{
		var symbols = new List<DetectorResult>();
		try
		{
			symbols.AddRange(new ZXing.Multi.QrCode.Internal.MultiDetector(black).detectMulti(hints) ?? []);
		}
		catch (ReaderException)
		{
		}
		try
		{
			if (new Detector(black).detect(hints) is { } one)
			{
				symbols.Add(one);
			}
		}
		catch (ReaderException)
		{
		}
		foreach (var symbol in symbols)
		{
			if (symbol?.Bits is not { } bits)
			{
				continue;
			}
			var kept = (BitMatrix)bits.Clone();    // the decoder unmasks its matrix in place
			try
			{
				var decoded = new Decoder().decode(bits, hints);
				if (decoded?.Text is not { } text || into.ContainsKey(text))
				{
					continue;
				}
				bool mirrored = decoded.Other is QRCodeDecoderMetaData { IsMirrored: true };
				if (Of(kept, mirrored) is { } read)
				{
					into[text] = read;
				}
			}
			catch (ReaderException)
			{
			}
		}
	}

	/// <summary>The modules, version, level and mask of a sampled symbol (ZXing: true dark, [x, y]); null when
	/// its format bits are too far from any.</summary>
	public static QrAsRead? Of(BitMatrix bits, bool mirrored)
	{
		int side = bits.Height;
		if (side < 21 || (side - 17) % 4 != 0 || bits.Width != side)
		{
			return null;
		}
		var modules = new bool[side, side];
		for (int y = 0; y < side; y++)
		{
			for (int x = 0; x < side; x++)
			{
				modules[y, x] = mirrored ? bits[y, x] : bits[x, y];
			}
		}
		if (Format(modules) is not { } format)
		{
			return null;
		}
		char level = ((format >> 3) & 3) switch { 0 => 'M', 1 => 'L', 2 => 'H', _ => 'Q' };
		return new QrAsRead(modules, (side - 17) / 4, level, format & 7);
	}

	// The format's five data bits: both copies read as ZXing reads them, the closest code taken
	private static int? Format(bool[,] modules)
	{
		int side = modules.GetLength(0);
		int Bit(int x, int y, int bits) => (bits << 1) | (modules[y, x] ? 1 : 0);
		int first = 0;
		for (int i = 0; i < 6; i++)
		{
			first = Bit(i, 8, first);
		}
		first = Bit(7, 8, first);
		first = Bit(8, 8, first);
		first = Bit(8, 7, first);
		for (int j = 5; j >= 0; j--)
		{
			first = Bit(8, j, first);
		}
		int second = 0;
		for (int j = side - 1; j >= side - 7; j--)
		{
			second = Bit(8, j, second);
		}
		for (int i = side - 8; i < side; i++)
		{
			second = Bit(i, 8, second);
		}
		int best = -1, fewest = int.MaxValue;
		for (int data = 0; data < 32; data++)
		{
			int wrong = Math.Min(System.Numerics.BitOperations.PopCount((uint)(first ^ FormatCodes[data])),
				System.Numerics.BitOperations.PopCount((uint)(second ^ FormatCodes[data])));
			if (wrong < fewest)
			{
				fewest = wrong;
				best = data;
			}
		}
		return fewest <= MostWrongBits ? best : null;
	}

	// The standard's 15-bit format code for five data bits: BCH(15,5), then XOR 0x5412
	private static int Masked(int data)
	{
		int value = data << 10;
		for (int i = 14; i >= 10; i--)
		{
			if (((value >> i) & 1) != 0)
			{
				value ^= 0x537 << (i - 10);
			}
		}
		return ((data << 10) | value) ^ 0x5412;
	}
}
