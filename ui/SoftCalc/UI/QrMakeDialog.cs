// QrMakeDialog.cs - A form for a code phones act on (owner 2026-12-15, QR window round 7)
//
// One small form for each kind in the QR Code window's Input: a link,
// and under Make: a phone number, a text message, an e-mail, a contact,
// an event and a place. The fields are given by the kind; OK asks
// Logic/QrPayload.cs for the text, and a wrong field is named below the
// fields and focused. Nothing typed is kept between openings; a Choice
// (the form of a text message or an event, owner 2026-12-15) is kept
// until SoftCalc closes. Place takes a map link too, the clipboard's
// when it holds one, and Look up asks Google where a short link goes.

using SoftCalc.Logic;

namespace SoftCalc.UI;

internal enum FieldKind
{
	Text,
	Lines,
	When,
	Check,
	Choice,
}

/// <summary>A field of a form: its label, kind and tip.</summary>
internal sealed record QrField(string Label, FieldKind Kind = FieldKind.Text, string Tip = "", string[]? Choices = null);

/// <summary>A button beside the first field: it gives what it found, for under the fields, or throws QrFieldException.</summary>
internal sealed record QrExtra(string Label, string Tip, Func<string, Task<string>> Run);

/// <summary>A kind of code: its menu text, the form's title and fields, and how the fields' values make the text.</summary>
internal sealed record QrMaker(string Menu, string Title, QrField[] Fields, Func<object[], string> Make,
	QrExtra? Extra = null, Func<string, bool>? FromClipboard = null, bool Maps = false, Func<string, string?>? Status = null)
{
	/// <summary>The form's name in QrEdit (Logic/QrFields.cs): the menu text's first word, lower case.</summary>
	public string Key => Menu.Replace("&", "").Split(' ', '(')[0].TrimEnd('.').ToLowerInvariant() switch
	{
		"text" => "sms",
		"e-mail" => "email",
		var word => word,
	};
}

internal static class QrMakeDialog
{
	public static readonly QrMaker Link = new("&Link", "Link QR Code",
		new[] { new QrField("&Link:", Tip: "A web address; https:// is put before one without it") },
		v => QrPayload.Url((string)v[0]));

	/// <summary>The kinds under Make, in its menu's order.</summary>
	public static readonly QrMaker[] Makers =
	{
		new("&Phone number...", "Phone Number QR Code",
			new[] { new QrField("&Number:", Tip: "The phone calls it; + and the country code to call from abroad") },
			v => QrPayload.Phone((string)v[0])),
		new("&Text message (SMS)...", "Text Message QR Code",
			new[]
			{
				new QrField("&Number:"), new QrField("&Message:", FieldKind.Lines),
				new QrField("&Form:", FieldKind.Choice, "Scanners differ: try each with your phones",
					new[] { "sms:number?body= (Android)", "sms:number&body= (iPhone)", "SMSTO:number:message (older scanners)" }),
			},
			v => QrPayload.Sms((string)v[0], (string)v[1], (SmsForm)(int)v[2])),
		new("&E-mail...", "E-mail QR Code",
			new[] { new QrField("&To:"), new QrField("&Subject:"), new QrField("&Body:", FieldKind.Lines) },
			v => QrPayload.Email((string)v[0], (string)v[1], (string)v[2])),
		new("&Contact (vCard)...", "Contact QR Code",
			new[]
			{
				new QrField("&Given name:"), new QrField("&Family name:"), new QrField("&Phone:"), new QrField("&E-mail:"),
				new QrField("&Organisation:"), new QrField("&Address:", FieldKind.Lines), new QrField("&Website:"),
				new QrField("&Note:", FieldKind.Lines),
			},
			v => QrPayload.Contact((string)v[0], (string)v[1], (string)v[2], (string)v[3], (string)v[4], (string)v[5],
				(string)v[6], (string)v[7])),
		new("E&vent...", "Event QR Code",
			new[]
			{
				new QrField("&Title:"), new QrField("&Starts:", FieldKind.When), new QrField("E&nds:", FieldKind.When),
				new QrField("&All day", FieldKind.Check, "Whole days: the times are left out"), new QrField("&Place:"),
				new QrField("&Notes:", FieldKind.Lines),
				new QrField("&Form:", FieldKind.Choice, "Scanners differ: try each with your phones",
					new[]
					{
						"Google Calendar link", "VEVENT (as ZXing writes it)", "iCalendar, whole (RFC 5545)",
						"Outlook.com link",
					}),
			},
			v => QrPayload.Event((string)v[0], (DateTime)v[1], (DateTime)v[2], (bool)v[3], (string)v[4], (string)v[5],
				(EventForm)(int)v[6])),
		new("P&lace (map)...", "Place QR Code",
			new[]
			{
				new QrField("&Place:", Tip: "Latitude and longitude as a map copies them (13.7563, 100.5018), geo:, or a link"
					+ " from Google Maps, OpenStreetMap, Bing, Apple or Longdo"),
			},
			v => QrPayload.Place((string)v[0]),
			new QrExtra("Look &up", "A short link (maps.app.goo.gl, shared from the phone app) holds no place:"
				+ " this asks Google where it goes; other links and numbers are read here", async text =>
				{
					var found = QrMaps.Locate(text);
					if (found == null && QrMaps.IsShortLink(text))
					{
						found = await QrMaps.Resolve(text);
					}
					return found is { } place ? $"Found: {place.Lat}, {place.Lon}"
						: QrMaps.IsShortLink(text) ? throw new QrFieldException(0, "No place found: open the link, then copy the browser's address")
						: throw new QrFieldException(0, "No place in it: a latitude and longitude, or a map link");
				}),
			text => QrMaps.Find(text) != null || QrMaps.IsShortLink(text), Maps: true,
			Status: text => QrMaps.Locate(text) is { } place ? $"Found: {place.Lat}, {place.Lon}"
				: QrMaps.IsShortLink(text) ? "A short link: press Look up" : null),
	};

