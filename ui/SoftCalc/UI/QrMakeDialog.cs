// QrMakeDialog.cs - A form for a code phones act on (owner 2026-12-15, QR window round 7)
//
// One small form for each kind in the QR Code window's Input: a link,
// and under Make: a phone number, a text message, an e-mail, a contact,
// an event and a place. The fields are given by the kind; OK asks
// Logic/QrPayload.cs for the text, and a wrong field is named below the
// fields and focused. Nothing is kept between openings.

using SoftCalc.Logic;

namespace SoftCalc.UI;

internal enum FieldKind
{
	Text,
	Lines,
	When,
	Check,
}

/// <summary>A field of a form: its label, kind and tip.</summary>
internal sealed record QrField(string Label, FieldKind Kind = FieldKind.Text, string Tip = "");

/// <summary>A kind of code: its menu text, the form's title and fields, and how the fields' values make the text.</summary>
internal sealed record QrMaker(string Menu, string Title, QrField[] Fields, Func<object[], string> Make);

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
			new[] { new QrField("&Number:"), new QrField("&Message:", FieldKind.Lines) },
			v => QrPayload.Sms((string)v[0], (string)v[1])),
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
			},
			v => QrPayload.Event((string)v[0], (DateTime)v[1], (DateTime)v[2], (bool)v[3], (string)v[4], (string)v[5])),
		new("P&lace (map)...", "Place QR Code",
			new[] { new QrField("&Latitude, longitude:", Tip: "As a map copies it, e.g. 13.7563, 100.5018") },
			v => QrPayload.Place((string)v[0])),
	};

	/// <summary>The code's text, or null when cancelled.</summary>
	public static string? Ask(IWin32Window? owner, QrMaker maker)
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
		var error = new Label { AutoSize = true, ForeColor = Theme.Error, MaximumSize = new Size(320, 0) };
		grid.Controls.Add(error, 1, inputs.Length);
		var ok = new Button { Text = "OK", AutoSize = true, MinimumSize = new Size(80, 0) };
		var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true, MinimumSize = new Size(80, 0) };
		var buttons = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill };
		buttons.Controls.AddRange(new Control[] { cancel, ok });
		grid.Controls.Add(buttons, 0, inputs.Length + 1);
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
				_ => input.Text,
			}).ToArray();
			try
			{
				result = maker.Make(values);
				form.DialogResult = DialogResult.OK;
			}
			catch (QrFieldException wrong)
			{
				error.Text = wrong.Message;
				inputs[Math.Clamp(wrong.Field, 0, inputs.Length - 1)].Focus();
			}
		};
		// end BLOCK 2
		form.ShowDialog(owner);
		return result;
	}
}
