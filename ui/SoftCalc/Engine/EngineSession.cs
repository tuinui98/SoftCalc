// EngineSession.cs - Typed engine operations with a restart watchdog
//
// Wraps EngineClient with the operations the UI needs. If the engine
// dies or stops answering, the session starts a new one and restores
// the settings and user definitions (from the last pcf_export), then
// rebuilds answer and $n from History (ResultTexts), and raises Restarted.
// `:restart` in Input asks for one (RestartNowAsync, owner 2026-11-30). Currency
// rates come from RatesProvider when the engine asks for them (M8).

using System.Diagnostics;
using System.Text.Json.Nodes;
using SoftCalc.Logic;

namespace SoftCalc.Engine;

// SettingsChanged: a `:` line changed the settings (owner 2026-11-26); Settings already holds them
internal sealed record EvalReply(string Kind, string Input, string DisplayInput, string Text, string Note = "",
	bool SettingsChanged = false, JsonObject? Timer = null,    // Timer: a :sw/:timer/:alarm line's action (engine timers.py)
	FormatsState? Formats = null, JsonObject? Qr = null);    // Qr: a :qr line's {text} or {clipboard} (engine qr.py)

// A History result for restore_results: its text, and the line it came from as typed (`#n` in :qr)
internal sealed record ResultLine(string Input, string Text);

// The number formats (`:fmt`, owner 2026-11-30, engine number_formats.py): those on (none: off),
// the minutes without use before they go off, the seconds left, and whether they just went off
internal sealed record FormatsState(IReadOnlyList<string> On, int Minutes, double Left, bool Ended)
{
	public bool IsOn => On.Count > 0;

	public static FormatsState? From(JsonNode? node)
	{
		if (node is not JsonObject state)
			return null;
		var on = (state["on"] as JsonArray)?.Select(item => (string?)item ?? "").ToList() ?? [];
		return new FormatsState(on, (int?)state["minutes"] ?? 10, (double?)state["left"] ?? 0, (bool?)state["ended"] == true);
	}
}

internal sealed record NamedValue(string Name, string Value);

// Part: the share of a period in a last row shorter than the rest (goal mode), "0.27"
internal sealed record ScheduleRow(int Period, string Start, string Interest, string Contribution, string End, string? Part = null);

// Goal mode (owner 2026-11-28): the field worked out, its value, and the length as "7 y 3 m 18 d"
// Value in the page's decimal places, Exact with every digit (kept if the field is set later),
// Values all five in the places (owner 2026-11-29)
internal sealed record GoalSolved(string Field, string Value, string LengthYmd, string Exact = "",
	IReadOnlyDictionary<string, string>? Values = null);

internal sealed record ScheduleReply(
	string FutureValue, string TotalContributions, string TotalInterest,
	IReadOnlyList<ScheduleRow> Rows, double Principal, IReadOnlyList<double> Contributions,
	IReadOnlyList<double> Interest, double PeriodsPerYear, double PeriodsPerUnit = 0, string LengthUnit = "years",
	double Partial = 0, GoalSolved? Solved = null, int RowCount = -1, int ScheduleId = 0)
{
	/// <summary>All the rows, also those not sent yet (row_limit).</summary>
	public int TotalRows => RowCount >= 0 ? RowCount : Rows.Count;
}

internal sealed record UserFunction(string Name, IReadOnlyList<string> Parameters, string Head, string Body);

internal sealed record EngineState(
	IReadOnlyList<NamedValue> Constants,
	IReadOnlyList<NamedValue> Variables,
	IReadOnlyList<UserFunction> Functions);

internal sealed record Catalog(
	IReadOnlyList<KeyValuePair<string, IReadOnlyList<string>>> FunctionGroups,
	IReadOnlyList<KeyValuePair<string, IReadOnlyList<string>>> ConversionGroups,
	IReadOnlyList<string> Formats,
	IReadOnlyList<string> Currencies,
	IReadOnlyList<KeyValuePair<string, IReadOnlyList<string>>>? CryptoGroups = null,    // coin -> its units
	IReadOnlyList<string>? CryptoTargets = null,    // currencies a coin unit converts to
	IReadOnlyDictionary<string, IReadOnlyList<KeyValuePair<string, IReadOnlyList<string>>>>? Subgroups = null);    // group -> its submenus

