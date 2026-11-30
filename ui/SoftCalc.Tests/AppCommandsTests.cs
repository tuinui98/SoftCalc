// AppCommandsTests.cs - `:exit`, `:quit`, `:restart` read before the engine (owner 2026-11-30)

using SoftCalc.Logic;

namespace SoftCalc.Tests;

public class AppCommandsTests
{
	[Theory]
	[InlineData(":exit", "exit")]
	[InlineData(" :Quit ", "exit")]
	[InlineData(": restart", "restart")]
	[InlineData(":RESTART", "restart")]
	[InlineData(":exit now", null)]
	[InlineData("exit", null)]
	[InlineData(":deg", null)]
	public void ReadsTheLine(string text, string? expected)
	{
		Assert.Equal(expected, AppCommands.Of(text));
	}
}
