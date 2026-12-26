using System.Reflection;
using Microsoft.Xna.Framework.Input;
using Triforge.Api;
using Buttons = Triforge.Api.Buttons;

namespace KeybindManager;

/// <summary>
/// Inputs as words, to keep and to pass from one mod to another. Keyboard and mouse: a key by its name, "MouseLeft"...
/// Controller: a button by Triforge's name ("Lb", "L3", "Joy Button 3"), "Extra110" for one only Android knows.
/// </summary>
public static class Words
{
    private static readonly Dictionary<(string, bool), ControlInput> s_inputs = new();
    private static readonly FieldInfo s_binding = typeof(ControlInput).GetField("Binding", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);

    /// <summary>Triforge's input of a word; null for one Triforge does not know (the mouse, an extra button).</summary>
    public static ControlInput Input(string word, bool keyboard)
    {
        if (string.IsNullOrEmpty(word) || Mouse.Is(word) || Extra(word) != null) return null;
        if (!s_inputs.TryGetValue((word, keyboard), out var i))
            s_inputs[(word, keyboard)] = i = keyboard ? Enum.TryParse(word, out Keys k) && k != Keys.None ? ControlInput.OfKey(k) : null : ControlInput.OfController(word);
        return i;
    }

    public static string From(ControlInput i)
    {
        if (i == null) return "";
        if (i.IsKeyboard) return i.Key.ToString();
        object b = s_binding?.GetValue(i);
        return b?.GetType().GetProperty("IniName")?.GetValue(b) as string ?? "";
    }

    public static string OfExtra(int code) => "Extra" + code;
    public static int? Extra(string word) => word != null && word.StartsWith("Extra") && int.TryParse(word.AsSpan(5), out int c) ? c : null;

    public static string Show(string word, bool keyboard) =>
        string.IsNullOrEmpty(word) ? "" : Extra(word) is { } c ? Extras.NameOf(c) : Mouse.NameOf(word) ?? (word == Turbo.Usual ? "` (left of 1)" : Input(word, keyboard)?.Name ?? word);

    public static bool Held(string word, bool keyboard)
    {
        if (string.IsNullOrEmpty(word)) return false;
        if (Extra(word) is { } c) return AndroidKeys.IsDown(c);
        if (Mouse.Is(word)) return Mouse.Held(word);
        return Input(word, keyboard) is { } i && Game.Controls.IsHeld(i);
    }
}

/// <summary>One action with its key (or mouse button) and its controller button.</summary>
public abstract class Bind
{
    public string Id { get; init; }
    public string Owner { get; init; }
    public string Name { get; init; }
    /// <summary>Where it counts: "" while playing, "menu" in menus and texts, "*" everywhere, else the one screen it belongs to.</summary>
    public string Scope { get; init; } = "";
    public string Note { get; init; } = "";

    /// <summary>Not in the table: its mod cannot be set here. A key it uses is still told when another gets it.</summary>
    public virtual bool Hidden => false;

    public abstract string Get(bool keyboard);
    public virtual bool CanSet(bool keyboard) => true;
    /// <summary>It takes several inputs held together ("C + V").</summary>
    public virtual bool HoldsTogether => false;
    /// <summary>It takes the mouse's buttons.</summary>
    public virtual bool TakesMouse => false;
    /// <summary>It takes a controller's extra button itself (else that button stands for the action's own one).</summary>
    public virtual bool TakesExtra => false;
    /// <summary>Sets ("": clears) one side. The answer: null, or what to tell the player.</summary>
    public abstract string Set(bool keyboard, string word);
}

/// <summary>What the game does: one line of the list each, with inputs of its own (ActionLayer plays them).</summary>
internal sealed class ActionBind(ModSettings own, GameAction action) : Bind
{
    public GameAction Action => action;
    public override bool TakesMouse => true;
    public override bool TakesExtra => true;
    private string At(bool keyboard) => $"act.{action.Id}.{(keyboard ? "key" : "pad")}";
    public override string Get(bool keyboard) => own.Get(At(keyboard), "") ?? "";
    public override string Set(bool keyboard, string word) { own.Set(At(keyboard), word); EngineBinds.Follow(own); return null; }
}

/// <summary>Moving: Triforge's own, a stick moves Link besides.</summary>
internal sealed class MoveBind(Buttons b) : Bind
{
    public override string Get(bool keyboard) => Words.From(keyboard ? Game.Controls.Keyboard(b) : Game.Controls.Controller(b));
    public override string Set(bool keyboard, string word) => EngineBinds.Put(b, keyboard, word);
}

