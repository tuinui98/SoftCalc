// maps.ts - Places: map sites to open, and coordinates in map links, as the desktop's QrMaps.cs (web QR W2b)
//
// Find takes the latitude and longitude from what a map gives:
// "13.7563, 100.5018", geo:, or a link of Google Maps (its !3d!4d place,
// q= / query= / ll=, @lat,lon), OpenStreetMap (mlat/mlon, #map=), Bing
// (cp=), Apple (ll=) or Longdo (lat/long). A short link (maps.app.goo.gl,
// shared from the phone app) holds none, and a browser may not follow it
// (another site's redirect is not readable): the form offers to open it in
// a new tab, to copy the full link from there (owner 2026-12-17).
// data/qr-cases.json holds the desktop's answers.

export interface MapSite
{
	key: string;
	name: string;
	link: (lat: string, lon: string) => string;
	home: string;
}

export const SITES: MapSite[] =
[
	{ key: "google", name: "Google Maps", link: (lat, lon) => `https://www.google.com/maps/search/?api=1&query=${lat},${lon}`,
		home: "https://www.google.com/maps" },
	{ key: "osm", name: "OpenStreetMap", link: (lat, lon) => `https://www.openstreetmap.org/?mlat=${lat}&mlon=${lon}#map=17/${lat}/${lon}`,
		home: "https://www.openstreetmap.org/" },
	{ key: "bing", name: "Bing Maps", link: (lat, lon) => `https://www.bing.com/maps?cp=${lat}~${lon}&lvl=17&sp=point.${lat}_${lon}`,
		home: "https://www.bing.com/maps" },
	{ key: "apple", name: "Apple Maps", link: (lat, lon) => `https://maps.apple.com/?ll=${lat},${lon}&q=${lat},${lon}`,
		home: "https://maps.apple.com/" },
	{ key: "longdo", name: "Longdo Map", link: (lat, lon) => `https://map.longdo.com/?lat=${lat}&long=${lon}&zoom=17`,
		home: "https://map.longdo.com/" },
];

const NUMBER = String.raw`(-?\d{1,3}(?:\.\d+)?)`;
const COMMA = String.raw`[\s+]*(?:,|%2C|%2c)[\s+]*`;    // Google writes "13.76,+100.53"

// most exact first: a Google place's own point before the view's centre
const PATTERNS: RegExp[] =
[
	new RegExp(String.raw`^\s*(?:geo:)?${NUMBER}${COMMA}${NUMBER}(?:[,;?].*)?\s*$|^\s*${NUMBER}\s+${NUMBER}\s*$`, "s"),
	new RegExp(String.raw`!3d${NUMBER}!4d${NUMBER}`),
	new RegExp(String.raw`[?&](?:q|query|ll|sll|destination|center)=${NUMBER}${COMMA}${NUMBER}`),
	new RegExp(String.raw`/maps/(?:search|place|dir)/${NUMBER}${COMMA}${NUMBER}`),
	new RegExp(String.raw`@${NUMBER},${NUMBER}`),
	new RegExp(String.raw`[?&]mlat=${NUMBER}&mlon=${NUMBER}`),
	new RegExp(String.raw`#map=\d+(?:\.\d+)?/${NUMBER}/${NUMBER}`),
	new RegExp(String.raw`[?&]cp=${NUMBER}(?:~|%7E|%7e)${NUMBER}`),
	new RegExp(String.raw`[?&]lat=${NUMBER}&(?:long|lon|lng)=${NUMBER}`),
];

// The latitude and longitude, as written, in a text or a map link; null when none (or out of range)
export function findPlace(text: string): { lat: string; lon: string } | null
{
	for (const pattern of PATTERNS)
	{
		const match = pattern.exec(text);
		if (!match)
			continue;
		const numbers = match.slice(1).filter((group): group is string => group !== undefined);
		if (numbers.length >= 2)
		{
			const lat = Number(numbers[0]);
			const lon = Number(numbers[1]);
			if (Math.abs(lat) <= 90 && Math.abs(lon) <= 180)
				return { lat: numbers[0], lon: numbers[1] };
		}
	}
	return null;
}

// Whether the text is a short map link, which holds no coordinates
export function isShortLink(text: string): boolean
{
	try
	{
		const uri = new URL(text.trim());
		const host = uri.hostname.toLowerCase();
		return host === "maps.app.goo.gl" || (host === "goo.gl" && uri.pathname.toLowerCase().startsWith("/maps"));
	}
	catch
	{
		return false;
	}
}

// A site's page: at the place when the text holds one, else its own page, to find one
export function openAt(site: MapSite, text: string): string
{
	const place = findPlace(text);
	return place ? site.link(place.lat, place.lon) : site.home;
}
