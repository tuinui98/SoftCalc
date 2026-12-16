// Gs1Prefix.cs - What a product number's first digits say (owner 2026-12-16, barcodes round A)
//
// The first three digits of an EAN-13 (a UPC-A with a 0 put in front) name
// the GS1 member office that gave the number out, from GS1's public prefix
// list: where the brand registered, not where the goods were made. 978/979
// are books (ISBN; 979-0 printed music, ISMN), 977 serials (ISSN), 2 a
// store's own numbers, 05 and 98-99 coupons. An EAN-8 reads the same way.

namespace SoftCalc.Logic;

internal static class Gs1Prefix
{
	// (first, last, who): three-digit ranges, low to high
	private static readonly (int First, int Last, string Who)[] Ranges =
	[
		(0, 19, "GS1 US (United States and Canada)"),
		(20, 29, "a store's own number"),
		(30, 39, "GS1 US, medicines"),
		(40, 49, "a store's own number"),
		(50, 59, "a coupon (GS1 US)"),
		(60, 139, "GS1 US (United States and Canada)"),
		(200, 299, "a store's own number"),
		(300, 379, "GS1 France"),
		(380, 380, "GS1 Bulgaria"),
		(383, 383, "GS1 Slovenia"),
		(385, 385, "GS1 Croatia"),
		(387, 387, "GS1 Bosnia and Herzegovina"),
		(389, 389, "GS1 Montenegro"),
		(390, 390, "GS1 Kosovo"),
		(400, 440, "GS1 Germany"),
		(450, 459, "GS1 Japan"),
		(460, 469, "GS1 Russia"),
		(470, 470, "GS1 Kyrgyzstan"),
		(471, 471, "GS1 Taiwan"),
		(474, 474, "GS1 Estonia"),
		(475, 475, "GS1 Latvia"),
		(476, 476, "GS1 Azerbaijan"),
		(477, 477, "GS1 Lithuania"),
		(478, 478, "GS1 Uzbekistan"),
		(479, 479, "GS1 Sri Lanka"),
		(480, 480, "GS1 Philippines"),
		(481, 481, "GS1 Belarus"),
		(482, 482, "GS1 Ukraine"),
		(483, 483, "GS1 Turkmenistan"),
		(484, 484, "GS1 Moldova"),
		(485, 485, "GS1 Armenia"),
		(486, 486, "GS1 Georgia"),
		(487, 487, "GS1 Kazakhstan"),
		(488, 488, "GS1 Tajikistan"),
		(489, 489, "GS1 Hong Kong"),
		(490, 499, "GS1 Japan"),
		(500, 509, "GS1 UK"),
		(520, 521, "GS1 Greece"),
		(528, 528, "GS1 Lebanon"),
		(529, 529, "GS1 Cyprus"),
		(530, 530, "GS1 Albania"),
		(531, 531, "GS1 North Macedonia"),
		(535, 535, "GS1 Malta"),
		(539, 539, "GS1 Ireland"),
		(540, 549, "GS1 Belgium and Luxembourg"),
		(560, 560, "GS1 Portugal"),
		(569, 569, "GS1 Iceland"),
		(570, 579, "GS1 Denmark"),
		(590, 590, "GS1 Poland"),
		(594, 594, "GS1 Romania"),
		(599, 599, "GS1 Hungary"),
		(600, 601, "GS1 South Africa"),
		(603, 603, "GS1 Ghana"),
		(604, 604, "GS1 Senegal"),
		(608, 608, "GS1 Bahrain"),
		(609, 609, "GS1 Mauritius"),
		(611, 611, "GS1 Morocco"),
		(613, 613, "GS1 Algeria"),
		(615, 615, "GS1 Nigeria"),
		(616, 616, "GS1 Kenya"),
		(617, 617, "GS1 Cameroon"),
		(618, 618, "GS1 Côte d'Ivoire"),
		(619, 619, "GS1 Tunisia"),
		(620, 620, "GS1 Tanzania"),
		(621, 621, "GS1 Syria"),
		(622, 622, "GS1 Egypt"),
		(623, 623, "GS1 Brunei"),
		(624, 624, "GS1 Libya"),
		(625, 625, "GS1 Jordan"),
		(626, 626, "GS1 Iran"),
		(627, 627, "GS1 Kuwait"),
		(628, 628, "GS1 Saudi Arabia"),
		(629, 629, "GS1 Emirates"),
		(630, 630, "GS1 Qatar"),
		(631, 631, "GS1 Namibia"),
		(640, 649, "GS1 Finland"),
		(680, 681, "GS1 China"),
		(690, 699, "GS1 China"),
		(700, 709, "GS1 Norway"),
		(729, 729, "GS1 Israel"),
		(730, 739, "GS1 Sweden"),
		(740, 740, "GS1 Guatemala"),
		(741, 741, "GS1 El Salvador"),
		(742, 742, "GS1 Honduras"),
		(743, 743, "GS1 Nicaragua"),
		(744, 744, "GS1 Costa Rica"),
		(745, 745, "GS1 Panama"),
		(746, 746, "GS1 Dominican Republic"),
		(750, 750, "GS1 Mexico"),
		(754, 755, "GS1 Canada"),
		(759, 759, "GS1 Venezuela"),
		(760, 769, "GS1 Switzerland"),
		(770, 771, "GS1 Colombia"),
		(773, 773, "GS1 Uruguay"),
		(775, 775, "GS1 Peru"),
		(777, 777, "GS1 Bolivia"),
		(778, 779, "GS1 Argentina"),
		(780, 780, "GS1 Chile"),
		(784, 784, "GS1 Paraguay"),
		(786, 786, "GS1 Ecuador"),
		(789, 790, "GS1 Brazil"),
		(800, 839, "GS1 Italy"),
		(840, 849, "GS1 Spain"),
		(850, 850, "GS1 Cuba"),
		(858, 858, "GS1 Slovakia"),
		(859, 859, "GS1 Czechia"),
		(860, 860, "GS1 Serbia"),
		(865, 865, "GS1 Mongolia"),
		(867, 867, "GS1 North Korea"),
		(868, 869, "GS1 Türkiye"),
		(870, 879, "GS1 Netherlands"),
		(880, 881, "GS1 Korea"),
		(883, 883, "GS1 Myanmar"),
		(884, 884, "GS1 Cambodia"),
		(885, 885, "GS1 Thailand"),
		(888, 888, "GS1 Singapore"),
		(890, 890, "GS1 India"),
		(893, 893, "GS1 Vietnam"),
		(896, 896, "GS1 Pakistan"),
		(899, 899, "GS1 Indonesia"),
		(900, 919, "GS1 Austria"),
		(930, 939, "GS1 Australia"),
		(940, 949, "GS1 New Zealand"),
		(950, 950, "GS1 Global Office"),
		(951, 951, "GS1 Global Office (EPC)"),
		(955, 955, "GS1 Malaysia"),
		(958, 958, "GS1 Macau"),
		(960, 969, "GS1 Global Office (short numbers)"),
		(977, 977, "a serial publication (ISSN)"),
		(978, 979, "a book (ISBN)"),
		(980, 980, "a refund receipt"),
		(981, 984, "a coupon"),
		(990, 999, "a coupon"),
	];

