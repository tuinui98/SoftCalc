// VariablesPanel.cs - Variables list: Constants and user variables (SPEC 2, 4)
//
// Edit and Delete apply to user variables only; constants are listed for
// reference at the current precision. Double-click edits. In dark mode
// the native group headers are dark blue on grey and unreadable, so the
// sections get plain bold heading rows instead (owner 2026-11-07).

using SoftCalc.Engine;

namespace SoftCalc.UI;

internal sealed class VariablesPanel : Panel
{
	private readonly DefinitionCommands _commands;
	private readonly ListView _list = new()
	{
		Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false,
		ShowGroups = !Theme.IsDark, HeaderStyle = ColumnHeaderStyle.Nonclickable, HideSelection = false,
		ShowItemToolTips = true,    // a matrix variable shows its table (matrix round 2 D)
	};
	private readonly ListViewGroup _constants = new("Constants");
	private readonly ListViewGroup _user = new("User Defined");
	private readonly ToolStripButton _edit = new("Edit");
	private readonly ToolStripButton _delete = new("Delete");
	private readonly ToolStrip _toolbar = new() { GripStyle = ToolStripGripStyle.Hidden, Dock = DockStyle.Top };

	public VariablesPanel(DefinitionCommands commands)
	{
		_commands = commands;
		// a constant or variable as a line that defines it (owner 2026-12-03)
		_list.ContextMenuStrip = new ContextMenuStrip();
		_list.ContextMenuStrip.Items.Add(QrWindow.MenuItem(() => _list.SelectedItems.Count > 0 && _list.SelectedItems[0].SubItems.Count > 1
			? $"{_list.SelectedItems[0].SubItems[0].Text}={_list.SelectedItems[0].SubItems[1].Text}" : null));
		// the name, written for another program with what it uses (owner 2026-12-08)
		_list.ContextMenuStrip.Items.AddRange(QrWindow.FormItems(() => _list.SelectedItems.Count > 0 && _list.SelectedItems[0].Group != null
			? _list.SelectedItems[0].SubItems[0].Text : null));
		_list.Columns.Add("Name", 90);
		_list.Columns.Add("Definition", 400);
		_list.Groups.Add(_constants);
		_list.Groups.Add(_user);

		var toolbar = _toolbar;
		toolbar.Items.Add(new ToolStripButton("Add", null, async (_, _) => await _commands.AddVariableAsync()));
		_edit.Click += async (_, _) => await EditSelectedAsync();
		_delete.Click += async (_, _) =>
		{
			if (SelectedUser() is { } variable)
			{
				await _commands.DeleteAsync(variable.Name);
			}
		};
		toolbar.Items.Add(_edit);
		toolbar.Items.Add(_delete);
		_list.SelectedIndexChanged += (_, _) => UpdateButtons();
		// Definition fills the rest of the width, so no horizontal scroll bar
		_list.Resize += (_, _) => _list.Columns[1].Width = Math.Max(60, _list.ClientSize.Width - _list.Columns[0].Width);
		_list.DoubleClick += async (_, _) => await EditSelectedAsync();

		Controls.Add(_list);
		Controls.Add(toolbar);
		UpdateButtons();
	}

	// The smallest size that still shows the buttons and one row (owner 2026-11-20): with groups the
	// first group's heading comes before it, in dark mode a heading row
	public int ToolbarWidth => _toolbar.GetPreferredSize(Size.Empty).Width;

	public int LeastHeight
	{
		get
		{
			int row = _list.ShowGroups ? 0 : 1;
			int rows;
			if (_list.IsHandleCreated && _list.Items.Count > row)
			{
				rows = _list.GetItemRect(row).Bottom;
			}
			else
			{
				rows = _list.Font.Height + 8 + 2 * (_list.Font.Height + 6);    // header, heading, one row
			}
			return _toolbar.Height + rows + 6;
		}
	}

	public void UpdateValues(EngineState state)
	{
		_list.BeginUpdate();
		_list.Items.Clear();
		AddHeading(_constants.Header, state.Constants.Count);
		foreach (var constant in state.Constants)
		{
			_list.Items.Add(new ListViewItem(new[] { constant.Name, constant.Value }, _constants));
		}
		AddHeading(_user.Header, state.Variables.Count);
		foreach (var variable in state.Variables)
		{
			_list.Items.Add(new ListViewItem(new[] { variable.Name, variable.Value }, _user)
			{
				Tag = variable,
				ToolTipText = Logic.MatrixTable.Parse(variable.Value)?.Preview() ?? "",
			});
		}
		_list.EndUpdate();
		UpdateButtons();
	}

	// Dark mode only: a section heading row (no Tag, so Edit and Delete ignore it)
	private void AddHeading(string text, int count)
	{
		if (_list.ShowGroups || count == 0)
		{
			return;
		}
		_list.Items.Add(new ListViewItem(text) { Font = new Font(_list.Font, FontStyle.Bold), ForeColor = SystemColors.ControlText });
	}

	private async Task EditSelectedAsync()
	{
		if (SelectedUser() is { } variable)
		{
			await _commands.EditVariableAsync(variable);
		}
	}

	private void UpdateButtons()
	{
		_edit.Enabled = _delete.Enabled = SelectedUser() != null;
	}

	private NamedValue? SelectedUser()
	{
		return _list.SelectedItems.Count == 1 ? _list.SelectedItems[0].Tag as NamedValue : null;
	}
}