internal sealed class EngineSession : IDisposable
{
	private static readonly TimeSpan EvalTimeout = TimeSpan.FromSeconds(30);
	private static readonly TimeSpan QuickTimeout = TimeSpan.FromSeconds(10);
	private static readonly TimeSpan DrawsTimeout = TimeSpan.FromSeconds(120);    // 10000 shaped draws take a few seconds

	private readonly ProcessStartInfo _startInfo;
	private readonly SemaphoreSlim _gate = new(1, 1);
	private EngineClient? _client;
	private JsonObject _settings = new();
	private string _definitions = "";
	private JsonObject? _rates;
	private JsonObject? _prices;
	private JsonObject? _decks;

	public event EventHandler<string>? Restarted;

	// History's result texts, oldest first: answer and $n come back from them after a restart
	public Func<IEnumerable<ResultLine>>? ResultTexts { get; set; }

	// Raised with the full definitions text after it changed (definition, delete, import)
	public event EventHandler<string>? DefinitionsChanged;

	public string Definitions => _definitions;

	// Fetches currency rates (a set_rates payload) when an eval needs them
	public Func<Task<JsonObject>>? RatesProvider { get; set; }

	// Fetches coin prices (a set_prices payload) when an eval needs them (crypto_plan C1)
	public Func<Task<JsonObject>>? PricesProvider { get; set; }

	// card()'s decks (a `decks` payload) when they changed since the last call, else null (owner 2026-11-24)
	public Func<JsonObject?>? DecksProvider { get; set; }

	public EngineSession(ProcessStartInfo startInfo)
	{
		_startInfo = startInfo;
	}

	internal EngineClient? Client => _client;

	public bool IsStarted => _client != null;

	public async Task StartAsync()
	{
		_client = await EngineClient.StartAsync(_startInfo);
		_settings = await RequestAsync("settings", null, QuickTimeout);
		_settings.Remove("id");
		_settings.Remove("ok");
		_definitions = (string?)(await RequestAsync("pcf_export", null, QuickTimeout))["text"] ?? "";
	}

	//==================================================================
	//  Operations
	//==================================================================
	public async Task<EvalReply> EvalAsync(string input)
	{
		JsonObject reply;
		try
		{
			if (DecksProvider?.Invoke() is { } decks)
			{
				_decks = decks;
				await RequestAsync("decks", decks.DeepClone().AsObject(), QuickTimeout);
			}
			reply = await RequestAsync("eval", new JsonObject { ["input"] = input }, EvalTimeout);
		}
		catch (EngineLostException ex)
		{
			await RestartAsync(ex.Message);
			return new EvalReply("error", input, input, "ERROR:The engine stopped and was restarted; try again");
		}
		// a line may need rates and prices both: each is fetched once, then the line runs again
		bool rates = false, prices = false;
		while ((string?)reply["kind"] is "rates_needed" or "prices_needed")
		{
			bool needsRates = (string?)reply["kind"] == "rates_needed";
			if (needsRates ? rates : prices)
			{
				reply = Unavailable(input, needsRates ? "Currency rates unavailable" : "Coin prices unavailable");
				break;
			}
			reply = needsRates ? await EvalWithRatesAsync(input) : await EvalWithPricesAsync(input);
			(rates, prices) = (rates || needsRates, prices || !needsRates);
		}
		var result = new EvalReply(
			(string?)reply["kind"] ?? "error", (string?)reply["input"] ?? input,
			(string?)reply["display_input"] ?? input, (string?)reply["text"] ?? "", (string?)reply["note"] ?? "",
			reply["settings"] is JsonObject, reply["timer"]?.DeepClone() as JsonObject, FormatsState.From(reply["formats"]),
			reply["qr"]?.DeepClone() as JsonObject);
		if (reply["settings"] is JsonObject changed)
		{
			foreach (var (key, value) in changed)
			{
				_settings[key] = value?.DeepClone();
			}
		}
		if (result.Kind == "definition")
		{
			await SnapshotDefinitionsAsync();
		}
		return result;
	}

