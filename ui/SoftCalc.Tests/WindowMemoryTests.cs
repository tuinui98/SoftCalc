// WindowMemoryTests.cs - Windows open where and as big as they were left (owner 2026-11-29)

using SoftCalc.Persistence;
using SoftCalc.UI;

namespace SoftCalc.Tests;

public class WindowMemoryTests
{
	[Fact]
	public void AWindowKeepsItsSizeAndPlace()
	{
		var places = new Dictionary<string, WindowPlacement>();
		WindowMemory.Use(places);
		var area = Screen.PrimaryScreen!.WorkingArea;
		var wanted = new Rectangle(area.Left + 40, area.Top + 30, 520, 410);
		using (var first = new Form { StartPosition = FormStartPosition.Manual })
		{
			WindowMemory.Remember(first, "test");
			first.Bounds = wanted;
			first.Show();
			first.Close();
		}
		Assert.Equal((wanted.X, wanted.Y, 520, 410), (places["test"].X, places["test"].Y, places["test"].Width, places["test"].Height));
		using var again = new Form { Size = new Size(300, 300) };
		WindowMemory.Remember(again, "test");
		Assert.Equal((FormStartPosition.Manual, wanted), (again.StartPosition, again.Bounds));
	}

	[Fact]
	public void OpenWindowsAreKeptWhenTheMainWindowCloses()
	{
		var places = new Dictionary<string, WindowPlacement>();
		WindowMemory.Use(places);
		using var open = new Form { StartPosition = FormStartPosition.Manual, Bounds = new Rectangle(50, 60, 400, 300) };
		WindowMemory.Remember(open, "open");
		open.Show();
		WindowMemory.KeepOpen();
		Assert.Equal((400, 300), (places["open"].Width, places["open"].Height));
		open.Close();
	}

	[Fact]
	public void BadPlacesAreDropped()
	{
		string dir = Path.Combine(Path.GetTempPath(), "softcalc-windows-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(dir);
		try
		{
			string path = Path.Combine(dir, "settings.json");
			File.WriteAllText(path, """{"windows": {"timers": {"x": 10, "y": 10, "width": 500, "height": 400}, "help": {"x": 1, "y": 1, "width": 0, "height": 0}}}""");
			var (loaded, _) = SettingsStore.Load(path);
			Assert.Equal(new[] { "timers" }, loaded.Windows.Keys);
		}
		finally
		{
			Directory.Delete(dir, true);
		}
	}
}
