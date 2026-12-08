// EngineSessionTests.cs - The UI's engine connection against the real engine
//
// Uses the development engine (engine/.venv) found by EngineLocator, so
// these tests also check the Python side through the same pipe the
// window uses. Skipped when no engine is available.

using System.Text.Json.Nodes;
using SoftCalc.Engine;

namespace SoftCalc.Tests;

public sealed class EngineSessionTests : IAsyncLifetime
{
	private EngineSession? _session;

	public async Task InitializeAsync()
	{
		_session = new EngineSession(EngineLocator.Locate(Path.Combine(Path.GetTempPath(), "softcalc-test-engine")));
		await _session.StartAsync();
	}

	public Task DisposeAsync()
	{
		_session?.Dispose();
		return Task.CompletedTask;
	}

	private EngineSession Session => _session ?? throw new InvalidOperationException();

	[Fact]
	public async Task EvalReturnsDisplayAndResult()
	{
		await Session.EvalAsync("x=5");
		var reply = await Session.EvalAsync("2x+1");
		Assert.Equal(("result", "2x+1", "(2*5)+1", "11"), (reply.Kind, reply.Input, reply.DisplayInput, reply.Text));
	}

	// :timer and record over the real pipe (owner 2026-11-28): the action comes with the reply, a record is answer
	[Fact]
	public async Task TimerLinesSendTheirActionAndRecordKeepsAnswer()
	{
		var timer = await Session.EvalAsync(":timer 0:05*3 \"tea\"");
		Assert.Equal("definition", timer.Kind);
		Assert.NotNull(timer.Timer);
		Assert.Equal(("timer", "start", 900.0, "tea"), ((string?)timer.Timer!["kind"], (string?)timer.Timer["do"],
			(double?)timer.Timer["seconds"], (string?)timer.Timer["name"]));
		var list = await Session.EvalAsync(":sw *");
		Assert.Equal(("stopwatch", "list"), ((string?)list.Timer!["kind"], (string?)list.Timer["do"]));
		Assert.Equal("ERROR:A timer needs a length, not a number", (await Session.EvalAsync(":timer 90")).Text.Split(';')[0]);
		var record = await Session.RecordAsync("Lap 2", "0:00:41.20", "total 0:01:23.45");
		Assert.Equal(("result", "0:00:41.2", "Lap 2, total 0:01:23.45"), (record.Kind, record.Text, record.DisplayInput));
		Assert.Equal("0:01:22.4", (await Session.EvalAsync("answer*2")).Text);
	}

	// :fmt over the real pipe (owner 2026-11-30): the state comes with every reply, `formats` turns them off
	[Fact]
	public async Task NumberFormatsStateComesWithTheReply()
	{
		var off = await Session.EvalAsync("1+1");
		Assert.False(off.Formats!.IsOn);
		var on = await Session.EvalAsync(":fmt");
		Assert.Equal((true, 10, false), (on.Formats!.IsOn, on.Formats.Minutes, on.Formats.Ended));
		Assert.True(on.Formats.Left > 590);
		var line = await Session.EvalAsync("20k/2500");
		Assert.Equal(("8", "20000/2500", "20k/2500", "fmt"), (line.Text, line.Input, line.DisplayInput, line.Note));
		var state = await Session.FormatsAsync(off: true);
		Assert.False(state!.IsOn);
		Assert.Equal("error", (await Session.EvalAsync("2k")).Kind);
	}

	// :restart (owner 2026-11-30): a new engine keeps settings and definitions, and answer and $n come back from History
	[Fact]
	public async Task RestartBringsBackDefinitionsAndResults()
	{
		await Session.ChangeSettingsAsync(new System.Text.Json.Nodes.JsonObject { ["precision"] = 128 });
		await Session.EvalAsync("y=7");
		Session.ResultTexts = () => [new("5*2", "10"), new("4*5", "20")];
		string? said = null;
		Session.Restarted += (_, reason) => said = reason;
		await Session.RestartNowAsync("typed :restart");
		Assert.Equal("typed :restart", said);
		Assert.True(Session.LastRestart > TimeSpan.Zero);
		Assert.Matches(@"^\d+\.\d+\.\d+", Session.Version);
		Assert.Equal(128, (int?)Session.Settings["precision"]);
		Assert.Equal("27", (await Session.EvalAsync("y+answer")).Text);
		Assert.Equal("17", (await Session.EvalAsync("y+$3")).Text);    // $1 is the newest (27)
		Assert.Equal("4*5 = 20", (string?)(await Session.EvalAsync(":qr #3 = $3")).Qr?["text"]);    // #n came back too
	}

