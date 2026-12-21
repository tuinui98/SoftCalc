// QrWindow.Saved.cs - The Saved tab of the QR window: codes kept in SoftCalc (owner 2026-12-15, round 8)
//
// A list of the kept codes (a small picture, the name, what it holds,
// when changed) with a search box. Save as new keeps the code shown with
// its level, version, mask and whole style; Update writes the one opened
// over; double-click (or Enter, or Open) shows one again to change, print
// or save as a picture. Rename, Duplicate, Delete (asked first; it cannot
// be undone). A Wi-Fi password or a PromptPay ID is kept in the file as
// typed: asked first (owner 2026-12-15). Persistence/QrStore.cs.
// Export... and Import... (owner 2026-12-21): one file of every kept code,
// its pictures in it, that the web and the APK import too, and theirs here.

using SoftCalc.Logic;
using SoftCalc.Persistence;

namespace SoftCalc.UI;

internal sealed partial class QrWindow
{
	/// <summary>The kept codes: set by the main window (one a process).</summary>
	public static QrStore? Store { get; set; }

	private const int ThumbSize = 40;
	private readonly TabPage _savedTab = new("Saved");
	private readonly ListView _saved = new()
	{
		Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HideSelection = false, MultiSelect = false,
		HeaderStyle = ColumnHeaderStyle.Nonclickable,
	};
	private readonly ImageList _thumbs = new() { ImageSize = new Size(ThumbSize, ThumbSize), ColorDepth = ColorDepth.Depth24Bit };
	private readonly TextBox _search = new() { Dock = DockStyle.Top, PlaceholderText = "Search names and texts" };
	private readonly Button _update = new() { Text = "&Update", AutoSize = true, Enabled = false };
	private QrSaved? _opened;    // the kept code shown, for Update

	private Control SavedColumn()
	{
		var tips = new ToolTip();
		//==================================================================
		//  BLOCK 1 — The list, search and buttons
		//==================================================================
		_saved.SmallImageList = _thumbs;
		_saved.Columns.Add("Name", 150);
		_saved.Columns.Add("Holds", 70);
		_saved.Columns.Add("Changed", 80);
		var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, WrapContents = true, Padding = new Padding(2) };
		var saveNew = new Button { Text = "Save as &new...", AutoSize = true };
		var open = new Button { Text = "&Open", AutoSize = true };
		var rename = new Button { Text = "Re&name...", AutoSize = true };
		var duplicate = new Button { Text = "D&uplicate", AutoSize = true };
		var delete = new Button { Text = "&Delete...", AutoSize = true };
		var export = new Button { Text = "E&xport...", AutoSize = true };
		var import = new Button { Text = "&Import...", AutoSize = true };
		var several = new Button { Text = "&Print several...", AutoSize = true };
		buttons.Controls.AddRange(new Control[] { saveNew, _update, open, rename, duplicate, delete, export, import, several });
		tips.SetToolTip(several, "Kept codes on one sheet: copies of each, each with its own style, the code the same size");
		tips.SetToolTip(export, "Every kept code in one file, its pictures in it, for SoftCalc on the web or another PC"
			+ " (a Wi-Fi password or PromptPay ID in it as typed)");
		tips.SetToolTip(import, "Codes from an exported file (the web's too); one already here is left as it is");
		tips.SetToolTip(saveNew, "Keep the code shown, with its level, version, mask and style");
		tips.SetToolTip(_update, "Write the code shown over the kept one it was opened from");
		tips.SetToolTip(open, "Show the kept code again (double-click or Enter does too)");
		tips.SetToolTip(delete, "Take the kept code out of the list; it cannot be undone");
		// end BLOCK 1

