// QrStore.cs - qr-codes.json and the qr-images\ pictures: QR codes kept in SoftCalc (owner 2026-12-15, round 8)
//
// Each kept code: a name, its text, its level, version and mask, and its
// whole style (colours, shapes, logo, frame, texts, font, decorations).
// A logo or a decoration picture is copied into qr-images\ under a name
// made from its content, so the code keeps it when the first file moves;
// a copy no kept code uses is dropped. Written at once after each change,
// under the data folder's lock. An unreadable file is kept as .bak.
// A Wi-Fi password or a PromptPay ID is kept as typed (the window says so
// before it saves one, owner 2026-12-15).
// Export and Import (owner 2026-12-21, with the web's Saved, web/app/src/lib/qr/saved.ts):
// one JSON file, qr-codes.json's fields with "Format": "softcalc-qr-codes"
// and each picture in the file as a data URL instead of a path. Import adds
// the codes whose Id is not here yet, its pictures copied into qr-images\.

using System.Security.Cryptography;
using System.Text.Json;
using SoftCalc.Logic;

namespace SoftCalc.Persistence;

internal sealed class QrSaved
{
	public string Id { get; set; } = "";
	public string Name { get; set; } = "";
	public string Text { get; set; } = "";
	public char? Level { get; set; }    // null: Auto
	public int? Version { get; set; }
	public int? Mask { get; set; }
	public QrStyle Style { get; set; } = new();
	public string? Format { get; set; }    // round B: a barcode's ZXing format; null a QR code
	public int? BarHeight { get; set; }
	public int? RowHeight { get; set; }
	public bool Rectangle { get; set; }
	public DateTime Created { get; set; }
	public DateTime Modified { get; set; }
}

internal sealed class QrFile
{
	public int Version { get; set; } = 1;
	public List<QrSaved> Codes { get; set; } = new();
}

/// <summary>The file shared with the web: the kept codes with their pictures in it.</summary>
internal sealed class QrSharedFile
{
	public string Format { get; set; } = "";
	public int Version { get; set; } = 1;
	public List<QrSaved> Codes { get; set; } = new();
}

internal sealed class QrStore
{
	public const string SharedFormat = "softcalc-qr-codes";

	private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
	private readonly DataFolder? _folder;
	private readonly string _root;

	public QrFile File { get; private set; } = new();

	/// <summary>The style shown now: its pictures are kept in qr-images\ too.</summary>
	public Func<QrStyle?>? Live { get; set; }

	public QrStore(DataFolder folder) : this(folder.Root, folder)
	{
	}

	/// <summary>A store in a folder (tests give one without a lock).</summary>
	public QrStore(string root, DataFolder? folder = null)
	{
		_root = root;
		_folder = folder;
		Load();
	}

	private string Path => System.IO.Path.Combine(_root, "qr-codes.json");

	public string ImagesPath => System.IO.Path.Combine(_root, "qr-images");

	private void Load()
	{
		if (!System.IO.File.Exists(Path))
		{
			return;
		}
		try
		{
			File = JsonSerializer.Deserialize<QrFile>(System.IO.File.ReadAllText(Path), Options) ?? new QrFile();
		}
		catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
		{
			try
			{
				System.IO.File.Copy(Path, Path + ".bak", overwrite: true);
			}
			catch (Exception copy) when (copy is IOException or UnauthorizedAccessException)
			{
			}
			File = new QrFile();
		}
		File.Codes ??= new();
		File.Codes.RemoveAll(code => code == null || string.IsNullOrEmpty(code.Id));
		foreach (var code in File.Codes)
		{
			Clean(code);
		}
	}

	// A code read from a file put in range
	private static void Clean(QrSaved code)
	{
		code.Name ??= "";
		code.Text ??= "";
		code.Style ??= new QrStyle();
		code.Style.Check();
		code.Level = code.Level is 'L' or 'M' or 'Q' or 'H' ? code.Level : null;
		code.Version = code.Version is >= 1 and <= 40 ? code.Version : null;
		code.Mask = code.Mask is >= 0 and <= 7 ? code.Mask : null;
		code.Format = Logic.Barcode.Kind(code.Format ?? "") != null ? code.Format : null;
	}

	//==================================================================
	//  The file shared with the web
	//==================================================================
	/// <summary>Every kept code as the shared file's text, its pictures in it.</summary>
	public string ExportText()
	{
		var codes = File.Codes.Select(code =>
		{
			var copy = JsonSerializer.Deserialize<QrSaved>(JsonSerializer.Serialize(code, Options), Options)!;
			copy.Style.Logo = DataUrl(copy.Style.Logo) ?? "";
			copy.Style.Stickers = copy.Style.Stickers.Select(sticker => sticker.Image.Length == 0 ? sticker
				: DataUrl(sticker.Image) is { } url ? sticker with { Image = url } : null).OfType<QrSticker>().ToList();
			return copy;
		}).ToList();
		return JsonSerializer.Serialize(new QrSharedFile { Format = SharedFormat, Codes = codes }, Options);
	}

