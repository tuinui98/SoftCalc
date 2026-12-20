// icons.ts - The QR frame icons: 100 Phosphor icons (MIT, icons/LICENSE.txt), fill and regular, as the desktop's QrIconSet
//
// W4b of the web QR plan (owner 2026-12-21). The same files and names as the
// desktop (a key is "fill/wifi" or "regular/wifi"), in the owner's order of
// the list, those for a code's kind first. This module holds every icon's
// text (about 290 KB), so the QR view loads it only when a style uses an
// icon or the icon list opens.

const files = import.meta.glob("./icons/*/*.svg", { query: "?raw", import: "default", eager: true }) as Record<string, string>;

export const WEIGHTS = ["fill", "regular"] as const;

export const NAMES = [
	"wifi", "phone", "sms", "mail", "contact", "calendar", "place", "link", "web", "card", "qrcode", "camera", "mobile",
	"tap", "arrow-down", "scan", "store", "cart", "coffee", "food", "gift", "ticket", "music", "home", "heart", "star",
	"thumb-up", "info", "clock", "download", "upload", "share", "bluetooth", "lock", "key", "shield", "cash", "coins",
	"wallet", "receipt", "tag", "discount", "bag", "truck", "package", "car", "bus", "plane", "train", "bike", "bed",
	"building", "hospital", "school", "book", "list", "clipboard", "file", "printer", "photo", "video", "play", "mic",
	"headphones", "game", "sun", "moon", "cloud", "umbrella", "leaf", "flower", "tree", "paw", "baby", "users",
	"user-plus", "id-card", "briefcase", "chart", "trophy", "medal", "crown", "bell", "megaphone", "flag", "bookmark",
	"check", "cross", "alert", "question", "search", "settings", "calculator", "sparkle", "fire", "bolt", "smile",
	"party", "cake", "beer",
];

// An icon's SVG text ("fill/wifi"), or null
export function iconText(key: string): string | null
{
	return files[`./icons/${key}.svg`] ?? null;
}