	// A request waiting while :restart runs takes the new engine, so there is one restart, not two (owner 2026-11-30)
	[Fact]
	public async Task ARequestDuringRestartDoesNotRestartAgain()
	{
		int restarts = 0;
		Session.Restarted += (_, _) => restarts++;
		var restart = Session.RestartNowAsync("typed :restart");
		var line = Session.EvalAsync("1+2");
		await Task.WhenAll(restart, line);
		Assert.Equal("3", (await line).Text);
		Assert.Equal("3", (await Session.EvalAsync("1+2")).Text);
		Assert.Equal(1, restarts);
	}

	// card() (owner 2026-11-24): the decks go to the engine before a line when they changed
	[Fact]
	public async Task CardDrawsFromTheDecksHandedOver()
	{
		var mine = new[] { new SoftCalc.Logic.Deck { Name = "Dice", Cards = Enumerable.Range(1, 6).Select(n => new SoftCalc.Logic.Card { Name = n.ToString() }).ToList() } };
		int asked = 0;
		Session.DecksProvider = () => asked++ == 0 ? SoftCalc.Persistence.CardStore.EngineDecks(mine) : null;
		var reply = await Session.EvalAsync("card(\"dice\")*10");
		Assert.Equal("result", reply.Kind);
		Assert.Contains(reply.Text, new[] { "10", "20", "30", "40", "50", "60" });
		// the ready-made decks by either name, the jokers left out
		var pack = await Session.EvalAsync("card(\"ไพ่ 1 สำรับ\", 52, 1)");
		Assert.DoesNotContain("Joker", pack.Text);
		Assert.Equal(52, pack.Text.Split(", ").Length);
		// a Thai deck name gives Thai cards, an English one English
		Assert.Contains((await Session.EvalAsync("card(\"วันในสัปดาห์\")")).Text, new[] { "จันทร์", "อังคาร", "พุธ", "พฤหัสบดี", "ศุกร์", "เสาร์", "อาทิตย์" });
		Assert.EndsWith("day", (await Session.EvalAsync("card(\"Days of the week\")")).Text);
		Assert.Equal("ERROR:card: no deck named 'Nope'", (await Session.EvalAsync("card(\"Nope\")")).Text);
		Assert.Equal(5, asked);    // asked before each line
	}

	[Fact]
	public async Task ErrorsAndEmptyInputAreKinds()
	{
		Assert.Equal("error", (await Session.EvalAsync("1/0")).Kind);
		Assert.Equal("empty", (await Session.EvalAsync("")).Kind);
	}

	[Fact]
	public async Task NonAsciiSurvivesThePipe()
	{
		var reply = await Session.EvalAsync("ก=1");
		Assert.Equal(("error", "ก=1"), (reply.Kind, reply.Input));
	}

	[Fact]
	public async Task SettingsAreTracked()
	{
		var settings = await Session.ChangeSettingsAsync(new JsonObject { ["base"] = "hex" });
		Assert.Equal("hex", (string?)settings["base"]);
		Assert.Equal("0xFF", (await Session.EvalAsync("255")).Text);
	}

	[Fact]
	public async Task TypedSettingsAreTracked()
	{
		var reply = await Session.EvalAsync(":deg :prec 64");
		Assert.True(reply.SettingsChanged);
		Assert.Equal(("definition", "Degrees, Precision 64"), (reply.Kind, reply.Text));
		Assert.Equal("deg", (string?)Session.Settings["angle"]);
		Assert.Equal(64, (int?)Session.Settings["precision"]);
		Assert.False((await Session.EvalAsync(":")).SettingsChanged);
		Assert.False((await Session.EvalAsync(":prec 100")).SettingsChanged);
		Assert.Equal(64, (int?)Session.Settings["precision"]);
	}

