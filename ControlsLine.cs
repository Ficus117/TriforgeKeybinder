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

    public static void Put(Action open, bool turbo, Action<string> log)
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
            Is("Help", "What each key, mouse button and controller button does, one action at a time, saving and quitting, the turbo and your mods' too. Shows which ones clash.");
            Is("Choices", new[] { "Open" });
            Is("Get", (Func<int>)(() => 0));
            Is("Set", (Action<int>)(_ => { }));
            Is("Run", open);

            var key = type.GetField("Key", Any);
            for (int i = all.Count - 1; i >= 0; i--)    // Triforge's own, and this one when loaded again
                if (key.GetValue(all[i]) as string is Key or "Buttons") all.RemoveAt(i);
            all.Add(line);
            if (turbo) TurboLines(all, type);
            Group(settings, log);
        }
        catch (Exception ex) { log("No line in Options > Controls on this version of Triforge (the Mods tab still has it): " + ex.Message); }
    }

    // The turbo's key is in the table: Triforge's line to turn it off goes, and Turbo speed no longer waits for it.
    private static void TurboLines(System.Collections.IList all, Type type)
    {
        var key = type.GetField("Key", Any);
        for (int i = all.Count - 1; i >= 0; i--)
        {
            string k = key.GetValue(all[i]) as string;
            if (k == "TurboSpeed")
            {
                foreach (string f in new[] { "Applies", "Needs" }) type.GetField(f, Any)?.SetValue(all[i], null);
                type.GetField("IsDependent", Any)?.SetValue(all[i], false);
                type.GetField("Help", Any)?.SetValue(all[i], "How much faster the game runs with the turbo, two, four or eight times the normal speed. Its keys and buttons are in Keybinds. The sound plays faster too, like a fast forward.");
            }
            else if (k == "TurboKey") all.RemoveAt(i);
        }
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
