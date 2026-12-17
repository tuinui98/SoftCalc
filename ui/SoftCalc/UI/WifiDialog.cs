// WifiDialog.cs - A Wi-Fi network for a QR code (owner 2026-12-08, QR window round 1)
//
// Name, password, security and hidden; OK gives the WIFI: text
// (Logic/QrPayload.cs) for the QR Code window. Nothing is kept: the
// password is not saved anywhere, and the text does not go to History.

using SoftCalc.Logic;

namespace SoftCalc.UI;

internal static class WifiDialog
{
	/// <summary>The WIFI: text, or null when cancelled. edit: the fields from a code's text (Edit).</summary>
	public static string? Ask(IWin32Window? owner, QrEdit? edit = null)
	{
		using var form = new Form
		{
			Text = "Wi-Fi QR Code", FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false,
			ShowInTaskbar = false, StartPosition = FormStartPosition.CenterParent, AutoSize = true,
			AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(10),
		};
		var grid = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Dock = DockStyle.Fill };
		var name = new TextBox { Width = 220 };
		var password = new TextBox { Width = 220, UseSystemPasswordChar = true };
		var show = new CheckBox { Text = "S&how password", AutoSize = true };
		var security = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220 };
		security.Items.AddRange(new object[] { "WPA / WPA2 / WPA3", "WEP", "None (open network)" });
		security.SelectedIndex = 0;
		var hidden = new CheckBox { Text = "Hi&dden network (its name is not broadcast)", AutoSize = true };
		var error = new Label { AutoSize = true, ForeColor = Theme.Error };
		grid.Controls.Add(new Label { Text = "&Network name:", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
		grid.Controls.Add(name, 1, 0);
		grid.Controls.Add(new Label { Text = "&Password:", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 1);
		grid.Controls.Add(password, 1, 1);
		grid.Controls.Add(show, 1, 2);
		grid.Controls.Add(new Label { Text = "&Security:", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 3);
		grid.Controls.Add(security, 1, 3);
		grid.Controls.Add(hidden, 1, 4);
		grid.Controls.Add(error, 1, 5);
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
			}, 1, 6);
		}
		grid.Controls.Add(buttons, 0, 7);
		grid.SetColumnSpan(buttons, 2);
		form.Controls.Add(grid);
		form.AcceptButton = ok;
		form.CancelButton = cancel;
		show.CheckedChanged += (_, _) => password.UseSystemPasswordChar = !show.Checked;
		security.SelectedIndexChanged += (_, _) => password.Enabled = show.Enabled = security.SelectedIndex != 2;
		if (edit != null)
		{
			name.Text = (string)edit.Values[0];
			password.Text = (string)edit.Values[1];
			security.SelectedIndex = (int)edit.Values[2];
			hidden.Checked = (bool)edit.Values[3];
		}
		string? result = null;
		ok.Click += (_, _) =>
		{
			var kind = (WifiSecurity)security.SelectedIndex;
			if (name.Text.Length == 0)
			{
				error.Text = "Type the network's name";
				name.Focus();
				return;
			}
			if (kind != WifiSecurity.None && password.Text.Length == 0)
			{
				error.Text = "Type the password, or pick None";
				password.Focus();
				return;
			}
			result = QrPayload.Wifi(name.Text, password.Text, kind, hidden.Checked);
			form.DialogResult = DialogResult.OK;
		};
		form.ShowDialog(owner);
		return result;
	}
}