	[Fact]
	public async Task StateListsUserFunctions()
	{
		await Session.EvalAsync("grow(p, n)=p*2^n");
		var state = await Session.StateAsync();
		var grow = Assert.Single(state.Functions, f => f.Name == "grow");
		Assert.Equal(new[] { "p", "n" }, grow.Parameters);
		Assert.Equal("grow(p, n)=", grow.Head);
	}

	[Fact]
	public async Task CatalogAndMenuInsert()
	{
		var catalog = await Session.CatalogAsync();
		Assert.Contains(catalog.ConversionGroups, g => g.Key == "Length");
		var (text, caret) = await Session.MenuInsertAsync(new JsonObject
		{
			["kind"] = "function", ["name"] = "sqrt", ["text"] = "2", ["caret"] = 1,
		});
		Assert.Equal(("sqrt(2)", 7), (text, caret));
	}

	[Fact]
	public async Task DeleteRemovesAndReportsMissing()
	{
		await Session.EvalAsync("gone=1");
		Assert.True(await Session.DeleteAsync("gone"));
		Assert.False(await Session.DeleteAsync("gone"));
		Assert.Equal("error", (await Session.EvalAsync("gone")).Kind);
	}

	[Fact]
	public async Task PlotReturnsPointsAndGaps()
	{
		await Session.EvalAsync("r(x)=sqrt(x)");
		var points = await Session.PlotAsync("r", "xy", -1, 1, 3);
		Assert.Null(points[0]);
		Assert.Equal((1.0, 1.0), points[2]);
	}

	[Fact]
	public async Task ValueAtGivesFullPrecisionOrNothing()
	{
		await Session.EvalAsync("r(x)=sqrt(x)");
		var (text, value) = await Session.ValueAtAsync("r", "2");
		Assert.StartsWith("1.41421356237309504880", text);
		Assert.Equal(Math.Sqrt(2), value!.Value, 9);
		Assert.Equal((null, null), await Session.ValueAtAsync("r", "-1"));
		await Session.EvalAsync("sq(x)=x^2");
		Assert.Equal("2.0449", (await Session.ValueAtAsync("sq", "1.43")).Text);    // the x as shown, not the nearest double
	}

	[Fact]
	public async Task EveryGraphExampleDrawsAndDefines()
	{
		// as the gallery draws them: in radians even when the calculator is in degrees
		await Session.ChangeSettingsAsync(new System.Text.Json.Nodes.JsonObject { ["angle"] = "deg" });
		foreach (var example in SoftCalc.Logic.GraphExamples.Functions.Concat(SoftCalc.Logic.GraphExamples.Equations))
		{
			var segments = await Session.PlotEquationAsync(example.IsEquation ? example.Text : "y=" + example.Text, example.View, 40, 30, "rad");
			Assert.True(segments.Count > 50, example.Title);
			double high = segments.Max(s => Math.Max(s.Y1, s.Y2)), low = segments.Min(s => Math.Min(s.Y1, s.Y2));
			Assert.True(!example.UsesAngles || high - low > 0.3 * (example.View.MaxY - example.View.MinY), example.Title + " is flat");
			if (!example.IsEquation)
			{
				Assert.Equal("definition", (await Session.EvalAsync(example.Definition)).Kind);
			}
		}
		Assert.Equal("deg", (string?)Session.Settings["angle"]);    // the drawings left the setting alone
		await Session.ChangeSettingsAsync(new System.Text.Json.Nodes.JsonObject { ["angle"] = "rad" });
	}