	/// <summary>The codes in a shared file added, those whose Id is here already left; an error for another file.</summary>
	public (int Added, int Skipped, string? Error) Import(string json)
	{
		QrSharedFile? file;
		try
		{
			file = JsonSerializer.Deserialize<QrSharedFile>(json, Options);
		}
		catch (JsonException)
		{
			return (0, 0, "not a SoftCalc QR codes file (not JSON)");
		}
		if (file == null || file.Format != SharedFormat || file.Codes == null)
		{
			return (0, 0, "not a SoftCalc QR codes file (Export from Saved makes one)");
		}
		var added = new List<QrSaved>();
		int skipped = 0;
		foreach (var code in file.Codes.Where(code => code != null && !string.IsNullOrEmpty(code.Id)))
		{
			if (Find(code.Id) != null || added.Any(other => other.Id == code.Id))
			{
				skipped++;
				continue;
			}
			code.Style ??= new QrStyle();
			code.Style.Logo = FromDataUrl(code.Style.Logo) ?? "";
			code.Style.Stickers = (code.Style.Stickers ?? new()).Select(sticker => sticker == null ? null
				: string.IsNullOrEmpty(sticker.Image) ? sticker
				: FromDataUrl(sticker.Image) is { } path ? sticker with { Image = path } : null).OfType<QrSticker>().ToList();
			Clean(code);
			added.Add(code);
		}
		if (added.Count > 0)
		{
			File.Codes.InsertRange(0, added);
			Save();
		}
		return (added.Count, skipped, null);
	}

