// WindowMemory.cs - Size and place of the other windows, kept in settings.json
//
// Owner 2026-11-29: every window that can be resized opens where and as
// big as it was left. The main window, Graph, Random and Crypto keep
// theirs in their own settings; the rest share AppSettings.Windows, by a
// name each. A window takes its place when Remember is called (at the end
// of its constructor, after its first size) and gives it back when it
// closes, or when the main window closes while it is still open.

using SoftCalc.Persistence;

namespace SoftCalc.UI;

internal static class WindowMemory
{
	private static Dictionary<string, WindowPlacement> _places = new();
	private static readonly Dictionary<Form, string> _open = new();

	/// <summary>The settings' dictionary (the main window, once its settings are read).</summary>
	public static void Use(Dictionary<string, WindowPlacement> places)
	{
		_places = places;
	}

	public static void Remember(Form form, string name)
	{
		if (_places.TryGetValue(name, out var place) && place.HasPosition)
		{
			form.StartPosition = FormStartPosition.Manual;
			form.Bounds = WindowPlacement.FitOnScreen(new Rectangle(place.X, place.Y, place.Width, place.Height),
				Screen.AllScreens.Select(screen => screen.WorkingArea).ToList());
			if (place.Maximized)
			{
				form.WindowState = FormWindowState.Maximized;
			}
		}
		_open[form] = name;
		form.FormClosing += (_, _) => Keep(form, name);
		form.FormClosed += (_, _) => _open.Remove(form);
	}

	/// <summary>The open ones' places, for the settings written when the main window closes.</summary>
	public static void KeepOpen()
	{
		foreach (var (form, name) in _open.ToList())
		{
			if (!form.IsDisposed)
			{
				Keep(form, name);
			}
		}
	}

	private static void Keep(Form form, string name)
	{
		if (form.WindowState == FormWindowState.Minimized && !form.Visible)
		{
			return;
		}
		var bounds = form.WindowState == FormWindowState.Normal ? form.Bounds : form.RestoreBounds;
		_places[name] = new WindowPlacement
		{
			X = bounds.X, Y = bounds.Y, Width = bounds.Width, Height = bounds.Height,
			Maximized = form.WindowState == FormWindowState.Maximized,
		};
	}
}