	// A stopwatch's measure into History (protocol `record`): kept as answer and $n, shown under its label
	public async Task<EvalReply> RecordAsync(string label, string value, string note)
	{
		try
		{
			var reply = await RequestAsync("record", new JsonObject { ["label"] = label, ["value"] = value, ["note"] = note }, QuickTimeout);
			return new EvalReply((string?)reply["kind"] ?? "error", label, (string?)reply["display_input"] ?? note,
				(string?)reply["text"] ?? "");
		}
		catch (EngineLostException ex)
		{
			await RestartAsync(ex.Message);
			return new EvalReply("error", label, note, "ERROR:The engine stopped and was restarted");
		}
	}

	// Fetch once, hand the rates over, evaluate again
	private async Task<JsonObject> EvalWithRatesAsync(string input)
	{
		if (RatesProvider == null)
		{
			return Unavailable(input, "Currency rates unavailable");
		}
		await SetRatesAsync(await RatesProvider());
		return await RequestAsync("eval", new JsonObject { ["input"] = input }, EvalTimeout);
	}

	private async Task<JsonObject> EvalWithPricesAsync(string input)
	{
		if (PricesProvider == null)
		{
			return Unavailable(input, "Coin prices unavailable");
		}
		await SetPricesAsync(await PricesProvider());
		return await RequestAsync("eval", new JsonObject { ["input"] = input }, EvalTimeout);
	}

	private static JsonObject Unavailable(string input, string why)
	{
		return new JsonObject { ["kind"] = "error", ["input"] = input, ["text"] = "ERROR:" + why };
	}

	public async Task SetPricesAsync(JsonObject payload)
	{
		_prices = payload.DeepClone().AsObject();
		await GuardedAsync("set_prices", payload);
	}

	public async Task SetRatesAsync(JsonObject payload)
	{
		_rates = payload.DeepClone().AsObject();
		await GuardedAsync("set_rates", payload);
	}

	public async Task<JsonObject> ChangeSettingsAsync(JsonObject changes)
	{
		var reply = await GuardedAsync("settings", changes);
		foreach (var (key, value) in reply)
		{
			if (key != "id" && key != "ok")
			{
				_settings[key] = value?.DeepClone();
			}
		}
		return _settings;
	}

	public JsonObject Settings => _settings;

	// The number formats' state (protocol `formats`); off: turn them off
	public async Task<FormatsState?> FormatsAsync(bool off)
	{
		var reply = await GuardedAsync("formats", off ? new JsonObject { ["off"] = true } : null);
		return FormatsState.From(reply);
	}

	public async Task ClearHistoryAsync()
	{
		await GuardedAsync("clear_history", null);
	}

	public async Task<EngineState> StateAsync()
	{
		var reply = await GuardedAsync("state", null);
		return new EngineState(
			NamedValues(reply["constants"]),
			NamedValues(reply["variables"]),
			reply["functions"]?.AsArray().Select(f => new UserFunction(
				(string?)f?["name"] ?? "",
				f?["params"]?.AsArray().Select(p => (string?)p ?? "").ToList() ?? new List<string>(),
				(string?)f?["head"] ?? "",
				(string?)f?["body"] ?? "")).ToList() ?? new List<UserFunction>());
	}

	public async Task<Catalog> CatalogAsync()
	{
		var reply = await GuardedAsync("catalog", null);
		return new Catalog(Groups(reply["functions"]), Groups(reply["conversions"]),
			reply["formats"]?.AsArray().Select(f => (string?)f ?? "").ToList() ?? new List<string>(),
			reply["currencies"]?.AsArray().Select(f => (string?)f ?? "").ToList() ?? new List<string>(),
			Groups(reply["crypto"]),
			reply["crypto_targets"]?.AsArray().Select(f => (string?)f ?? "").ToList() ?? new List<string>(),
			(reply["subgroups"] as JsonObject)?.ToDictionary(g => g.Key,
				g => (IReadOnlyList<KeyValuePair<string, IReadOnlyList<string>>>)Groups(g.Value)));
	}

	public async Task<(string Text, int Caret)> MenuInsertAsync(JsonObject arguments)
	{
		var reply = await GuardedAsync("menu_insert", arguments);
		return ((string?)reply["text"] ?? "", (int?)reply["caret"] ?? 0);
	}