	// A picture file as a data URL; null when it cannot be read
	private static string? DataUrl(string path)
	{
		if (string.IsNullOrEmpty(path))
		{
			return null;
		}
		try
		{
			string type = System.IO.Path.GetExtension(path).ToLowerInvariant() switch
			{
				".jpg" or ".jpeg" => "image/jpeg", ".gif" => "image/gif", ".bmp" => "image/bmp", ".webp" => "image/webp",
				_ => "image/png",
			};
			return $"data:{type};base64,{Convert.ToBase64String(System.IO.File.ReadAllBytes(path))}";
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
		{
			return null;
		}
	}

	// A data URL's picture written into qr-images\ under its content's hash; its path, or null when it is not one
	private string? FromDataUrl(string? url)
	{
		var match = url == null ? null
			: System.Text.RegularExpressions.Regex.Match(url, "^data:image/(png|jpeg|gif|bmp|webp);base64,([A-Za-z0-9+/=]+)$");
		if (match == null || !match.Success)
		{
			return null;
		}
		try
		{
			byte[] bytes = Convert.FromBase64String(match.Groups[2].Value);
			string extension = match.Groups[1].Value == "jpeg" ? ".jpg" : "." + match.Groups[1].Value;
			string name = Convert.ToHexString(SHA256.HashData(bytes))[..16].ToLowerInvariant() + extension;
			Directory.CreateDirectory(ImagesPath);
			string target = System.IO.Path.Combine(ImagesPath, name);
			if (!System.IO.File.Exists(target))
			{
				System.IO.File.WriteAllBytes(target, bytes);
			}
			return target;
		}
		catch (Exception ex) when (ex is FormatException or IOException or UnauthorizedAccessException)
		{
			return null;
		}
	}

	public void Save()
	{
		string json = JsonSerializer.Serialize(File, Options);
		void Write()
		{
			Directory.CreateDirectory(_root);
			DataFolder.WriteAtomic(Path, System.Text.Encoding.UTF8.GetBytes(json));
		}
		if (_folder != null)
		{
			_folder.WithLock(Write);
		}
		else
		{
			Write();
		}
		PruneImages();
	}

	// A barcode's kind, height and shape; none for a QR code
	private static void Barcode(QrSaved saved, QrOptions options)
	{
		saved.Format = options.IsQr ? null : options.Format;
		saved.BarHeight = options.IsQr ? null : options.BarHeight;
		saved.RowHeight = options.IsQr ? null : options.RowHeight;
		saved.Rectangle = !options.IsQr && options.Rectangle;
	}

	/// <summary>The options a kept code was made with.</summary>
	public static QrOptions OptionsOf(QrSaved saved) =>
		new QrOptions(saved.Level, saved.Mask, (int[])QrOptions.StandardWeights.Clone(), saved.Version)
		{
			Format = saved.Format ?? Logic.Barcode.Qr, BarHeight = saved.BarHeight ?? 40, RowHeight = saved.RowHeight ?? 3,
			Rectangle = saved.Rectangle, Turned = saved.Style.Turned,
		};

	public QrSaved? Find(string id) => File.Codes.FirstOrDefault(code => code.Id == id);

	/// <summary>A code kept, its pictures copied in; the newest first.</summary>
	public QrSaved Add(string name, string text, QrOptions options, QrStyle style)
	{
		var now = DateTime.UtcNow;
		var saved = new QrSaved
		{
			Id = Guid.NewGuid().ToString("N"), Name = name, Text = text, Level = options.Level, Version = options.Version,
			Mask = options.Mask, Style = Keep(style), Created = now, Modified = now,
		};
		Barcode(saved, options);
		File.Codes.Insert(0, saved);
		Save();
		return saved;
	}

	/// <summary>A kept code changed to what is shown now.</summary>
	public void Update(QrSaved saved, string text, QrOptions options, QrStyle style)
	{
		saved.Text = text;
		saved.Level = options.Level;
		saved.Version = options.Version;
		saved.Mask = options.Mask;
		Barcode(saved, options);
		saved.Style = Keep(style);
		saved.Modified = DateTime.UtcNow;
		Save();
	}

	public void Rename(QrSaved saved, string name)
	{
		saved.Name = name;
		saved.Modified = DateTime.UtcNow;
		Save();
	}

	public QrSaved Duplicate(QrSaved saved, string name)
	{
		var now = DateTime.UtcNow;
		var copy = new QrSaved
		{
			Id = Guid.NewGuid().ToString("N"), Name = name, Text = saved.Text, Level = saved.Level, Version = saved.Version,
			Mask = saved.Mask, Style = saved.Style.Copy(), Created = now, Modified = now,
		};
		File.Codes.Insert(File.Codes.IndexOf(saved) + 1, copy);
		Save();
		return copy;
	}

	public void Delete(QrSaved saved)
	{
		File.Codes.Remove(saved);
		Save();
	}

	// A copy of the style whose pictures are in qr-images\; a picture that cannot be read is left out
	private QrStyle Keep(QrStyle style)
	{
		var kept = style.Copy();
		if (kept.Logo.Length > 0)
		{
			kept.Logo = CopyIn(kept.Logo) ?? "";
		}
		kept.Stickers = kept.Stickers.Select(sticker => sticker.Image.Length == 0 ? sticker
			: CopyIn(sticker.Image) is { } copied ? sticker with { Image = copied } : null).OfType<QrSticker>().ToList();
		return kept;
	}

	// A picture copied into qr-images\ under its content's hash; its path there, or null when it cannot be read
	private string? CopyIn(string path)
	{
		try
		{
			string full = System.IO.Path.GetFullPath(path);
			if (string.Equals(System.IO.Path.GetDirectoryName(full), System.IO.Path.GetFullPath(ImagesPath), StringComparison.OrdinalIgnoreCase)
				&& System.IO.File.Exists(full))
			{
				return full;
			}
			byte[] bytes = System.IO.File.ReadAllBytes(full);
			string name = Convert.ToHexString(SHA256.HashData(bytes))[..16].ToLowerInvariant()
				+ System.IO.Path.GetExtension(full).ToLowerInvariant();
			Directory.CreateDirectory(ImagesPath);
			string target = System.IO.Path.Combine(ImagesPath, name);
			if (!System.IO.File.Exists(target))
			{
				System.IO.File.WriteAllBytes(target, bytes);
			}
			return target;
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
		{
			return null;
		}
	}

	// Pictures no kept code uses
	private void PruneImages()
	{
		if (!Directory.Exists(ImagesPath))
		{
			return;
		}
		var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		var styles = File.Codes.Select(code => code.Style).ToList();
		if (Live?.Invoke() is { } live)
		{
			styles.Add(live);
		}
		foreach (var style in styles)
		{
			if (style.Logo.Length > 0)
			{
				used.Add(System.IO.Path.GetFileName(style.Logo));
			}
			foreach (var sticker in style.Stickers.Where(sticker => sticker.Image.Length > 0))
			{
				used.Add(System.IO.Path.GetFileName(sticker.Image));
			}
		}
		foreach (string file in Directory.GetFiles(ImagesPath))
		{
			if (!used.Contains(System.IO.Path.GetFileName(file)))
			{
				try
				{
					System.IO.File.Delete(file);
				}
				catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
				{
				}
			}
		}
	}
}
