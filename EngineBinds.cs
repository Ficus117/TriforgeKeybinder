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
        kBindings.GetMethod("SetMenu", Any).Invoke(null, new object[] { keyboard, RawAll(word, keyboard) });
        return null;
    }

    // ---- what Triforge 1.0.4 brought: several inputs held together, saving and quitting at once, two buttons of the menus' own

    private const string Plus = " + ";
    private static readonly MethodInfo s_quit = kBindings?.GetMethod("QuitInputs", Any), s_setQuit = kBindings?.GetMethod("SetQuit", Any), s_heldNow = kBindings?.GetMethod("HeldNow", Any);

    /// <summary>The pause menu, and saving and quitting, can take several inputs held together.</summary>
    public static bool HoldsTogether => s_quit != null && s_setQuit != null && s_heldNow != null;

    /// <summary>The inputs that save and quit, held together ("C + V"...; "": none).</summary>
    public static string Quit(bool keyboard) => string.Join(Plus, WordsOf(s_quit.Invoke(null, new object[] { keyboard })));

    public static string PutQuit(bool keyboard, string words)
    {
        s_setQuit.Invoke(null, new object[] { keyboard, RawAll(words, keyboard) });
        return null;
    }

    /// <summary>Every input held now on the keyboard, or on the controllers.</summary>
    public static HashSet<string> HeldNow(bool keyboard) => WordsOf(s_heldNow.Invoke(null, new object[] { keyboard })).ToHashSet();

    public static string Together(IEnumerable<string> words) => string.Join(Plus, words);

    private static Array RawAll(string words, bool keyboard)
    {
        var raw = words.Split(Plus, StringSplitOptions.RemoveEmptyEntries).Select(w => Raw(w, keyboard)).ToArray();
        var all = Array.CreateInstance(s_raw.FieldType, raw.Length);
        raw.CopyTo(all, 0);
        return all;
    }

    private static IEnumerable<string> WordsOf(object raws) => ((System.Collections.IEnumerable)raws).Cast<object>().Select(WordOf).Where(w => w != "");

    private static readonly ConstructorInfo s_input = s_raw == null ? null : typeof(ControlInput).GetConstructor(Any, new[] { s_raw.FieldType });
    private static string WordOf(object raw) => Words.From((ControlInput)s_input.Invoke(new[] { raw }));

    // What confirms and goes back in the menus, where the player chose others than the game's A and B (the launcher follows
    // them too). It wins over A and B there, so it has to be the table's Confirm and Back.
    private static Array Chosen(bool keyboard) => (Array)kBindings.GetField(keyboard ? "s_chosenKeyboard" : "s_chosenController", Any)?.GetValue(null);

    /// <summary>Two buttons chosen for the menus without this mod: the table takes them.</summary>
    public static void TakeMenus(ModSettings own)
    {
        var inMenus = kBindings.GetMethod("InMenus", Any);
        bool any = false;
        foreach (bool keyboard in new[] { true, false })
        {
            if (inMenus == null || Chosen(keyboard) is not { } chosen || !WordsOf(chosen).Any()) continue;
            var now = (Array)inMenus.Invoke(null, new object[] { keyboard });
            foreach (var (id, b) in new[] { ("confirm", Buttons.A), ("cancel", Buttons.B) })
                own.Set($"act.{id}.{(keyboard ? "key" : "pad")}", WordOf(now.GetValue(Array.IndexOf(kOrder, b))));
            any = true;
        }
        if (any) Follow(own);
    }

    private static void Choose(bool keyboard, string confirm, string back)
    {
        if (Chosen(keyboard) is not { } chosen) return;
        ControlInput Usual(Buttons b) => keyboard ? Game.Controls.DefaultKeyboard(b) : Game.Controls.DefaultController(b);
        bool usual = confirm == Words.From(Usual(Buttons.A)) && back == Words.From(Usual(Buttons.B));
        bool both = !usual && confirm != back && Words.Input(confirm, keyboard) != null && Words.Input(back, keyboard) != null;
        chosen.SetValue(Raw(both ? confirm : "", keyboard), 0);
        chosen.SetValue(Raw(both ? back : "", keyboard), 1);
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
        if (kBindings.GetMethod("ResetOthers", Any) is { } others) others.Invoke(null, null);
        else Game.Controls.ResetMenu();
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
            Choose(keyboard, confirm, back);
        }
        Save();
    }
}