	[Fact]
	public async Task EquationPlotsAndSolvesOverThePipe()
	{
		await Session.EvalAsync("r=2");
		var segments = await Session.PlotEquationAsync("x^2+y^2=r^2", new SoftCalc.Logic.WorldRect(-3, 3, -3, 3), 12, 12);
		Assert.NotEmpty(segments);
		Assert.All(segments, s => Assert.Equal(2, Math.Sqrt(s.X1 * s.X1 + s.Y1 * s.Y1), 1));
		var (x, y, xValue, yValue) = await Session.EquationAtAsync("x^2+y^2=r^2", "x", "1", 1.7, 0.3);
		Assert.Equal("1", x);
		Assert.StartsWith("1.7320508075688772935", y);
		Assert.Equal(1.0, xValue!.Value);
		Assert.Equal(Math.Sqrt(3), yValue!.Value, 12);
		await Assert.ThrowsAnyAsync<EngineException>(() => Session.PlotEquationAsync("x+1", new SoftCalc.Logic.WorldRect(-1, 1, -1, 1), 2, 2));
	}

	[Fact]
	public async Task DeletedDefinitionStaysDeletedAfterRestart()
	{
		await Session.EvalAsync("temp=7");
		await Session.DeleteAsync("temp");
		Session.Client!.KillForTest();
		await Session.EvalAsync("1");    // lost, triggers the restart
		Assert.Equal("error", (await Session.EvalAsync("temp")).Kind);
	}

	[Fact]
	public async Task RequestBeforeStartIsNotTreatedAsLostEngine()
	{
		using var notStarted = new EngineSession(EngineLocator.Locate(Path.Combine(Path.GetTempPath(), "softcalc-test-engine")));
		bool restarted = false;
		notStarted.Restarted += (_, _) => restarted = true;
		await Assert.ThrowsAsync<EngineNotStartedException>(() => notStarted.EvalAsync("1"));
		await Assert.ThrowsAsync<EngineNotStartedException>(() => notStarted.PlotAsync("g", "xy", 0, 1, 2));
		Assert.False(restarted);
	}

	[Fact]
	public async Task RestoreResultsFeedsAnswerAndRefs()
	{
		Assert.Equal(2, await Session.RestoreResultsAsync(new ResultLine[] { new("10", "10"), new("", "Tuesday, 27 October 2026"), new("255", "0xFF") }));
		Assert.Equal("256", (await Session.EvalAsync("answer+1")).Text);
		Assert.Equal("10", (await Session.EvalAsync("$4")).Text);    // the long date keeps its place
	}

	[Fact]
	public async Task DeleteResultRenumbersAndHintConverts()
	{
		await Session.EvalAsync("10");
		await Session.EvalAsync("20");
		await Session.DeleteResultAsync(1);
		Assert.Equal("10", (await Session.EvalAsync("answer")).Text);    // answer follows $1
		Assert.Equal("0x1F = 31", await Session.HintAsync("0x1F", 4));
		Assert.StartsWith("sqrt(x)", await Session.HintAsync("sqrt(31", 7));
		Assert.Null(await Session.HintAsync("1+2", 3));
	}

	[Fact]
	public async Task ExportFormWritesAFunctionOrSaysWhyNot()
	{
		await Session.EvalAsync("f(x)=x^2+1");
		Assert.Equal("f = @(x) x.^2 + 1;", await Session.ExportFormAsync("matlab", "f", false));
		Assert.Equal("Plot[x^3, {x, -10, 10}]", await Session.ExportFormAsync("wolfram", "x^3", true));
		var error = await Assert.ThrowsAsync<EngineRequestException>(() => Session.ExportFormAsync("matlab", "fv(1,2,3)", false));
		Assert.Equal("Can't write fv() in MATLAB", error.Message);
	}

	[Fact]
	public async Task ImportReportsSkippedLinesAndRaisesChanged()
	{
		string? changed = null;
		Session.DefinitionsChanged += (_, text) => changed = text;
		var skipped = await Session.ImportDefinitionsAsync("zzv=\r\nk=3\r\nh(x) = x*k\r\n");
		Assert.Single(skipped);
		Assert.Contains("h(x) = x*k", changed);
		Assert.Equal("6", (await Session.EvalAsync("h(2)")).Text);
	}

