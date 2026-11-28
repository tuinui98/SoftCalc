// DrawEditor.cs - New draw / Edit tab: the name and the steps of a draw tab (design/random_plan.md R7)
//
// Owner 2026-11-14: each step pools any decks (the user's own and the
// ready-made ones) with extra cards typed for this draw only, which are
// not saved as a deck; each card can be unticked (Days without Saturday
// and Sunday); Use weights and No repeat are set per step. The theme
// and Effects are set here too (owner 2026-11-14), not on the tab. Works on a
// copy of the steps: OK keeps them, Cancel drops them.
//
// Owner 2026-11-14 (conditions): extra cards take "|weight" and ">>condition";
// a deck card's condition is set in the Then row. Save as deck turns the
// extra cards into a deck of the user's own, conditions and all.

using SoftCalc.Logic;
using SoftCalc.Persistence;

namespace SoftCalc.UI;

internal sealed class DrawEditor : Form
{
	private readonly CardStore _store;
	private readonly string _language;
	private readonly Func<Deck?, Deck?> _newDeck;
	private readonly List<DrawStep> _steps;
	private readonly TextBox _name = new() { Width = 220 };
	private readonly ComboBox _theme = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 120 };
	private readonly CheckBox _effects = new() { Text = "E&ffects", AutoSize = true, Margin = new Padding(8, 6, 3, 3) };
	private readonly ListBox _stepList = new() { Dock = DockStyle.Fill, IntegralHeight = false };
	private readonly GroupBox _stepBox = new() { Dock = DockStyle.Fill, Padding = new Padding(6) };
	private readonly ListBox _decks = new() { Width = 260, Height = 64, IntegralHeight = false };
	private readonly ComboBox _deckChoice = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220, MaxDropDownItems = 20 };
	private readonly TextBox _extra = new()
	{
		Multiline = true, Height = 44, Width = 340, ScrollBars = ScrollBars.Vertical, AcceptsReturn = true,
		PlaceholderText = "Cards for this draw only, e.g.  Run, Badminton, Gym>>Gym deck|2, Swim>>stop",
	};
	private readonly CheckedListBox _cardList = new() { Dock = DockStyle.Fill, CheckOnClick = true, IntegralHeight = false };
	private readonly Label _cardCount = new() { AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new Padding(3, 8, 3, 3) };
	private readonly CheckBox _weights = new() { Text = "Use &weights", AutoSize = true };
	private readonly CheckBox _noRepeat = new() { Text = "No &repeat (like a pile: a drawn card stays out until Shuffle)", AutoSize = true };
	private readonly Label _error = new() { AutoSize = true, Dock = DockStyle.Bottom, ForeColor = Theme.Error, Padding = new Padding(0, 4, 0, 4) };
	private readonly ComboBox _thenKind = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 130 };
	private readonly NumericUpDown _thenStep = new() { Minimum = 1, Maximum = CardDraws.MaxSteps, Width = 50 };
	private readonly ComboBox _thenDeck = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170, MaxDropDownItems = 20 };
	private readonly NumericUpDown _thenCount = new() { Minimum = 1, Maximum = CardThen.MaxCount, Width = 50 };
	private readonly CheckBox _thenStop = new() { Text = "then stop", AutoSize = true, Margin = new Padding(6, 6, 3, 3) };
	private readonly Label _thenNote = new() { AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new Padding(6, 7, 3, 3) };
	private static readonly string[] ThenKinds = { "Next step", "Stop the line", "Skip to step", "Draw from deck" };
	private List<PoolCard> _pool = new();
	private bool _showing;

	public string ResultName => _name.Text.Trim();
	public List<DrawStep> ResultSteps => _steps;
	public string ResultTheme => CardDraws.Themes[Math.Max(0, _theme.SelectedIndex)];
	public bool ResultEffects => _effects.Checked;

	public DrawEditor(string title, string name, IEnumerable<DrawStep> steps, CardStore store, string language, Func<Deck?, Deck?> newDeck,
		string theme, bool effects)
	{
		_store = store;
		_language = language;
		_newDeck = newDeck;
		_steps = steps.Select(Copy).ToList();
		if (_steps.Count == 0)
		{
			_steps.Add(new DrawStep());
		}
		Text = title;
		Icon = SvgIcon.ProgramIcon();
		ShowInTaskbar = false;
		MinimizeBox = false;
		StartPosition = FormStartPosition.CenterParent;
		AutoScaleMode = AutoScaleMode.Dpi;
		ClientSize = new Size(720, 600);
		MinimumSize = new Size(640, 520);
		Padding = new Padding(8);

		//==================================================================
		//  Name and steps
		//==================================================================
		var nameRow = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top, WrapContents = false, Padding = new Padding(0, 0, 0, 6) };
		nameRow.Controls.Add(new Label { Text = "&Name", AutoSize = true, Margin = new Padding(3, 7, 6, 3) });
		nameRow.Controls.Add(_name);
		_name.Text = name;
		nameRow.Controls.Add(new Label { Text = "T&heme", AutoSize = true, Margin = new Padding(14, 7, 6, 3) });
		_theme.Items.AddRange(CardDraws.ThemeNames);
		_theme.SelectedIndex = Math.Max(0, Array.IndexOf(CardDraws.Themes, theme));
		nameRow.Controls.Add(_theme);
		_effects.Checked = effects;
		nameRow.Controls.Add(_effects);
		new ToolTip().SetToolTip(_effects, "Play the theme while drawing one line; a click skips it");

		var stepButtons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Bottom, WrapContents = true };
		var addStep = new Button { Text = "Add &step", AutoSize = true };
		addStep.Click += (_, _) => AddStep();
		var removeStep = new Button { Text = "Remove", AutoSize = true };
		removeStep.Click += (_, _) => RemoveStep();
		var up = new Button { Text = "▲", AutoSize = true };
		up.Click += (_, _) => MoveStep(-1);
		var down = new Button { Text = "▼", AutoSize = true };
		down.Click += (_, _) => MoveStep(1);
		stepButtons.Controls.AddRange(new Control[] { addStep, removeStep, up, down });
		var stepsBox = new GroupBox { Text = "Steps", Dock = DockStyle.Left, Width = 170, Padding = new Padding(6) };
		stepsBox.Controls.Add(_stepList);
		stepsBox.Controls.Add(stepButtons);
		var stepNote = new Label
		{
			Dock = DockStyle.Bottom, AutoSize = true, MaximumSize = new Size(156, 0), ForeColor = SystemColors.GrayText,
			Text = "One Draw gives a card from each step, in turn.", Padding = new Padding(0, 4, 0, 4),
		};
		stepsBox.Controls.Add(stepNote);
		_stepList.SelectedIndexChanged += (_, _) => ShowStep();

		//==================================================================
		//  The chosen step
		//==================================================================
		var deckRow = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Top, ColumnCount = 2 };
		deckRow.Controls.Add(Caption("&Decks"), 0, 0);
		var deckButtons = new FlowLayoutPanel { AutoSize = true, Margin = Padding.Empty, WrapContents = true, MaximumSize = new Size(460, 0) };
		var addDeck = new Button { Text = "&Add", AutoSize = true };
		addDeck.Click += (_, _) => AddDeck();
		var removeDeck = new Button { Text = "R&emove deck", AutoSize = true };
		removeDeck.Click += (_, _) => RemoveDeck();
		var newDeckButton = new Button { Text = "New dec&k...", AutoSize = true };
		newDeckButton.Click += (_, _) => MakeDeck();
		deckButtons.Controls.AddRange(new Control[] { _deckChoice, addDeck, removeDeck, newDeckButton });
		var deckColumn = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, Margin = Padding.Empty, WrapContents = false };
		deckColumn.Controls.Add(_decks);
		deckColumn.Controls.Add(deckButtons);
		deckRow.Controls.Add(deckColumn, 1, 0);
		deckRow.Controls.Add(Caption("E&xtra"), 0, 1);
		var extraColumn = new FlowLayoutPanel { AutoSize = true, Margin = Padding.Empty, WrapContents = false };
		var saveDeck = new Button { Text = "Sa&ve as deck...", AutoSize = true };
		saveDeck.Click += (_, _) => SaveAsDeck();
		new ToolTip().SetToolTip(saveDeck, "Make the extra cards a deck of your own, with their weights and conditions");
		extraColumn.Controls.Add(_extra);
		extraColumn.Controls.Add(saveDeck);
		deckRow.Controls.Add(extraColumn, 1, 1);
		new ToolTip().SetToolTip(_extra, "Split by lines, else commas, else spaces. Not saved as a deck.\n"
			+ "name|2: a weight.  name>>stop: end the line.  name>>step 3: skip to step 3.\n"
			+ "name>>Gym: draw a card from the deck Gym too (Gym*2: two cards, Gym,stop: then end the line).\n"
			+ "[1,100]: a card for each number; [0,1,0.25]: a step of 0.25; fish [1,3] each: fish 1 each ... fish 3 each.");
		_extra.TextChanged += (_, _) =>
		{
			if (!_showing && Current is { } step)
			{
				step.Extra = _extra.Text;
				FillCards();
				FillSteps();
			}
		};

		var cardTop = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top, WrapContents = false };
		var all = new Button { Text = "A&ll", AutoSize = true };
		all.Click += (_, _) => TickAll(true);
		var none = new Button { Text = "N&one", AutoSize = true };
		none.Click += (_, _) => TickAll(false);
		cardTop.Controls.AddRange(new Control[] { Caption("&Cards"), all, none, _cardCount });
		_cardList.ItemCheck += (_, e) =>
		{
			if (_showing || Current is not { } step)
			{
				return;
			}
			string key = _pool[e.Index].Key;
			step.Off.Remove(key);
			if (e.NewValue == CheckState.Unchecked)
			{
				step.Off.Add(key);
			}
			BeginInvoke(() => ShowCount());
		};
		var options = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Bottom, FlowDirection = FlowDirection.TopDown, WrapContents = false };
		options.Controls.Add(_weights);
		options.Controls.Add(_noRepeat);
		_weights.CheckedChanged += (_, _) => SetOption(s => s.Weights = _weights.Checked);
		_noRepeat.CheckedChanged += (_, _) => SetOption(s => s.NoRepeat = _noRepeat.Checked);

		//==================================================================
		//  Then: the chosen deck card's condition
		//==================================================================
		var thenRow = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Bottom, WrapContents = true };
		_thenKind.Items.AddRange(ThenKinds);
		thenRow.Controls.AddRange(new Control[] { Caption("&Then"), _thenKind, _thenStep, _thenDeck, _thenCount, _thenStop, _thenNote });
		new ToolTip().SetToolTip(_thenCount, "Cards to draw from the deck, all different");
		_thenKind.SelectedIndexChanged += (_, _) => SetThen();
		_thenStep.ValueChanged += (_, _) => SetThen();
		_thenDeck.SelectedIndexChanged += (_, _) => SetThen();
		_thenCount.ValueChanged += (_, _) => SetThen();
		_thenStop.CheckedChanged += (_, _) => SetThen();
		_cardList.SelectedIndexChanged += (_, _) => ShowThen();

		_stepBox.Controls.Add(_cardList);
		_stepBox.Controls.Add(thenRow);
		_stepBox.Controls.Add(cardTop);
		_stepBox.Controls.Add(options);
		_stepBox.Controls.Add(deckRow);

		var ok = new Button { Text = "OK", AutoSize = true, MinimumSize = new Size(80, 0) };
		ok.Click += (_, _) => Finish();
		var cancel = new Button { Text = "Cancel", AutoSize = true, MinimumSize = new Size(80, 0), DialogResult = DialogResult.Cancel };
		var okRow = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft };
		okRow.Controls.Add(cancel);
		okRow.Controls.Add(ok);
		AcceptButton = ok;
		CancelButton = cancel;

		var middle = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8, 0, 0, 0) };
		middle.Controls.Add(_stepBox);
		Controls.Add(middle);
		Controls.Add(stepsBox);
		Controls.Add(_error);
		Controls.Add(okRow);
		Controls.Add(nameRow);
		FillDeckChoice();
		FillSteps();
		_stepList.SelectedIndex = 0;
		ShowStep();
		WindowMemory.Remember(this, "draw_editor");    // owner 2026-11-29: its size and place kept
	}

	private DrawStep? Current => _stepList.SelectedIndex >= 0 && _stepList.SelectedIndex < _steps.Count ? _steps[_stepList.SelectedIndex] : null;

	private static DrawStep Copy(DrawStep s)
	{
		return new DrawStep
		{
			Decks = s.Decks.ToList(), Extra = s.Extra, Off = s.Off.ToList(), Weights = s.Weights, NoRepeat = s.NoRepeat,
			Drawn = s.Drawn.ToList(), Counts = new Dictionary<string, int>(s.Counts), Then = new Dictionary<string, string>(s.Then),
			SubDrawn = s.SubDrawn.ToDictionary(kv => kv.Key, kv => kv.Value.ToList()), Order = s.Order.ToList(),
			SubCounts = s.SubCounts.ToDictionary(kv => kv.Key, kv => new Dictionary<string, int>(kv.Value)),
		};
	}

	//==================================================================
	//  Steps
	//==================================================================
	private void FillSteps()
	{
		int selected = _stepList.SelectedIndex;
		_showing = true;
		_stepList.BeginUpdate();
		_stepList.Items.Clear();
		for (int i = 0; i < _steps.Count; i++)
		{
			_stepList.Items.Add($"{i + 1}. {Summary(_steps[i])}");
		}
		_stepList.EndUpdate();
		_stepList.SelectedIndex = Math.Clamp(selected, 0, _steps.Count - 1);
		_showing = false;
		if (_stepList.SelectedIndex != selected)
		{
			ShowStep();
		}
	}

	// "Days + 2 extra" for a step
	private string Summary(DrawStep step)
	{
		var parts = step.Decks.Select(id => _store.Find(id)?.Shown(_language) ?? "(deck gone)").ToList();
		int extra = CardDraws.ExtraEntries(step.Extra).Count;
		if (extra > 0)
		{
			parts.Add($"{extra} extra");
		}
		return parts.Count == 0 ? "(no cards)" : string.Join(" + ", parts);
	}

	private void AddStep()
	{
		if (_steps.Count >= CardDraws.MaxSteps)
		{
			_error.Text = $"At most {CardDraws.MaxSteps} steps.";
			return;
		}
		_steps.Add(new DrawStep());
		FillSteps();
		_stepList.SelectedIndex = _steps.Count - 1;
		ShowStep();
	}

	private void RemoveStep()
	{
		if (_steps.Count <= 1 || Current is not { } step)
		{
			return;
		}
		int index = _stepList.SelectedIndex;
		_steps.Remove(step);
		FillSteps();
		_stepList.SelectedIndex = Math.Min(index, _steps.Count - 1);
		ShowStep();
	}

	private void MoveStep(int by)
	{
		int index = _stepList.SelectedIndex, target = index + by;
		if (index < 0 || target < 0 || target >= _steps.Count)
		{
			return;
		}
		(_steps[index], _steps[target]) = (_steps[target], _steps[index]);
		FillSteps();
		_stepList.SelectedIndex = target;
		ShowStep();
	}

	private void ShowStep()
	{
		if (_showing || Current is not { } step)
		{
			return;
		}
		_showing = true;
		_stepBox.Text = $"Step {_stepList.SelectedIndex + 1}";
		_decks.Items.Clear();
		foreach (string id in step.Decks)
		{
			_decks.Items.Add(new Choice(id, _store.Find(id)?.Shown(_language) ?? "(deck gone)"));
		}
		_extra.Text = step.Extra;
		_weights.Checked = step.Weights;
		_noRepeat.Checked = step.NoRepeat;
		_showing = false;
		FillCards();
	}

	private void SetOption(Action<DrawStep> change)
	{
		if (!_showing && Current is { } step)
		{
			change(step);
			FillCards();
		}
	}

	//==================================================================
	//  Decks and cards
	//==================================================================
	private sealed record Choice(string Id, string Text)
	{
		public override string ToString() => Text;
	}

	private void FillDeckChoice()
	{
		_deckChoice.Items.Clear();
		foreach (var deck in _store.File.Decks)
		{
			_deckChoice.Items.Add(new Choice(deck.Id, deck.Name));
		}
		foreach (var deck in ReadyDecks.All)
		{
			_deckChoice.Items.Add(new Choice(deck.Id, deck.Shown(_language) + "  (ready-made)"));
		}
		if (_deckChoice.Items.Count > 0)
		{
			_deckChoice.SelectedIndex = 0;
		}
		_thenDeck.Items.Clear();
		_thenDeck.Items.AddRange(_store.File.Decks.Select(d => d.Name).Concat(ReadyDecks.All.Select(d => d.Shown(_language)))
			.Distinct(StringComparer.OrdinalIgnoreCase).Cast<object>().ToArray());
	}

	private void AddDeck()
	{
		if (_deckChoice.SelectedItem is Choice choice)
		{
			AddDeck(choice.Id);
		}
	}

	private void AddDeck(string id)
	{
		if (Current is not { } step || step.Decks.Contains(id) || _store.Find(id) is not { } deck)
		{
			return;
		}
		step.Decks.Add(id);
		// cards that start unticked (the jokers)
		step.Off.AddRange(deck.Cards.Where(c => c.Off).Select(c => CardDraws.Key(id, c)));
		ShowStep();
		FillSteps();
	}

	private void RemoveDeck()
	{
		if (Current is not { } step || _decks.SelectedItem is not Choice choice)
		{
			return;
		}
		step.Decks.Remove(choice.Id);
		step.Off.RemoveAll(k => k.StartsWith(choice.Id + "/", StringComparison.Ordinal));
		ShowStep();
		FillSteps();
	}

	private void MakeDeck()
	{
		if (_newDeck(null) is { } deck)
		{
			FillDeckChoice();
			AddDeck(deck.Id);
		}
	}

	private void FillCards()
	{
		if (Current is not { } step)
		{
			return;
		}
		_showing = true;
		int selected = _cardList.SelectedIndex;
		_pool = CardDraws.Pool(step, _store.Find);
		var off = new HashSet<string>(step.Off);
		_cardList.BeginUpdate();
		_cardList.Items.Clear();
		foreach (var p in _pool)
		{
			string weight = step.Weights && p.Card.Weight > 1 ? $"   ×{p.Card.Weight}" : "";
			string then = CardThen.Parse(p.Then).Then is { } t && t.Format() is { Length: > 0 } text ? CardDraws.SubJoiner + text : "";
			_cardList.Items.Add(p.Card.Shown(_language) + weight + then, !off.Contains(p.Key));
		}
		_cardList.SelectedIndex = selected < _pool.Count ? selected : -1;
		_cardList.EndUpdate();
		_showing = false;
		ShowCount();
		ShowThen();
	}

	//==================================================================
	//  Then
	//==================================================================
	private PoolCard? ChosenCard => _cardList.SelectedIndex >= 0 && _cardList.SelectedIndex < _pool.Count ? _pool[_cardList.SelectedIndex] : null;

	private void ShowThen()
	{
		if (_showing)
		{
			return;
		}
		_showing = true;
		var card = ChosenCard;
		bool deckCard = card != null && card.Source != CardDraws.ExtraSource;
		var then = card == null ? CardThen.Next : CardThen.Parse(card.Then).Then ?? CardThen.Next;
		_thenKind.Enabled = deckCard;
		_thenKind.SelectedIndex = then.Deck != null ? 3 : (int)then.Flow;
		_thenStep.Value = Math.Clamp(then.Step < 1 ? _stepList.SelectedIndex + 2 : then.Step, 1, CardDraws.MaxSteps);
		_thenDeck.SelectedIndex = then.Deck == null ? (_thenDeck.Items.Count > 0 ? 0 : -1)
			: _thenDeck.Items.Cast<string>().ToList().FindIndex(n => n.Equals(then.Deck, StringComparison.OrdinalIgnoreCase));
		_thenCount.Value = Math.Clamp(then.Count, 1, CardThen.MaxCount);
		_thenStop.Checked = then.Flow == ThenFlow.Stop;
		_thenStep.Visible = _thenKind.SelectedIndex == 2;
		_thenDeck.Visible = _thenCount.Visible = _thenStop.Visible = _thenKind.SelectedIndex == 3;
		_thenNote.Text = card == null ? "Choose a card." : deckCard ? "" : "Extra card: type >> after its name.";
		_showing = false;
	}

	private void SetThen()
	{
		if (_showing || Current is not { } step || ChosenCard is not { } card || card.Source == CardDraws.ExtraSource)
		{
			return;
		}
		var then = _thenKind.SelectedIndex switch
		{
			1 => new CardThen(null, 1, ThenFlow.Stop, 0),
			2 => new CardThen(null, 1, ThenFlow.Step, (int)_thenStep.Value),
			3 when _thenDeck.SelectedItem is string deck => new CardThen(deck, (int)_thenCount.Value,
				_thenStop.Checked ? ThenFlow.Stop : ThenFlow.Next, 0),
			_ => CardThen.Next,
		};
		string text = then.Format();
		step.Then.Remove(card.Key);
		if (text.Length > 0)
		{
			step.Then[card.Key] = text;
		}
		FillCards();
	}

	// The extra cards become a deck of the user's own; the step then uses that deck
	private void SaveAsDeck()
	{
		if (Current is not { } step)
		{
			return;
		}
		var extras = _pool.Where(p => p.Source == CardDraws.ExtraSource).ToList();
		if (extras.Count == 0)
		{
			_error.Text = "No extra cards to save: type them in Extra.";
			return;
		}
		var start = new Deck
		{
			Id = CardStore.NewId(), Name = _store.FreeName($"Step {_stepList.SelectedIndex + 1} cards"),
			Cards = extras.Select(p => new Card { Name = p.Card.Name, Weight = p.Card.Weight }).ToList(),
		};
		if (_newDeck(start) is not { } deck)
		{
			return;
		}
		FillDeckChoice();
		step.Decks.Add(deck.Id);
		// the extras' conditions, ticks, No repeat pile and counts move to the deck's cards
		foreach (var p in extras)
		{
			if (deck.Cards.FirstOrDefault(c => c.Name.Equals(p.Card.Name, StringComparison.OrdinalIgnoreCase)) is not { } card)
			{
				continue;
			}
			string key = CardDraws.Key(deck.Id, card);
			if (p.Then.Length > 0)
			{
				step.Then[key] = p.Then;
			}
			if (step.Off.Remove(p.Key))
			{
				step.Off.Add(key);
			}
			if (step.Drawn.Remove(p.Key))
			{
				step.Drawn.Add(key);
			}
			if (step.Counts.Remove(p.Key, out int times))
			{
				step.Counts[key] = times;
			}
		}
		step.Extra = "";
		ShowStep();
		FillSteps();
		_error.Text = "";
	}

	private void ShowCount()
	{
		_cardCount.Text = $"{_cardList.CheckedItems.Count} of {_pool.Count} ticked";
	}

	private void TickAll(bool tick)
	{
		if (Current is not { } step)
		{
			return;
		}
		var keys = _pool.Select(p => p.Key).ToHashSet();
		step.Off.RemoveAll(keys.Contains);
		if (!tick)
		{
			step.Off.AddRange(keys);
		}
		FillCards();
	}

	//==================================================================
	//  OK
	//==================================================================
	private void Finish()
	{
		if (ResultName.Length == 0)
		{
			_error.Text = "The draw needs a name.";
			_name.Focus();
			return;
		}
		for (int i = 0; i < _steps.Count; i++)
		{
			var step = _steps[i];
			if (CardDraws.Live(new DrawStep { Off = step.Off }, CardDraws.Pool(step, _store.Find)).Count == 0)
			{
				_error.Text = $"Step {i + 1} has no ticked cards: add a deck or extra cards.";
				_stepList.SelectedIndex = i;
				return;
			}
			if (CardDraws.Check(_steps, i, _store.Find, _store.Named, _language) is { } mistake)
			{
				_error.Text = mistake;
				_stepList.SelectedIndex = i;
				return;
			}
			// keys that left the pool no longer count as drawn or unticked
			var keys = CardDraws.Pool(step, _store.Find).Select(p => p.Key).ToHashSet();
			step.Off.RemoveAll(k => !keys.Contains(k));
			step.Drawn.RemoveAll(k => !keys.Contains(k));
			foreach (string key in step.Then.Keys.Where(k => !keys.Contains(k)).ToList())
			{
				step.Then.Remove(key);
			}
			step.Off = step.Off.Distinct().ToList();
		}
		DialogResult = DialogResult.OK;
	}

	private static Label Caption(string text)
	{
		return new Label { Text = text, AutoSize = true, Anchor = AnchorStyles.Left | AnchorStyles.Top, Margin = new Padding(3, 7, 6, 3) };
	}
}