		//==================================================================
		//  BLOCK 2 — Events
		//==================================================================
		_search.TextChanged += (_, _) => FillSaved();
		saveNew.Click += (_, _) => SaveNew();
		_update.Click += (_, _) => UpdateSaved();
		open.Click += (_, _) => OpenSaved(Selected());
		_saved.DoubleClick += (_, _) => OpenSaved(Selected());
		_saved.KeyDown += (_, e) =>
		{
			if (e.KeyCode == Keys.Enter)
			{
				OpenSaved(Selected());
				e.Handled = true;
			}
			else if (e.KeyCode == Keys.Delete)
			{
				DeleteSaved(Selected());
				e.Handled = true;
			}
		};
		rename.Click += (_, _) =>
		{
			if (Selected() is { } saved && Store != null && AskName("Rename", saved.Name) is { } name)
			{
				Store.Rename(saved, name);
				FillSaved();
			}
		};
		duplicate.Click += (_, _) =>
		{
			if (Selected() is { } saved && Store != null)
			{
				var copy = Store.Duplicate(saved, saved.Name + " (copy)");
				FillSaved(copy.Id);
			}
		};
		delete.Click += (_, _) => DeleteSaved(Selected());
		export.Click += (_, _) => ExportSaved();
		import.Click += (_, _) => ImportSaved();
		several.Click += (_, _) => PrintSeveral();
		_tabs.SelectedIndexChanged += (_, _) =>
		{
			if (_tabs.SelectedTab == _savedTab)
			{
				FillSaved(_opened?.Id);
			}
		};
		if (Store != null)
		{
			Store.Live = () => _prefs.Style;
		}
		// end BLOCK 2
		var panel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(2) };
		panel.Controls.Add(_saved);
		panel.Controls.Add(_search);
		panel.Controls.Add(buttons);
		if (Store == null)
		{
			panel.Enabled = false;
		}
		return panel;
	}

	private QrSaved? Selected() =>
		_saved.SelectedItems.Count == 1 && _saved.SelectedItems[0].Tag is string id ? Store?.Find(id) : null;

	// The list, those the search finds; select one by its id
	private void FillSaved(string? select = null)
	{
		if (Store == null)
		{
			return;
		}
		string search = _search.Text.Trim();
		_saved.BeginUpdate();
		_saved.Items.Clear();
		foreach (Image old in _thumbs.Images)
		{
			old.Dispose();
		}
		_thumbs.Images.Clear();
		foreach (var saved in Store.File.Codes)
		{
			if (search.Length > 0 && !saved.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase)
				&& !saved.Text.Contains(search, StringComparison.CurrentCultureIgnoreCase))
			{
				continue;
			}
			_thumbs.Images.Add(Thumb(saved));
			string holds = QrReader.Kind(saved.Text).Label;
			var item = new ListViewItem(new[] { saved.Name, holds, saved.Modified.ToLocalTime().ToString("yyyy-MM-dd HH:mm") })
			{
				Tag = saved.Id, ImageIndex = _thumbs.Images.Count - 1, ToolTipText = saved.Text,
			};
			_saved.Items.Add(item);
			if (saved.Id == select)
			{
				item.Selected = true;
				item.EnsureVisible();
			}
		}
		_saved.EndUpdate();
	}

	// A kept code's small picture, with its style
	private static Bitmap Thumb(QrSaved saved)
	{
		var thumb = new Bitmap(ThumbSize, ThumbSize);
		using var g = Graphics.FromImage(thumb);
		g.Clear(Color.White);
		var made = QrCode.Make(saved.Text, QrStore.OptionsOf(saved));
		if (made.Code is { } code)
		{
			var logo = saved.Style.Logo.Length > 0 ? QrImages.Get(saved.Style.Logo) : null;
			using var picture = QrArt.Picture(code, saved.Style, logo, null, 2);
			g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
			double ratio = Math.Min(ThumbSize / (double)picture.Width, ThumbSize / (double)picture.Height);
			int w = (int)(picture.Width * ratio), h = (int)(picture.Height * ratio);
			g.DrawImage(picture, (ThumbSize - w) / 2, (ThumbSize - h) / 2, w, h);
		}
		return thumb;
	}

	private void SaveNew()
	{
		if (Store == null || _drawn is not { Length: > 0 } text || _view.Code == null)
		{
			_info.Text = "No code to keep";
			return;
		}
		if (!SecretsOk(text))
		{
			return;
		}
		string suggested = _view.Caption?.Bottom ?? _view.Caption?.Top ?? (_kind != null ? Capital(_kind.Label) : "QR code");
		if (AskName("Save as new", suggested.ReplaceLineEndings(" ")) is not { } name)
		{
			return;
		}
		_opened = Store.Add(name, text, Options(), _prefs.Style);
		_update.Enabled = true;
		FillSaved(_opened.Id);
		_info.Text = $"Kept as \"{name}\"";
	}

	private void UpdateSaved()
	{
		if (Store == null || _opened == null || Store.Find(_opened.Id) == null || _drawn is not { Length: > 0 } text)
		{
			return;
		}
		if (text != _opened.Text && !SecretsOk(text))
		{
			return;
		}
		Store.Update(_opened, text, Options(), _prefs.Style);
		FillSaved(_opened.Id);
		_info.Text = $"\"{_opened.Name}\" updated";
	}

	private void OpenSaved(QrSaved? saved)
	{
		if (saved == null)
		{
			return;
		}
		_prefs.Style = saved.Style.Copy();
		LoadLogo();
		ShowStyle();
		_level.SelectedIndex = saved.Level switch { 'L' => 1, 'M' => 2, 'Q' => 3, 'H' => 4, _ => 0 };
		// round B: a barcode's type, kind, height and shape
		var kind = Barcode.Kind(saved.Format ?? "");
		if (kind != null)
		{
			if (kind.Is2D)
			{
				_prefs.Kind2D = kind.Format;
			}
			else
			{
				_prefs.Kind1D = kind.Format;
			}
			_prefs.BarHeight = saved.BarHeight ?? _prefs.BarHeight;
			_prefs.RowHeight = saved.RowHeight ?? _prefs.RowHeight;
			_prefs.Rectangle = saved.Rectangle;
		}
		_showing = true;
		(kind == null ? _isQr : kind.Is2D ? _is2D : _is1D).Checked = true;
		_shape.SelectedIndex = _prefs.Rectangle ? 1 : 0;
		_showing = false;
		_prefs.Group = kind == null ? "qr" : kind.Is2D ? "2d" : "1d";
		ShowType();
		ShowText(saved.Text);
		_version.SelectedIndex = saved.Version ?? 0;
		_mask.SelectedIndex = saved.Mask is { } mask ? mask + 1 : 0;
		_opened = saved;
		_update.Enabled = true;
		_info.Text = $"\"{saved.Name}\" opened. " + _info.Text;
	}

	// Print several... (owner 2026-12-21): every kept code in the list's order, one copy each to start with
	private void PrintSeveral()
	{
		if (Store == null || Store.File.Codes.Count == 0)
		{
			_info.Text = "No kept codes to print";
			return;
		}
		var sources = Store.File.Codes.Select(saved =>
		{
			var options = QrStore.OptionsOf(saved);
			var code = QrCode.Make(saved.Text, options).Code;
			var logo = saved.Style.Logo.Length > 0 ? QrImages.Get(saved.Style.Logo) : null;
			var caption = WordsOf(saved.Style, saved.Text, KindOf(saved.Text, code), code);
			return new QrPrintSource(saved.Name, saved.Text, options, saved.Style.Copy(), logo, caption);
		}).ToList();
		using var dialog = new QrPrintDialog(sources, true, _prefs);
		dialog.ShowDialog(this);
	}

	private void DeleteSaved(QrSaved? saved)
	{
		if (saved == null || Store == null)
		{
			return;
		}
		if (MessageBox.Show(this, $"Delete \"{saved.Name}\"? It cannot be undone.", "QR Code", MessageBoxButtons.YesNo,
			MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
		{
			return;
		}
		Store.Delete(saved);
		if (_opened?.Id == saved.Id)
		{
			_opened = null;
			_update.Enabled = false;
		}
		FillSaved();
	}

	private void ExportSaved()
	{
		if (Store == null || Store.File.Codes.Count == 0)
		{
			_info.Text = "No kept codes to export";
			return;
		}
		using var dialog = new SaveFileDialog
		{
			Filter = "SoftCalc QR codes (*.json)|*.json", FileName = $"SoftCalc-qr-codes-{DateTime.Now:yyyy-MM-dd}.json",
		};
		if (dialog.ShowDialog(this) != DialogResult.OK)
		{
			return;
		}
		try
		{
			System.IO.File.WriteAllText(dialog.FileName, Store.ExportText());
			int count = Store.File.Codes.Count;
			_info.Text = $"Exported {count} code{(count == 1 ? "" : "s")} to {System.IO.Path.GetFileName(dialog.FileName)}";
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
			_info.Text = "Not exported: " + ex.Message;
		}
	}

	private void ImportSaved()
	{
		if (Store == null)
		{
			return;
		}
		using var dialog = new OpenFileDialog { Filter = "SoftCalc QR codes (*.json)|*.json|All files (*.*)|*.*" };
		if (dialog.ShowDialog(this) != DialogResult.OK)
		{
			return;
		}
		string name = System.IO.Path.GetFileName(dialog.FileName);
		try
		{
			var (added, skipped, error) = Store.Import(System.IO.File.ReadAllText(dialog.FileName));
			_info.Text = error != null ? $"{name}: {error}"
				: $"Imported {added} code{(added == 1 ? "" : "s")} from {name}"
					+ (skipped > 0 ? $"; {skipped} already here left as they are" : "");
			FillSaved();
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
			_info.Text = $"{name}: " + ex.Message;
		}
	}

	// A Wi-Fi password or a PromptPay ID is kept as typed: asked first
	private bool SecretsOk(string text)
	{
		var kind = QrReader.Kind(text);
		string? what = kind.Kind switch
		{
			QrKind.Wifi when kind.Password != null => "the Wi-Fi password",
			QrKind.Payment => "the PromptPay ID",
			_ => null,
		};
		return what == null || MessageBox.Show(this,
			$"This code holds {what}. It is kept in SoftCalc's data folder as it is, not hidden: anyone who can read"
			+ " the folder can read it. Keep it?", "QR Code", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
			MessageBoxDefaultButton.Button2) == DialogResult.Yes;
	}

	private string? AskName(string title, string name)
	{
		using var form = new Form
		{
			Text = title, FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false,
			ShowInTaskbar = false, StartPosition = FormStartPosition.CenterParent, AutoSize = true,
			AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(10),
		};
		var box = new TextBox { Text = name.Length > 80 ? name[..80] : name, Width = 300 };
		var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, AutoSize = true, MinimumSize = new Size(80, 0) };
		var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true, MinimumSize = new Size(80, 0) };
		var layout = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, Dock = DockStyle.Fill };
		var row = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Width = 300 };
		row.Controls.AddRange(new Control[] { cancel, ok });
		layout.Controls.AddRange(new Control[] { new Label { Text = "&Name:", AutoSize = true }, box, row });
		form.Controls.Add(layout);
		form.AcceptButton = ok;
		form.CancelButton = cancel;
		return form.ShowDialog(this) == DialogResult.OK && box.Text.Trim().Length > 0 ? box.Text.Trim() : null;
	}
}
