// QrIconSet.cs - The QR frame icons and decoration pictures (owner 2026-12-15, QR window round 8)
//
// 100 Phosphor icons (MIT, QrIcons/LICENSE.txt), regular and fill, embedded
// as qricons/<weight>/<name>.svg; a key is "fill/wifi" or "regular/wifi".
// QrImages keeps the pictures used as decorations, read once from their
// files (a copy in memory, so the file is not held open).

using System.Reflection;

namespace SoftCalc.Logic;

internal static class QrIconSet
{
	private const string Prefix = "qricons/";
	public static readonly string[] Weights = { "fill", "regular" };
	private static readonly Dictionary<string, string> Texts = new();

	/// <summary>The icons' names in the owner's order of the list (2026-12-15), the ones for a code's kind first.</summary>
	public static readonly string[] Names =
	{
		"wifi", "phone", "sms", "mail", "contact", "calendar", "place", "link", "web", "card", "qrcode", "camera", "mobile",
		"tap", "arrow-down", "scan", "store", "cart", "coffee", "food", "gift", "ticket", "music", "home", "heart", "star",
		"thumb-up", "info", "clock", "download", "upload", "share", "bluetooth", "lock", "key", "shield", "cash", "coins",
		"wallet", "receipt", "tag", "discount", "bag", "truck", "package", "car", "bus", "plane", "train", "bike", "bed",
		"building", "hospital", "school", "book", "list", "clipboard", "file", "printer", "photo", "video", "play", "mic",
		"headphones", "game", "sun", "moon", "cloud", "umbrella", "leaf", "flower", "tree", "paw", "baby", "users",
		"user-plus", "id-card", "briefcase", "chart", "trophy", "medal", "crown", "bell", "megaphone", "flag", "bookmark",
		"check", "cross", "alert", "question", "search", "settings", "calculator", "sparkle", "fire", "bolt", "smile",
		"party", "cake", "beer",
	};

	public static bool Has(string? key) => key != null && Text(key) != null;

	/// <summary>An icon's SVG text, or null when there is none by that key.</summary>
	public static string? Text(string key)
	{
		lock (Texts)
		{
			if (Texts.TryGetValue(key, out var known))
			{
				return known;
			}
			using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(Prefix + key + ".svg");
			if (stream == null)
			{
				return null;
			}
			using var reader = new StreamReader(stream);
			return Texts[key] = reader.ReadToEnd();
		}
	}

	/// <summary>The icon for a code's kind, or null.</summary>
	public static string? ForKind(QrKind kind) => kind switch
	{
		QrKind.Link => "web",
		QrKind.Wifi => "wifi",
		QrKind.Email => "mail",
		QrKind.Phone => "phone",
		QrKind.Sms => "sms",
		QrKind.Contact => "contact",
		QrKind.Event => "calendar",
		QrKind.Place => "place",
		QrKind.Payment => "card",
		_ => null,
	};
}

internal static class QrImages
{
	private static readonly Dictionary<string, Image?> Cache = new(StringComparer.OrdinalIgnoreCase);

	/// <summary>A picture file's image, read once; null when it cannot be read.</summary>
	public static Image? Get(string path)
	{
		lock (Cache)
		{
			if (Cache.TryGetValue(path, out var known))
			{
				return known;
			}
			Image? image = null;
			try
			{
				using var memory = new MemoryStream(File.ReadAllBytes(path));
				using var read = Image.FromStream(memory);
				image = new Bitmap(read);
			}
			catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException
				or NotSupportedException or OutOfMemoryException)
			{
				image = null;
			}
			return Cache[path] = image;
		}
	}
}
