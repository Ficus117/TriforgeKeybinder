using System.Reflection;
using Microsoft.Xna.Framework.Input;
using Triforge.Api;

namespace KeybindManager;

/// <summary>
/// The turbo (Options > Controls > Turbo speed) on inputs of the player's: one that speeds the game up while it is held, one
/// that turns it on, then off. Triforge has a single key for it, always the one left of 1, and gives mods no way to it: its
/// own switch (the mod makers' panel has it) is reached by name.
/// </summary>
internal sealed class Turbo(ModSettings own)
{
    public const string Hold = "hold", Toggle = "toggle";
    /// <summary>Triforge's turbo key.</summary>
    public const string Usual = nameof(Keys.OemTilde);

    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
    private static readonly PropertyInfo s_engine = typeof(Microsoft.Xna.Framework.Game).GetProperty("Instance", Any);
    private static readonly FieldInfo s_input = Of("Triforge.TriforgeEngine")?.GetField("_input", Any);
    private static readonly PropertyInfo s_switch = s_input?.FieldType.GetProperty("TurboLatched", Any);
    private static readonly FieldInfo s_config = Of("Triforge.ZeldaGame.Config")?.GetField("Instance", Any), s_usual = s_config?.FieldType.GetField("TurboKey", Any);
    // the key left of 1 by its place: on some keyboards it has no name
    private static readonly Func<bool> s_usualHeld = typeof(Triforge.Presentation.Ui.UiScreen).Assembly.GetType("Triforge.Presentation.Input.TurboKey")?.GetMethod("IsHeld", Any)?.CreateDelegate<Func<bool>>();

    /// <summary>All that is needed was found: without it Triforge keeps its turbo key.</summary>
    public static bool Works => s_engine != null && s_switch is { CanWrite: true } && s_usual?.FieldType == typeof(bool);

    private bool _on, _given, _before = true;

    private static Type Of(string name) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name)).FirstOrDefault(t => t != null);

    private static string At(string way, bool keyboard) => $"turbo.{way}.{(keyboard ? "key" : "pad")}";
    public string Get(string way, bool keyboard) => own.Get(At(way, keyboard), "") ?? "";

    public void Set(string way, bool keyboard, string word)
    {
        own.Set(At(way, keyboard), word);
        if (way != Toggle) return;
        _before = true;    // the press that chose it does not turn it on
        if (Get(Toggle, true) == "" && Get(Toggle, false) == "") _on = false;    // nothing left to turn it off with
    }

    /// <summary>The first time: Triforge's key holds it, unless the player had turned that key off.</summary>
    public void Start()
    {
        if (own.Get("turbo.made", 0) != 0) return;
        own.Set(At(Hold, true), (bool)s_usual.GetValue(s_config.GetValue(null)) ? Usual : "");
        own.Set("turbo.made", 1);
    }

    /// <summary>As Triforge has it at first.</summary>
    public void Defaults()
    {
        foreach (bool keyboard in new[] { true, false })
        {
            Set(Hold, keyboard, keyboard ? Usual : "");
            Set(Toggle, keyboard, "");
        }
    }

    /// <summary>The next frame comes after a screen or a pause: what is held was not pressed for the game.</summary>
    public void Resume() => _before = true;

    /// <summary>Before each frame of the game.</summary>
    public void Step()
    {
        object config = s_config.GetValue(null);
        if ((bool)s_usual.GetValue(config)) s_usual.SetValue(config, false);    // the key is the table's now; the player's options stay as they are

        bool now = Held(Toggle);
        if (now && !_before) _on = !_on;
        _before = now;
        Give(_on || Held(Hold));
    }

    // Only a change is told: the mod makers' panel has the same switch.
    private void Give(bool turbo)
    {
        if (turbo == _given || s_engine.GetValue(null) is not { } engine) return;
        s_switch.SetValue(s_input.GetValue(engine), turbo);
        _given = turbo;
    }

    private bool Held(string way)
    {
        string key = Get(way, true);
        return Words.Held(key, true) || key == Usual && EngineBinds.WindowActive && s_usualHeld?.Invoke() == true || Words.Held(Get(way, false), false);
    }

    /// <summary>It failed: the game's speed and its key are Triforge's again.</summary>
    public void Stop()
    {
        try
        {
            Give(false);
            s_usual.SetValue(s_config.GetValue(null), true);
        }
        catch (Exception) { }    // (then a line in the log says why already)
    }
}