/// <summary>The pause menu.</summary>
internal sealed class MenuBind : Bind
{
    public override bool HoldsTogether => EngineBinds.HoldsTogether;
    public override string Get(bool keyboard) => string.Join(" + ", (keyboard ? Game.Controls.MenuKeyboard : Game.Controls.MenuController).Select(Words.From));
    public override string Set(bool keyboard, string word) => word == "" && !keyboard ? "The pause menu keeps a button. Choose another instead." : EngineBinds.PutMenu(keyboard, word == "" ? "Escape" : word);
}

/// <summary>Saving and going back to the game files at once: several inputs held together.</summary>
internal sealed class QuitBind : Bind
{
    public override bool HoldsTogether => true;
    public override string Get(bool keyboard) => EngineBinds.Quit(keyboard);
    public override string Set(bool keyboard, string word) => EngineBinds.PutQuit(keyboard, word);
}

/// <summary>The game faster: while it is held, or from one press to the next.</summary>
internal sealed class TurboBind(Turbo turbo, string way) : Bind
{
    public bool WhileHeld => way == Turbo.Hold;
    public override bool TakesMouse => true;
    public override bool TakesExtra => true;
    public override string Get(bool keyboard) => turbo.Get(way, keyboard);
    public override string Set(bool keyboard, string word) { turbo.Set(way, keyboard, word); return null; }
}

/// <summary>A key another mod keeps in its own settings, which it reads each time: changed there, it applies at once.</summary>
internal sealed class SettingBind(Mod mod, string key, bool keyIsNumber, string keyDefault, string pad, string padDefault) : Bind
{
    private readonly ModSettings _s = mod.Context?.Settings;
    public override bool CanSet(bool keyboard) => _s != null && (keyboard ? key : pad) != null;
    public override string Get(bool keyboard)
    {
        if (!CanSet(keyboard)) return "";
        if (!keyboard) return _s.Get(pad, padDefault) ?? "";
        if (!keyIsNumber) return _s.Get(key, keyDefault) ?? "";
        var k = (Keys)_s.Get(key, (int)Enum.Parse<Keys>(keyDefault));
        return k == Keys.None ? "" : k.ToString();
    }
    public override string Set(bool keyboard, string word)
    {
        if (!keyboard) _s.Set(pad, word);
        else if (keyIsNumber) _s.Set(key, (int)(Enum.TryParse(word, out Keys k) ? k : Keys.None));
        else _s.Set(key, word);
        return null;
    }
}

/// <summary>A key written in another mod's code: it only counts in the conflicts.</summary>
internal sealed class FixedBind(string key, string pad) : Bind
{
    public override bool Hidden => true;
    public override bool CanSet(bool keyboard) => false;
    public override string Get(bool keyboard) => keyboard ? key : pad;
    public override string Set(bool keyboard, string word) => "This mod's keys cannot be changed.";
}

/// <summary>An action a mod told the manager of (ForModders/ModKey.cs).</summary>
internal sealed class ToldBind(IDictionary<string, object> told) : Bind
{
    public override bool TakesMouse => told.TryGetValue("mouse", out var m) && m is true;
    public override bool CanSet(bool keyboard) => told.TryGetValue(keyboard ? "setKey" : "setPad", out var v) && v is Action<string>;
    public override string Get(bool keyboard)
    {
        string w = (told.TryGetValue(keyboard ? "getKey" : "getPad", out var v) ? v as Func<string> : null)?.Invoke() ?? "";
        return w == "None" ? "" : w;
    }
    public override string Set(bool keyboard, string word)
    {
        ((Action<string>)told[keyboard ? "setKey" : "setPad"])(word);
        return null;
    }
}

/// <summary>Every action known now.</summary>
internal sealed class BindList(ModSettings own, string self, bool actions = true, Turbo turbo = null)
{
    /// <summary>Where mods tell of their keys: a list any mod can reach without needing this one.</summary>
    public const string Shared = "Triforge.Keybinds.v1";