	// The values in the inputs: text, a time, a tick, a choice
	private static void Fill(Control[] inputs, object[] values)
	{
		for (int i = 0; i < inputs.Length && i < values.Length; i++)
		{
			switch (inputs[i], values[i])
			{
				case (DateTimePicker picker, DateTime time):
					picker.Value = time < picker.MinDate ? picker.MinDate : time > picker.MaxDate ? picker.MaxDate : time;
					break;
				case (CheckBox check, bool on):
					check.Checked = on;
					break;
				case (ComboBox choice, int index):
					choice.SelectedIndex = Math.Clamp(index, 0, choice.Items.Count - 1);
					break;
				case (TextBox box, string text):
					box.Text = text.ReplaceLineEndings(box.Multiline ? "\r\n" : " ");
					break;
			}
		}
	}

	// the Choice picked last in each form, until SoftCalc closes
	private static readonly Dictionary<string, int> Picked = new();

	private static ComboBox Choice(QrField field, int picked)
	{
		var box = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 300 };
		box.Items.AddRange(field.Choices ?? Array.Empty<string>());
		box.SelectedIndex = Math.Clamp(picked, 0, box.Items.Count - 1);
		return box;
	}

	/// <summary>The code's text, or null when cancelled. edit: the fields filled in from a code's text (Edit).</summary>
	public static string? Ask(IWin32Window? owner, QrMaker maker, QrEdit? edit = null)
	{
		//==================================================================
		//  BLOCK 1 — Form : a row for each field, the error, OK and Cancel
		//==================================================================
		using var form = new Form
		{
			Text = maker.Title, FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false,
			ShowInTaskbar = false, StartPosition = FormStartPosition.CenterParent, AutoSize = true,
			AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(10),
		};
		var grid = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Dock = DockStyle.Fill };
		var tips = new ToolTip();
		var inputs = new Control[maker.Fields.Length];
		var now = DateTime.Now;
		var hour = new DateTime(now.Year, now.Month, now.Day, now.Hour, 0, 0).AddHours(1);
		for (int i = 0; i < maker.Fields.Length; i++)
		{
			var field = maker.Fields[i];
			Control input = field.Kind switch
			{
				FieldKind.Lines => new TextBox { Width = 300, Height = 60, Multiline = true, AcceptsReturn = true, ScrollBars = ScrollBars.Vertical },
				FieldKind.When => new DateTimePicker
				{
					Width = 200, Format = DateTimePickerFormat.Custom, CustomFormat = "yyyy-MM-dd  HH:mm",
					Value = hour.AddHours(inputs.Take(i).OfType<DateTimePicker>().Count()),    // the end an hour after the start
				},
				FieldKind.Check => new CheckBox { Text = field.Label, AutoSize = true },
				FieldKind.Choice => Choice(field, Picked.GetValueOrDefault(maker.Title + i)),
				_ => new TextBox { Width = 300 },
			};
			if (field.Kind != FieldKind.Check)
			{
				grid.Controls.Add(new Label { Text = field.Label, AutoSize = true, Anchor = AnchorStyles.Left }, 0, i);
			}
			grid.Controls.Add(input, 1, i);
			if (field.Tip.Length > 0)
			{
				tips.SetToolTip(input, field.Tip);
			}
			inputs[i] = input;
		}
		// the first field from the clipboard, when it fits (a map link for Place)
		if (maker.FromClipboard != null && Clipboard.ContainsText() && Clipboard.GetText().Trim() is { Length: > 0 } clip
			&& maker.FromClipboard(clip))
		{
			inputs[0].Text = clip;
		}
		// All day: the pickers show dates only
		foreach (var check in inputs.OfType<CheckBox>())
		{
			check.CheckedChanged += (_, _) =>
			{
				foreach (var picker in inputs.OfType<DateTimePicker>())
				{
					picker.CustomFormat = check.Checked ? "yyyy-MM-dd" : "yyyy-MM-dd  HH:mm";
				}
			};
		}
		// Edit: the fields from the code's text, and what the form cannot hold
		CheckBox? keep = null;
		if (edit != null)
		{
			Fill(inputs, edit.Values);
			if (edit.KeptOut.Length > 0)
			{
				var kept = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0) };
				kept.Controls.Add(new Label
				{
					Text = "Not in the form: " + string.Join("; ", edit.KeptOut), AutoSize = true, MaximumSize = new Size(320, 0),
					ForeColor = SystemColors.GrayText,
				});
				if (edit.NoteField >= 0)
				{
					// owner 2026-12-17: kept at the end of the note, or left out
					keep = new CheckBox { Text = "&Keep them at the end of " + maker.Fields[edit.NoteField].Label.Replace("&", "").TrimEnd(':'),
						AutoSize = true, Checked = true };
					kept.Controls.Add(keep);
				}
				else
				{
					kept.Controls.Add(new Label { Text = "They are left out when the code is made", AutoSize = true, ForeColor = SystemColors.GrayText });
				}
				grid.Controls.Add(kept, 1, inputs.Length);
			}
		}
		int below = inputs.Length + 1;
		var error = new Label { AutoSize = true, ForeColor = Theme.Error, MaximumSize = new Size(320, 0) };
		grid.Controls.Add(error, 1, below);
		// under the fields: what is wrong in red, what was found in green (owner 2026-12-15)
		void Say(string text, bool bad)
		{
			error.ForeColor = bad ? Theme.Error : Theme.Good;
			error.Text = text;
		}
		if (maker.Status is { } status)
		{
			void Show() => Say(status(inputs[0].Text.Trim()) ?? "", false);
			inputs[0].TextChanged += (_, _) => Show();
			Show();
		}
		if (maker.Extra is { } extra)
		{
			// a button beside the first field
			var button = new Button { Text = extra.Label, AutoSize = true };
			tips.SetToolTip(button, extra.Tip);
			var first = inputs[0];
			grid.Controls.Remove(first);
			var pair = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
			pair.Controls.AddRange(new Control[] { first, button });
			if (maker.Maps)
			{
				// owner 2026-12-15: open a map to find the place, copy its link, paste it here
				var maps = new Button { Text = "&Map ▾", AutoSize = true };
				tips.SetToolTip(maps, "Open a map in the browser (at the place typed, if any) to find the place;"
					+ " copy its link or its latitude and longitude, then paste it here");
				var menu = new ContextMenuStrip();
				foreach (var site in QrMaps.Sites)
				{
					menu.Items.Add(site.Name, null, (_, _) =>
						System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(QrMaps.Open(site, first.Text))
						{
							UseShellExecute = true,
						}));
				}
				maps.Click += (_, _) => menu.Show(maps, new Point(0, maps.Height));
				pair.Controls.Add(maps);
			}
			grid.Controls.Add(pair, 1, 0);
			button.Click += async (_, _) =>
			{
				button.Enabled = false;
				Say("Looking up...", false);
				try
				{
					Say(await extra.Run(first.Text.Trim()), false);
				}
				catch (QrFieldException wrong)
				{
					Say(wrong.Message, true);
				}
				catch (Exception failed) when (failed is HttpRequestException or TaskCanceledException or UriFormatException)
				{
					Say("Could not look it up: " + failed.Message, true);
				}
				finally
				{
					button.Enabled = true;
				}
			};
		}
		var ok = new Button { Text = "OK", AutoSize = true, MinimumSize = new Size(80, 0) };
		var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true, MinimumSize = new Size(80, 0) };
		var buttons = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill };
		buttons.Controls.AddRange(new Control[] { cancel, ok });
		grid.Controls.Add(buttons, 0, below + 1);
		grid.SetColumnSpan(buttons, 2);
		form.Controls.Add(grid);
		form.AcceptButton = ok;
		form.CancelButton = cancel;
		// end BLOCK 1

		//==================================================================
		//  BLOCK 2 — OK : the text, or the wrong field named and focused
		//==================================================================
		string? result = null;
		ok.Click += (_, _) =>
		{
			object[] values = inputs.Select(input => input switch
			{
				DateTimePicker picker => (object)picker.Value,
				CheckBox check => check.Checked,
				ComboBox choice => choice.SelectedIndex,
				_ => input.Text,
			}).ToArray();
			if (keep is { Checked: true } && edit != null)
			{
				string note = ((string)values[edit.NoteField]).TrimEnd();
				values[edit.NoteField] = note.Length > 0 ? note + "\n" + edit.Extra : edit.Extra;
			}
			try
			{
				result = maker.Make(values);
				for (int i = 0; i < inputs.Length; i++)
				{
					if (inputs[i] is ComboBox choice)
					{
						Picked[maker.Title + i] = choice.SelectedIndex;
					}
				}
				form.DialogResult = DialogResult.OK;
			}
			catch (QrFieldException wrong)
			{
				Say(wrong.Message, true);
				inputs[Math.Clamp(wrong.Field, 0, inputs.Length - 1)].Focus();
			}
		};
		// end BLOCK 2
		form.ShowDialog(owner);
		return result;
	}
}