	// Compound Interest table; an input error comes back as EngineRequestException
	// whose message starts with the field name ("years: must be positive")
	public async Task<ScheduleReply> ScheduleAsync(JsonObject arguments)
	{
		var reply = await GuardedAsync("schedule", arguments);
		var rows = Rows(reply["rows"]);
		var series = reply["series"];
		return new ScheduleReply(
			(string?)reply["future_value"] ?? "", (string?)reply["total_contributions"] ?? "",
			(string?)reply["total_interest"] ?? "", rows, (double?)series?["principal"] ?? 0,
			Numbers(series?["contributions"]), Numbers(series?["interest"]), (double?)reply["periods_per_year"] ?? 1,
			(double?)reply["periods_per_unit"] ?? 0, (string?)reply["length_unit"] ?? "years", (double?)reply["partial"] ?? 0,
			reply["solved"] is JsonObject solved
				? new GoalSolved((string?)solved["field"] ?? "", (string?)solved["value"] ?? "", (string?)solved["length_ymd"] ?? "",
					(string?)solved["exact"] ?? (string?)solved["value"] ?? "",
					(solved["values"] as JsonObject)?.ToDictionary(pair => pair.Key, pair => (string?)pair.Value ?? ""))
				: null,
			(int?)reply["row_count"] ?? -1, (int?)reply["schedule_id"] ?? 0);
	}

	// owner 2026-11-29: rows first .. first+count-1 of the last schedule, sent when shown or exported;
	// EngineRequestException when a newer schedule replaced it
	public async Task<IReadOnlyList<ScheduleRow>> ScheduleRowsAsync(int scheduleId, int first, int count)
	{
		var reply = await GuardedAsync("schedule_rows", new JsonObject { ["schedule_id"] = scheduleId, ["first"] = first, ["count"] = count });
		return Rows(reply["rows"]);
	}

	// owner 2026-11-29: Copy for Excel, the last schedule as tab text with formulas to paste at A1
	public async Task<string> ScheduleSheetAsync(int scheduleId)
	{
		var reply = await GuardedAsync("schedule_sheet", new JsonObject { ["schedule_id"] = scheduleId });
		return (string?)reply["text"] ?? "";
	}

	private static List<ScheduleRow> Rows(JsonNode? node)
	{
		return node?.AsArray().Select(r => new ScheduleRow(
			(int?)r?["period"] ?? 0, (string?)r?["start"] ?? "", (string?)r?["interest"] ?? "",
			(string?)r?["contribution"] ?? "", (string?)r?["end"] ?? "", (string?)r?["part"])).ToList() ?? new List<ScheduleRow>();
	}

	private static List<double> Numbers(JsonNode? node)
	{
		return node?.AsArray().Select(n => (double?)n ?? 0).ToList() ?? new List<double>();
	}

	// Removes a user variable or function; returns false if there was none
	public async Task<bool> DeleteAsync(string name)
	{
		try
		{
			await GuardedAsync("delete", new JsonObject { ["name"] = name });
		}
		catch (EngineRequestException)
		{
			return false;
		}
		await SnapshotDefinitionsAsync();
		return true;
	}

	// Samples a one-parameter function; null entries are gaps (undefined or complex)
	public async Task<IReadOnlyList<(double X, double Y)?>> PlotAsync(
		string function, string mode, double start, double end, int samples)
	{
		var reply = await GuardedAsync("plot", new JsonObject
		{
			["function"] = function, ["mode"] = mode, ["start"] = start, ["end"] = end, ["samples"] = samples,
		});
		var points = new List<(double X, double Y)?>();
		foreach (var node in reply["points"]?.AsArray() ?? new JsonArray())
		{
			if (node is JsonArray pair && pair.Count == 2)
			{
				points.Add(((double)pair[0]!, (double)pair[1]!));
			}
			else
			{
				points.Add(null);
			}
		}
		return points;
	}

	// Graph trace: full-precision text and a float; nulls where undefined (G2)
	// x as decimal text, as the status line shows it, so 1.43 is exactly 1.43 (not the nearest double)
	public async Task<(string? Text, double? Value)> ValueAtAsync(string function, string x)
	{
		var reply = await GuardedAsync("value_at", new JsonObject { ["function"] = function, ["x"] = x });
		return ((string?)reply["text"], (double?)reply["value"]);
	}

