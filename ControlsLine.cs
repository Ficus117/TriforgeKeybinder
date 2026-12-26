using System.Reflection;
using Triforge.Api;

namespace KeybindManager;

/// <summary>
/// The line of Options > Controls that opens the manager, in place of Triforge's "Change buttons". Triforge gives mods no way
/// to do it: its list is reached by name. On a version where that fails, the manager stays in the Mods tab only.
/// </summary>
internal static class ControlsLine
{
    private const string Tab = "CONTROLS", Key = "KeybindManager";
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;

    public static void Put(Action open, Action<string> log)
    {
        try
        {
            var settings = typeof(Triforge.Presentation.Ui.UiScreen).Assembly.GetType("Triforge.Presentation.Settings.GameSettings", true);
            var all = (System.Collections.IList)settings.GetField("All", Any).GetValue(null);
            var type = all.GetType().GetGenericArguments()[0];
            object line = Activator.CreateInstance(type, true);
            void Is(string field, object value) => (type.GetField(field, Any) ?? throw new MissingFieldException(type.Name, field)).SetValue(line, value);
            Is("Tab", Tab);
            Is("Key", Key);
            Is("Label", "Keybinds");
            Is("Help", "What each key, mouse button and controller button does, one action at a time, saving and quitting and your mods' too. Shows which ones clash.");
            Is("Choices", new[] { "Open" });
            Is("Get", (Func<int>)(() => 0));
            Is("Set", (Action<int>)(_ => { }));
            Is("Run", open);

            var key = type.GetField("Key", Any);
            for (int i = all.Count - 1; i >= 0; i--)    // Triforge's own, and this one when loaded again
                if (key.GetValue(all[i]) as string is Key or "Buttons") all.RemoveAt(i);
            all.Add(line);
            Group(settings, log);
        }
        catch (Exception ex) { log("No line in Options > Controls on this version of Triforge (the Mods tab still has it): " + ex.Message); }
    }

    // Under the "Buttons" header. Without it the line is shown all the same, last in the tab.
    private static void Group(Type settings, Action<string> log)
    {
        try
        {
            var groups = (Array)settings.GetField("kGroups", Any).GetValue(null);
            for (int i = 0; i < groups.Length; i++)
                if (groups.GetValue(i) is ValueTuple<string, string, string[]> g && g.Item1 == Tab && g.Item3.Contains("Buttons") && !g.Item3.Contains(Key))
                    groups.SetValue((g.Item1, g.Item2, g.Item3.Append(Key).ToArray()), i);
        }
        catch (Exception ex) { log("The line in Options > Controls is not under Buttons: " + ex.Message); }
    }
}
