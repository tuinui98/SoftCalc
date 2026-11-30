// AppCommands.cs - `:exit`, `:quit` and `:restart` typed in Input (owner 2026-11-30)
//
// The UI reads them before the engine sees the line, so `:restart` works
// whatever state the engine is in. The same rule as the web app
// (web/app/src/lib/calc.ts appCommand).

using System.Text.RegularExpressions;

namespace SoftCalc.Logic;

internal static partial class AppCommands
{
	public const string Exit = "exit";
	public const string Restart = "restart";

	[GeneratedRegex(@"^\s*:\s*(exit|quit|restart)\s*$", RegexOptions.IgnoreCase)]
	private static partial Regex Line();

	/// <summary>Exit, Restart, or null for any other line.</summary>
	public static string? Of(string text)
	{
		var match = Line().Match(text);
		if (!match.Success)
			return null;
		return match.Groups[1].Value.ToLowerInvariant() == Restart ? Restart : Exit;
	}
}