    public List<Bind> Read(IEnumerable<Mod> mods)
    {
        var all = new List<Bind>();
        if (actions)    // (else Triforge's own screen has them)
        {
            foreach (var b in new[] { Buttons.Up, Buttons.Down, Buttons.Left, Buttons.Right })
                all.Add(new MoveBind(b) { Id = "move." + b, Owner = "Moving", Name = "Move " + b.ToString().ToLowerInvariant(), Scope = "*" });
            foreach (var a in GameAction.All)
                all.Add(new ActionBind(own, a) { Id = "act." + a.Id, Owner = a.Group, Name = a.Name, Scope = a.Kind == ActKind.Menu ? "menu" : "", Note = a.Note });
            all.Add(new MenuBind { Id = "menu.pause", Owner = "Menus and text", Name = "Pause menu", Scope = "*", Note = "Esc always opens it too." });
            if (EngineBinds.HoldsTogether)
                all.Add(new QuitBind { Id = "menu.quit", Owner = "Menus and text", Name = "Save and quit", Scope = "*", Note = "Two to four held together: saves, then back to the game files." });
            if (turbo != null)
            {
                const string note = " How fast: Turbo speed, in Options > Controls.";
                all.Add(new TurboBind(turbo, Turbo.Hold) { Id = "turbo.hold", Owner = "Speed", Name = "Turbo (hold)", Scope = "*", Note = "The game runs faster while it is held." + note });
                all.Add(new TurboBind(turbo, Turbo.Toggle) { Id = "turbo.toggle", Owner = "Speed", Name = "Turbo (toggle)", Scope = "*", Note = "One press: faster. Another: back to normal." + note });
            }
        }
        var told = AppDomain.CurrentDomain.GetData(Shared) as IList<IDictionary<string, object>>;
        foreach (var mod in mods.Where(m => m.Id != self).OrderBy(m => m.Name))
        {
            int before = all.Count;
            if (told != null)
                lock (told)
                    foreach (var t in told.Where(t => t.TryGetValue("mod", out var id) && id as string == mod.Id))
                        all.Add(new ToldBind(t) { Id = $"mod.{mod.Id}.{t["id"]}", Owner = mod.Name, Name = t["name"] as string ?? "?", Scope = t.TryGetValue("scope", out var s) ? s as string ?? "" : "" });
            if (all.Count == before) all.AddRange(Known(mod));
        }
        return all;
    }

    // Mods that do not tell of their keys, but whose keys are known. (A mod nothing is known of is not listed.)
    private static IEnumerable<Bind> Known(Mod mod)
    {
        switch (mod.Id)
        {
            case "ItemMapChecklist":
                yield return new SettingBind(mod, "key", true, "T", "pad", "L3") { Id = "mod.ItemMapChecklist.open", Owner = mod.Name, Name = "Open the checklist" };
                yield return new SettingBind(mod, "hideKey", true, "H", null, null) { Id = "mod.ItemMapChecklist.hide", Owner = mod.Name, Name = "Hide collected items", Scope = "ItemMapChecklist", Note = "In the checklist only. On a controller it is Select." };
                break;
            case "Randomizer":
                yield return new FixedBind("Tab", "L2") { Id = "mod.Randomizer.tracker", Owner = mod.Name, Name = "Randomizer's tracker" };
                break;
        }
    }

    /// <summary>What else uses a bind's key or button at the same moment, in words.</summary>
    public static List<string> Conflicts(Bind bind, bool keyboard, IReadOnlyList<Bind> all)
    {
        var with = new List<string>();
        string word = bind.Get(keyboard);
        if (word == "") return with;
        foreach (var o in all)
            if (!ReferenceEquals(o, bind) && o.Get(keyboard) == word && Meet(bind, o))
                with.Add(o.Name);
        if (bind is not MenuBind && keyboard && Reserved(word) is { } what) with.Add("Triforge's " + what);
        return with;
    }

    // Both would answer one press. What Link faces decides between two of the game's own (a sign is read, else the sword swings).
    private static bool Meet(Bind a, Bind b)
    {
        if (a.Scope != b.Scope && a.Scope != "*" && b.Scope != "*") return false;
        return !(a is ActionBind x && b is ActionBind y && (x.Action.Kind == ActKind.Facing || y.Action.Kind == ActKind.Facing));
    }

    /// <summary>The keys Triforge keeps for itself.</summary>
    public static string Reserved(string word) => !Enum.TryParse(word, out Keys k) ? null : k switch
    {
        Keys.Escape => "pause menu", Keys.P => "pause", Keys.F11 => "screenshots", Keys.F12 => "test aid", Keys.OemTilde when !Turbo.Works => "turbo",
        Keys.LeftControl or Keys.RightControl => "reset (Ctrl + R)", >= Keys.F1 and <= Keys.F10 => "save states", _ => null,
    };
}
