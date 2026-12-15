// QrMaps.cs - Places: map sites to open, and coordinates in map links (owner 2026-12-15, QR window round 7)
//
// Open map: a place code opens in the map sites the owner keeps in the
// menu (Google Maps, OpenStreetMap, Bing Maps, Apple Maps, Longdo Map),
// in the browser; nothing is sent until a site is picked. Find takes the
// latitude and longitude from what a map gives: "13.7563, 100.5018",
// geo:, or a link of those sites (Google's !3d!4d place, q= / query= /
// ll=, @lat,lon; OSM's mlat/mlon or #map=; Bing's cp=; Longdo's
// lat/long). A short link (maps.app.goo.gl, shared from the phone app)
// holds none: Resolve asks Google where it goes, only when asked to.

using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;

namespace SoftCalc.Logic;

/// <summary>A map site: its key in settings, its name, its link for a latitude and longitude, and its page
/// with no place (to find one).</summary>
internal sealed record MapSite(string Key, string Name, Func<string, string, string> Link, string Home);

internal static class QrMaps
{
	public static readonly MapSite[] Sites =
	{
		new("google", "&Google Maps", (lat, lon) => $"https://www.google.com/maps/search/?api=1&query={lat},{lon}",
			"https://www.google.com/maps"),
		new("osm", "&OpenStreetMap", (lat, lon) => $"https://www.openstreetmap.org/?mlat={lat}&mlon={lon}#map=17/{lat}/{lon}",
			"https://www.openstreetmap.org/"),
		new("bing", "&Bing Maps", (lat, lon) => $"https://www.bing.com/maps?cp={lat}~{lon}&lvl=17&sp=point.{lat}_{lon}",
			"https://www.bing.com/maps"),
		new("apple", "&Apple Maps", (lat, lon) => $"https://maps.apple.com/?ll={lat},{lon}&q={lat},{lon}",
			"https://maps.apple.com/"),
		new("longdo", "&Longdo Map", (lat, lon) => $"https://map.longdo.com/?lat={lat}&long={lon}&zoom=17",
			"https://map.longdo.com/"),
	};

	public static string[] Keys => Sites.Select(site => site.Key).ToArray();

	private const string Number = @"(-?\d{1,3}(?:\.\d+)?)";
	private const string Comma = @"[\s+]*(?:,|%2C|%2c)[\s+]*";    // Google writes "13.76,+100.53"

	// most exact first: a Google place's own point before the view's centre
	private static readonly Regex[] Patterns =
	{
		new($@"^\s*(?:geo:)?{Number}{Comma}{Number}(?:[,;?].*)?\s*$|^\s*{Number}\s+{Number}\s*$"),
		new($@"!3d{Number}!4d{Number}"),
		new($@"[?&](?:q|query|ll|sll|destination|center)={Number}{Comma}{Number}"),
		new($@"/maps/(?:search|place|dir)/{Number}{Comma}{Number}"),    // where a shared short link goes
		new($@"@{Number},{Number}"),
		new($@"[?&]mlat={Number}&mlon={Number}"),
		new($@"#map=\d+(?:\.\d+)?/{Number}/{Number}"),
		new($@"[?&]cp={Number}(?:~|%7E|%7e){Number}"),
		new($@"[?&]lat={Number}&(?:long|lon|lng)={Number}"),
	};

	/// <summary>The latitude and longitude, as written, in a text or a map link; null when none (or out of range).</summary>
	public static (string Lat, string Lon)? Find(string text)
	{
		foreach (var pattern in Patterns)
		{
			var match = pattern.Match(text);
			if (!match.Success)
			{
				continue;
			}
			var numbers = match.Groups.Cast<Group>().Skip(1).Where(group => group.Success).Select(group => group.Value).ToArray();
			if (numbers.Length >= 2
				&& double.TryParse(numbers[0], NumberStyles.Float, CultureInfo.InvariantCulture, out double lat)
				&& double.TryParse(numbers[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double lon)
				&& Math.Abs(lat) <= 90 && Math.Abs(lon) <= 180)
			{
				return (numbers[0], numbers[1]);
			}
		}
		return null;
	}

	/// <summary>A site's page: at the place when the text holds one, else its own page, to find one.</summary>
	public static string Open(MapSite site, string text) => Locate(text) is { } place ? site.Link(place.Lat, place.Lon) : site.Home;

	// short links looked up, until SoftCalc closes: the link as typed and its place
	private static readonly Dictionary<string, (string Lat, string Lon)> Looked = new();

	/// <summary>The place in a text or a map link, or a short link's once looked up; null when none.</summary>
	public static (string Lat, string Lon)? Locate(string text) =>
		Find(text) ?? (Looked.TryGetValue(text.Trim(), out var place) ? place : null);

	/// <summary>Whether the text is a short map link, which holds no coordinates.</summary>
	public static bool IsShortLink(string text) =>
		Uri.TryCreate(text.Trim(), UriKind.Absolute, out var uri)
		&& (uri.Host.Equals("maps.app.goo.gl", StringComparison.OrdinalIgnoreCase)
			|| uri.Host.Equals("goo.gl", StringComparison.OrdinalIgnoreCase) && uri.AbsolutePath.StartsWith("/maps", StringComparison.OrdinalIgnoreCase));

	/// <summary>Follows a short link's redirects (5 at most, nothing else read) to the first that holds coordinates;
	/// the place is kept for Locate.</summary>
	public static async Task<(string Lat, string Lon)?> Resolve(string link)
	{
		if (await Follow(link) is { } place)
		{
			Looked[link.Trim()] = place;
			return place;
		}
		return null;
	}

	private static async Task<(string Lat, string Lon)?> Follow(string link)
	{
		using var handler = new HttpClientHandler { AllowAutoRedirect = false };
		using var http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(10) };
		var next = new Uri(link.Trim());
		for (int hop = 0; hop < 5; hop++)
		{
			using var reply = await http.GetAsync(next, HttpCompletionOption.ResponseHeadersRead);
			if (reply.StatusCode is not (HttpStatusCode.Moved or HttpStatusCode.Found or HttpStatusCode.SeeOther
				or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect) || reply.Headers.Location is not { } to)
			{
				return null;
			}
			next = to.IsAbsoluteUri ? to : new Uri(next, to);
			if (Find(Uri.UnescapeDataString(next.OriginalString)) is { } found)
			{
				return found;
			}
		}
		return null;
	}
}