	[Fact]
	public async Task CrashIsRecoveredWithDefinitionsAndSettings()
	{
		string? notice = null;
		Session.Restarted += (_, reason) => notice = reason;
		await Session.EvalAsync("keep=41");
		await Session.ChangeSettingsAsync(new JsonObject { ["precision"] = 64 });

		Session.Client!.KillForTest();
		var lost = await Session.EvalAsync("keep+1");
		Assert.Equal("error", lost.Kind);
		Assert.NotNull(notice);

		Assert.Equal("42", (await Session.EvalAsync("keep+1")).Text);
		Assert.Equal(64, (int?)Session.Settings["precision"]);
		Assert.Equal(64 + 2, (await Session.EvalAsync("1/3")).Text.Length);
	}

	//==================================================================
	//  M8: currency rates on demand, Compound Interest schedule
	//==================================================================
	private static JsonObject Rates(bool stale = false)
	{
		var later = DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds();
		return new JsonObject
		{
			["date"] = "2026-11-05", ["rates"] = new JsonObject { ["USD"] = "1.25", ["THB"] = "40" },
			["stale"] = stale, ["next_check"] = later,
		};
	}

	[Fact]
	public async Task CurrencyFetchesOnceThenEvaluatesAgain()
	{
		int calls = 0;
		Session.RatesProvider = () =>
		{
			calls++;
			return Task.FromResult(Rates());
		};
		var reply = await Session.EvalAsync("2 [usd->thb]");
		Assert.Equal(("result", "64", "ECB 2026-11-05"), (reply.Kind, reply.Text, reply.Note));
		await Session.EvalAsync("3 [usd->thb]");
		Assert.Equal(1, calls);
		Assert.Equal("", (await Session.EvalAsync("1+1")).Note);
	}

	[Fact]
	public async Task NoRatesAvailableIsAnError()
	{
		var none = new JsonObject
		{
			["date"] = null, ["rates"] = new JsonObject(), ["stale"] = true,
			["next_check"] = DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds(),
		};
		Session.RatesProvider = () => Task.FromResult(none);
		var reply = await Session.EvalAsync("2 [usd->thb]");
		Assert.Equal(("error", "ERROR:Currency rates unavailable"), (reply.Kind, reply.Text));
	}

	[Fact]
	public async Task RatesSurviveARestart()
	{
		await Session.SetRatesAsync(Rates(stale: true));
		Session.Client!.KillForTest();
		await Session.EvalAsync("1");
		Session.RatesProvider = () => throw new InvalidOperationException("should not fetch");
		var reply = await Session.EvalAsync("1 [usd->thb]");
		Assert.Equal(("32", "ECB 2026-11-05, offline"), (reply.Text, reply.Note));
	}

	[Fact]
	public async Task ScheduleGivesTotalsRowsAndSeries()
	{
		var reply = await Session.ScheduleAsync(new JsonObject
		{
			["principal"] = "1000", ["annual_rate"] = "12", ["years"] = "1", ["compounding"] = "quarterly",
		});
		Assert.Equal(4, reply.Rows.Count);
		Assert.Equal((4.0, 1000.0), (reply.PeriodsPerYear, reply.Principal));
		Assert.Equal(reply.FutureValue, reply.Rows[^1].End);
		Assert.Equal(4, reply.Interest.Count);
		Assert.Equal((4.0, "years"), (reply.PeriodsPerUnit, reply.LengthUnit));
	}

	// owner 2026-11-29: long tables come a block at a time; a newer schedule makes the old rows stale
	[Fact]
	public async Task ScheduleRowsComeWhenAskedFor()
	{
		var arguments = new JsonObject
		{
			["principal"] = "1000", ["annual_rate"] = "12", ["years"] = "3", ["compounding"] = "monthly",
			["table_decimals"] = 2, ["row_limit"] = 10,
		};
		var reply = await Session.ScheduleAsync(arguments);
		Assert.Equal((10, 36), (reply.Rows.Count, reply.TotalRows));
		var rest = await Session.ScheduleRowsAsync(reply.ScheduleId, 30, 10);
		Assert.Equal((6, 31, reply.FutureValue), (rest.Count, rest[0].Period, rest[^1].End));
		var newer = await Session.ScheduleAsync(arguments.DeepClone().AsObject());
		Assert.NotEqual(reply.ScheduleId, newer.ScheduleId);
		await Assert.ThrowsAsync<EngineRequestException>(() => Session.ScheduleRowsAsync(reply.ScheduleId, 0, 5));
	}