	// Equation in x and y: line segments (x1, y1, x2, y2) in the rectangle (graph2_plan G5)
	public async Task<IReadOnlyList<(double X1, double Y1, double X2, double Y2)>> PlotEquationAsync(
		string equation, WorldRect view, int cols, int rows, string? angle = null)
	{
		var request = new JsonObject
		{
			["equation"] = equation, ["x_min"] = view.MinX, ["x_max"] = view.MaxX, ["y_min"] = view.MinY, ["y_max"] = view.MaxY,
			["cols"] = cols, ["rows"] = rows,
		};
		if (angle != null)
		{
			request["angle"] = angle;    // this drawing only; the setting stays
		}
		var reply = await GuardedAsync("plot_equation", request);
		var segments = new List<(double, double, double, double)>();
		foreach (var node in reply["segments"]?.AsArray() ?? new JsonArray())
		{
			if (node is JsonArray s && s.Count == 4)
			{
				segments.Add(((double)s[0]!, (double)s[1]!, (double)s[2]!, (double)s[3]!));
			}
		}
		return segments;
	}

	// Trace on an equation: fix x (or y) at the exact text value, solve the other near guess (G6)
	public async Task<(string? X, string? Y, double? XValue, double? YValue)> EquationAtAsync(
		string equation, string axis, string value, double guess, double window)
	{
		var reply = await GuardedAsync("equation_at", new JsonObject
		{
			["equation"] = equation, ["axis"] = axis, ["value"] = value, ["guess"] = guess, ["window"] = window,
		});
		return ((string?)reply["x"], (string?)reply["y"], (double?)reply["x_value"], (double?)reply["y_value"]);
	}

	// Deleting a History result line removes `$n` (1 = newest) from the engine too
	public async Task DeleteResultAsync(int n)
	{
		await GuardedAsync("delete_result", new JsonObject { ["n"] = n });
	}

	// The engine's start info, for a window that runs an engine of its own (Random's Seed)
	internal ProcessStartInfo StartInfo => _startInfo;

	// Random window's Seed (protocol `draws`): rands(seed), then line count
	// times; the texts, or null and the engine's reason
	public async Task<(List<string>? Texts, string? Error)> DrawsAsync(string seed, string line, int count, bool unique)
	{
		var request = new JsonObject { ["seed"] = seed, ["line"] = line, ["count"] = count, ["unique"] = unique };
		try
		{
			var reply = await RequestAsync("draws", request, DrawsTimeout);
			return (reply["texts"]?.AsArray().Select(t => (string?)t ?? "").ToList() ?? new List<string>(), null);
		}
		catch (EngineRequestException ex)
		{
			return (null, ex.Message);
		}
		catch (EngineLostException ex)
		{
			await RestartAsync(ex.Message);
			return (null, "The engine stopped and was restarted; try again.");
		}
	}

	// The hint line under Input for the caret, or null (protocol `hint`, engine hints.py)
	public async Task<string?> HintAsync(string text, int caret)
	{
		var reply = await GuardedAsync("hint", new JsonObject { ["text"] = text, ["caret"] = caret });
		return (string?)reply["text"];
	}

	//==================================================================
	//  Plumbing
	//==================================================================
	private async Task<JsonObject> GuardedAsync(string op, JsonObject? arguments)
	{
		try
		{
			return await RequestAsync(op, arguments, QuickTimeout);
		}
		catch (EngineLostException ex)
		{
			await RestartAsync(ex.Message);
			return await RequestAsync(op, arguments, QuickTimeout);
		}
	}

	private async Task<JsonObject> RequestAsync(string op, JsonObject? arguments, TimeSpan timeout)
	{
		// One request at a time keeps restarts and snapshots consistent
		await _gate.WaitAsync();
		try
		{
			// Not started yet is not a lost engine: no restart for it. Read under the gate (RestartAsync)
			var client = _client ?? throw new EngineNotStartedException();
			return await client.RequestAsync(op, arguments, timeout);
		}
		finally
		{
			_gate.Release();
		}
	}

	private async Task SnapshotDefinitionsAsync()
	{
		_definitions = (string?)(await GuardedAsync("pcf_export", null))["text"] ?? _definitions;
		DefinitionsChanged?.Invoke(this, _definitions);
	}

