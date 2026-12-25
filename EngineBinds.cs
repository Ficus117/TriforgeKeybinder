using System.Reflection;
using Triforge.Api;
using Buttons = Triforge.Api.Buttons;

namespace KeybindManager;

/// <summary>
/// Triforge's own twelve bindings, which its menus read. They follow the actions' (A is Confirm, B is Back...), so its
/// menus answer the same buttons. Triforge's public way swaps two buttons that share an input: here they may, so its table is written by name.
/// </summary>
internal static class EngineBinds
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
    private static readonly Assembly kEngine = typeof(Triforge.Presentation.Ui.UiScreen).Assembly;
    private static readonly Type kBindings = kEngine.GetType("Triforge.Presentation.Input.InputBindings");
    private static readonly FieldInfo s_active = kBindings?.GetField("WindowActive", Any), s_raw = typeof(ControlInput).GetField("Binding", Any);
    private static readonly Func<int> s_touch = kEngine.GetType("Triforge.Presentation.Input.TouchPad")?.GetProperty("Bits", Any)?.GetGetMethod(true)?.CreateDelegate<Func<int>>();
    private static readonly Buttons[] kOrder = { Buttons.Up, Buttons.Down, Buttons.Left, Buttons.Right, Buttons.Select, Buttons.Start, Buttons.A, Buttons.B, Buttons.X, Buttons.Y, Buttons.L, Buttons.R };

    /// <summary>All that is needed was found: without it the game keeps its twelve buttons.</summary>
    public static bool Works => kBindings?.GetField("Keyboard", Any) != null && kBindings.GetField("Controller", Any) != null && kBindings.GetMethod("Save", Any) != null && s_raw != null;
    public static bool WindowActive => s_active?.GetValue(null) is not false;
    /// <summary>The console's buttons held on the touch screen.</summary>
    public static Buttons Touch => (Buttons)((s_touch?.Invoke() ?? 0) & 0xfff);

    private static Array Side(bool keyboard) => (Array)kBindings.GetField(keyboard ? "Keyboard" : "Controller", Any).GetValue(null);
    private static object Raw(string word, bool keyboard) => Words.Input(word, keyboard) is { } i ? s_raw.GetValue(i) : Activator.CreateInstance(s_raw.FieldType);
    private static void Write(Buttons b, bool keyboard, string word) => Side(keyboard).SetValue(Raw(word, keyboard), Array.IndexOf(kOrder, b));
    private static void Save() => kBindings.GetMethod("Save", Any, Type.EmptyTypes).Invoke(null, null);

    public static string Put(Buttons b, bool keyboard, string word)
    {
        Write(b, keyboard, word);
        Save();
        return null;
    }

    public static string PutMenu(bool keyboard, string word)
    {
        kBindings.GetMethod("SetMenu", Any).Invoke(null, new[] { keyboard, Raw(word, keyboard), Raw("", keyboard) });
        return null;
    }

    /// <summary>The first time: each action gets the input of the console's button that did it, so nothing changes.</summary>
    public static void Start(ModSettings own)
    {
        if (own.Get("act.made", 0) != 0) return;
        foreach (var a in GameAction.All)
        {
            own.Set($"act.{a.Id}.key", Words.From(Game.Controls.Keyboard(a.Button)));
            own.Set($"act.{a.Id}.pad", Words.From(Game.Controls.Controller(a.Button)));
        }
        own.Set("act.made", 1);
    }

    /// <summary>Everything as Triforge has it at first.</summary>
    public static void Defaults(ModSettings own)
    {
        Game.Controls.ResetAll();
        Game.Controls.ResetMenu();
        own.Set("act.made", 0);
        Start(own);
    }

    /// <summary>After an action changed: Triforge's menus follow. Confirm and Back come first, no other button there has their input.</summary>
    public static void Follow(ModSettings own)
    {
        foreach (bool keyboard in new[] { true, false })
        {
            string Of(string id) => own.Get($"act.{id}.{(keyboard ? "key" : "pad")}", "") ?? "";
            string confirm = Of("confirm"), back = Of("cancel");
            Write(Buttons.A, keyboard, confirm);
            Write(Buttons.B, keyboard, back);
            foreach (string id in new[] { "item", "inventory", "map", "save", "l", "r" })
                Write(GameAction.Of(id).Button, keyboard, Of(id) is var w && (w == confirm || w == back) ? "" : w);
        }
        Save();
    }
}