	// owner 2026-11-29: Copy for Excel, the order the window sends gives the inputs' order
	[Fact]
	public async Task ScheduleSheetIsTabTextWithFormulas()
	{
		var reply = await Session.ScheduleAsync(new JsonObject
		{
			["mode"] = "goal", ["solve"] = "principal", ["target"] = "2000", ["principal"] = "", ["annual_rate"] = "10",
			["years"] = "2", ["rate_unit"] = "yearly", ["row_limit"] = 0,
			["order"] = new JsonArray("principal", "years", "target", "contribution", "annual_rate"),
		});
		string text = await Session.ScheduleSheetAsync(reply.ScheduleId);
		var lines = text.Split("\r\n");
		Assert.StartsWith("Principal (result)\t", lines[2]);
		Assert.StartsWith("Interest rate %\t10\t", lines[3]);
		Assert.Contains("\t=B", text);
		Assert.EndsWith("\r\n", text);
	}

	// owner 2026-11-28: goal mode works out one field; a length may end in a part period
	[Fact]
	public async Task GoalWorksOutTheLengthWithAPartRow()
	{
		var reply = await Session.ScheduleAsync(new JsonObject
		{
			["mode"] = "goal", ["solve"] = "years", ["target"] = "2000", ["principal"] = "1000", ["annual_rate"] = "10",
			["years"] = "", ["rate_unit"] = "yearly", ["length_unit"] = "years", ["table_decimals"] = 2,
		});
		Assert.NotNull(reply.Solved);
		Assert.Equal(("years", "7 y 3 m 8 d"), (reply.Solved!.Field, reply.Solved.LengthYmd));
		// owner 2026-11-29: the worked-out field in the page's places, every digit kept; all five back
		Assert.Equal("7.27", reply.Solved.Value);
		Assert.Equal(7.2725409, double.Parse(reply.Solved.Exact, System.Globalization.CultureInfo.InvariantCulture), 6);
		Assert.Equal(("2000.00", "1000.00"), (reply.Solved.Values!["target"], reply.Solved.Values["principal"]));
		Assert.Equal("2000.00", reply.FutureValue);
		Assert.Equal((8, "0.2725", "2000.00"), (reply.Rows.Count, reply.Rows[^1].Part, reply.Rows[^1].End));
		Assert.Equal(0.2725, reply.Partial, 4);
	}

	// owner 2026-11-28: 1% a month for 18 months, monthly; the chart's x in months
	[Fact]
	public async Task ScheduleTakesRateAndLengthUnits()
	{
		var reply = await Session.ScheduleAsync(new JsonObject
		{
			["principal"] = "1000", ["annual_rate"] = "1", ["years"] = "18", ["compounding"] = "monthly",
			["rate_unit"] = "monthly", ["length_unit"] = "months",
		});
		Assert.Equal(18, reply.Rows.Count);
		Assert.Equal((1.0, "months"), (reply.PeriodsPerUnit, reply.LengthUnit));
		Assert.Equal(1000 * Math.Pow(1.01, 18), double.Parse(reply.FutureValue, System.Globalization.CultureInfo.InvariantCulture), 6);
	}

	[Fact]
	public async Task ScheduleErrorsNameTheField()
	{
		var error = await Assert.ThrowsAsync<EngineRequestException>(() => Session.ScheduleAsync(new JsonObject
		{
			["principal"] = "1000", ["annual_rate"] = "5", ["years"] = "-1",
		}));
		Assert.StartsWith("years:", error.Message);
	}
}