	// A name or formula written for another program (export_forms.py, owner 2026-12-08); an
	// EngineRequestException names what cannot be written
	public async Task<string> ExportFormAsync(string form, string text, bool graph)
	{
		var reply = await GuardedAsync("export_form", new JsonObject { ["form"] = form, ["text"] = text, ["graph"] = graph });
		return (string?)reply["text"] ?? "";
	}

	// Replaces all user definitions; returns the skipped lines as "line N: text (reason)"
	public async Task<IReadOnlyList<string>> ImportDefinitionsAsync(string text)
	{
		var reply = await GuardedAsync("pcf_import", new JsonObject { ["text"] = text });
		await SnapshotDefinitionsAsync();
		return reply["skipped"]?.AsArray()
			.Select(s => $"line {(int?)s?["line"]}: {(string?)s?["text"]} ({(string?)s?["reason"]})")
			.ToList() ?? new List<string>();
	}

	// Rebuilds answer and $n from saved History results (oldest first)
	public async Task<int> RestoreResultsAsync(IEnumerable<ResultLine> lines)
	{
		var reply = await GuardedAsync("restore_results", RestoreRequest(lines.ToList()));
		return (int?)reply["restored"] ?? 0;
	}

	private static JsonObject RestoreRequest(IReadOnlyList<ResultLine> lines) => new()
	{
		["texts"] = new JsonArray(lines.Select(l => (JsonNode?)JsonValue.Create(l.Text)).ToArray()),
		["inputs"] = new JsonArray(lines.Select(l => (JsonNode?)JsonValue.Create(l.Input)).ToArray()),
	};

	public async Task RefreshSnapshotAsync()
	{
		await SnapshotDefinitionsAsync();
	}

	private async Task RestartAsync(string reason)
	{
		var clock = Stopwatch.StartNew();
		// Under the gate: a request waiting for it (the hint line's) then takes the new engine,
		// not the one just closed, which would count as lost and restart it again (owner 2026-11-30)
		await _gate.WaitAsync();
		try
		{
			_client?.Dispose();
			_client = await EngineClient.StartAsync(_startInfo);
		}
		finally
		{
			_gate.Release();
		}
		var restore = _settings.DeepClone().AsObject();
		await RequestAsync("settings", restore, QuickTimeout);
		await RequestAsync("pcf_import", new JsonObject { ["text"] = _definitions }, QuickTimeout);
		if (_rates != null)
		{
			await RequestAsync("set_rates", _rates.DeepClone().AsObject(), QuickTimeout);
		}
		if (_prices != null)
		{
			await RequestAsync("set_prices", _prices.DeepClone().AsObject(), QuickTimeout);
		}
		if (_decks != null)
		{
			await RequestAsync("decks", _decks.DeepClone().AsObject(), QuickTimeout);
		}
		if (ResultTexts?.Invoke() is { } lines)
		{
			await RequestAsync("restore_results", RestoreRequest(lines.ToList()), QuickTimeout);
		}
		LastRestart = clock.Elapsed;
		Restarted?.Invoke(this, reason);
	}

	// How long the last restart took, to the restored state (owner 2026-11-30)
	public TimeSpan LastRestart { get; private set; }

	// The engine's version (its ready line), "" before it starts
	public string Version => _client?.Version ?? "";

	// `:restart` (owner 2026-11-30): a new engine with the settings, definitions and $n back
	public Task RestartNowAsync(string reason) => RestartAsync(reason);

	private static List<NamedValue> NamedValues(JsonNode? node)
	{
		return node?.AsArray().Select(v => new NamedValue((string?)v?["name"] ?? "", (string?)v?["value"] ?? "")).ToList()
			?? new List<NamedValue>();
	}

	private static List<KeyValuePair<string, IReadOnlyList<string>>> Groups(JsonNode? node)
	{
		var groups = new List<KeyValuePair<string, IReadOnlyList<string>>>();
		if (node is JsonObject obj)
		{
			foreach (var (name, items) in obj)
			{
				IReadOnlyList<string> list = items?.AsArray().Select(i => (string?)i ?? "").ToList() ?? new List<string>();
				groups.Add(new KeyValuePair<string, IReadOnlyList<string>>(name, list));
			}
		}
		return groups;
	}

	public void Dispose()
	{
		_client?.Dispose();
		_gate.Dispose();
	}
}
