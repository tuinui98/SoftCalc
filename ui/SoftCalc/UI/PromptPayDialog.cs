// PromptPayDialog.cs - A PromptPay code to be paid (owner 2026-12-08, QR window round 3)
//
// The PromptPay ID (phone, national or tax ID, e-wallet) and an amount,
// taken from the result shown when it is a number; blank lets the payer
// type it. OK gives the code's text (Logic/PromptPay.cs). The ID is kept
// only while SoftCalc runs, never saved.

using System.Globalization;
using SoftCalc.Logic;

namespace SoftCalc.UI;

internal static class PromptPayDialog
{
	private static string _lastId = "";    // this run only

	/// <summary>The code's text, or null when cancelled. amount: a number to start with, or null; edit: the
	/// fields from a code's text (Edit).</summary>
	public static string? Ask(IWin32Window? owner, decimal? amount, QrEdit? edit = null)
	{
		using var form = new Form
		{
			Text = "PromptPay QR Code", FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false,
			ShowInTaskbar = false, StartPosition = FormStartPosition.CenterParent, AutoSize = true,
			AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(10),
		};
		var grid = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Dock = DockStyle.Fill };
		var id = new TextBox { Width = 220, Text = _lastId };
		var money = new TextBox { Width = 220, Text = amount is { } a ? a.ToString("0.00", CultureInfo.InvariantCulture) : "" };
		var note = new Label
		{
			Text = "A code to receive money: the payer scans it in a bank app.\nAmount blank: the payer types it.",
			AutoSize = true, ForeColor = SystemColors.GrayText,
		};
		var error = new Label { AutoSize = true, ForeColor = Theme.Error, MaximumSize = new Size(320, 0) };
		grid.Controls.Add(new Label { Text = "Prompt&Pay ID:", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
		grid.Controls.Add(id, 1, 0);
		grid.Controls.Add(new Label { Text = "Phone, national or tax ID, or e-wallet ID", AutoSize = true, ForeColor = SystemColors.GrayText }, 1, 1);
		grid.Controls.Add(new Label { Text = "&Amount (baht):", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 2);
		grid.Controls.Add(money, 1, 2);
		grid.Controls.Add(note, 1, 3);
		grid.Controls.Add(error, 1, 4);
		var ok = new Button { Text = "OK", AutoSize = true, MinimumSize = new Size(80, 0) };
		var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true, MinimumSize = new Size(80, 0) };
		var buttons = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill };
		buttons.Controls.AddRange(new Control[] { cancel, ok });
		if (edit is { KeptOut.Length: > 0 })
		{
			grid.Controls.Add(new Label
			{
				Text = "Not in the form, left out when the code is made: " + string.Join("; ", edit.KeptOut), AutoSize = true,
				MaximumSize = new Size(320, 0), ForeColor = SystemColors.GrayText,
			}, 1, 5);
		}
		if (edit != null)
		{
			id.Text = (string)edit.Values[0];
			money.Text = (string)edit.Values[1];
		}
		grid.Controls.Add(buttons, 0, 6);
		grid.SetColumnSpan(buttons, 2);
		form.Controls.Add(grid);
		form.AcceptButton = ok;
		form.CancelButton = cancel;
		string? result = null;
		ok.Click += (_, _) =>
		{
			decimal? baht = null;
			string typed = money.Text.Trim();
			if (typed.Length > 0)
			{
				if (!decimal.TryParse(typed, NumberStyles.AllowDecimalPoint | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out decimal value))
				{
					error.Text = "The amount is a number, such as 150 or 1,234.50";
					money.Focus();
					return;
				}
				baht = value;
			}
			var (text, problem) = PromptPay.Make(id.Text.Trim(), baht);
			if (problem != null)
			{
				error.Text = problem;
				(problem.StartsWith("A PromptPay ID", StringComparison.Ordinal) ? id : money).Focus();
				return;
			}
			_lastId = id.Text.Trim();
			result = text;
			form.DialogResult = DialogResult.OK;
		};
		form.Shown += (_, _) => (id.Text.Length == 0 ? id : money).Focus();
		form.ShowDialog(owner);
		return result;
	}
}