	/// <summary>Who gave the number out, from its first three digits; null for a range no one holds.</summary>
	public static string? Who(string prefix)
	{
		if (prefix.Length != 3 || !int.TryParse(prefix, out int value))
		{
			return null;
		}
		foreach (var (first, last, who) in Ranges)
		{
			if (value >= first && value <= last)
			{
				return who;
			}
		}
		return null;
	}

	/// <summary>The info line's words for a product number read as kind (EAN-13, EAN-8, UPC-A, UPC-E).</summary>
	public static string Product(string digits, string kind)
	{
		string article = kind[0] == 'E' ? "an" : "a";
		// a UPC is an EAN-13 with a 0 in front; a UPC-E is a squeezed UPC-A, its first digit its number system
		string ean = kind switch
		{
			"UPC-A" => "0" + digits,
			"UPC-E" => "00" + digits,
			_ => digits,
		};
		if (ean.Length < 3)
		{
			return $"{article} {kind} number";
		}
		if (kind == "EAN-13" && ean.StartsWith("9790", StringComparison.Ordinal))
		{
			return $"{article} {kind} number, printed music (ISMN)";
		}
		string prefix = ean[..3];
		string? who = Who(prefix);
		return who == null
			? $"{article} {kind} number ({prefix}: a prefix no one holds)"
			: who.StartsWith("GS1", StringComparison.Ordinal)
				? $"{article} {kind} product number, given out by {who} ({prefix})"
				: $"{article} {kind} number, {who} ({prefix})";
	}
}
