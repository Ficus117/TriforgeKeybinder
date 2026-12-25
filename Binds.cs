using Microsoft.Xna.Framework.Input;
using Triforge.Api;
using Buttons = Triforge.Api.Buttons;

namespace KeybindManager;

/// <summary>Inputs as words, to keep and to pass from one mod to another: a key by its name, a controller's button by Triforge's ("Lb", "L3").</summary>
public static class Words
{
    private static readonly string[] kPad =
    {
        "A", "B", "X", "Y", "Back", "Guide", "Start", "L3", "R3", "Lb", "Rb", "DpadUp", "DpadDown", "DpadLeft", "DpadRight", "L2", "R2",
        "LsUp", "LsDown", "LsLeft", "LsRight", "RsUp", "RsDown", "RsLeft", "RsRight",
    };
    private static readonly (string Word, ControlInput Input)[] s_pad = kPad.Select(w => (w, ControlInput.OfController(w))).Where(p => p.Item2 != null).ToArray();

    public static ControlInput Key(string word) => Enum.TryParse(word, out Keys k) && k != Keys.None ? ControlInput.OfKey(k) : null;
    public static ControlInput Pad(string word) => string.IsNullOrEmpty(word) ? null : ControlInput.OfController(word);
    public static ControlInput Of(string word, bool keyboard) => keyboard ? Key(word) : Pad(word);
    /// <summary>The word of an input; null for a controller Triforge knows only by raw numbers.</summary>
    public static string From(ControlInput i) => i == null ? "" : i.IsKeyboard ? i.Key.ToString() : s_pad.Where(p => p.Input.Equals(i)).Select(p => p.Word).FirstOrDefault();
}

/// <summary>One action with its key and its controller button.</summary>
public abstract class Bind
{
    public string Id { get; init; }
    public string Owner { get; init; }
    public string Name { get; init; }
    /// <summary>Where it counts: "" while playing, "*" everywhere, else the one screen it belongs to.</summary>
    public string Scope { get; init; } = "";
    public string Note { get; init; } = "";

    public abstract ControlInput Get(bool keyboard);
    public virtual bool CanSet(bool keyboard) => true;
    /// <summary>Sets (null: clears) one side. The answer: null, or what to tell the player.</summary>
    public abstract string Set(bool keyboard, ControlInput input);
    public virtual string Show(bool keyboard) => Get(keyboard)?.Name ?? "";
}

/// <summary>One of the game's twelve buttons.</summary>
internal sealed class GameBind : Bind
{
    private readonly Buttons _b;
    public GameBind(Buttons b) { _b = b; Id = "game." + b; Owner = "Triforge"; Name = b.ToString(); Scope = "*"; }
    public override ControlInput Get(bool keyboard) => keyboard ? Game.Controls.Keyboard(_b) : Game.Controls.Controller(_b);
    public override string Set(bool keyboard, ControlInput input)
    {
        if (input == null) { Game.Controls.Clear(_b, keyboard); return null; }
        string no = Game.Controls.Set(_b, input, out var other);
        return no ?? (other != Buttons.None ? $"Swapped with {other}, which had it." : null);
    }
}

/// <summary>The pause menu (one input, or two held together).</summary>
internal sealed class MenuBind : Bind
{
    public MenuBind() { Id = "game.menu"; Owner = "Triforge"; Name = "Pause menu"; Scope = "*"; Note = "Esc always opens it too."; }
    private static IReadOnlyList<ControlInput> Side(bool keyboard) => keyboard ? Game.Controls.MenuKeyboard : Game.Controls.MenuController;
    public override ControlInput Get(bool keyboard) => Side(keyboard) is { Count: 1 } s ? s[0] : null;
    public override string Show(bool keyboard) => string.Join(" + ", Side(keyboard).Select(i => i.Name));
    public override string Set(bool keyboard, ControlInput input) => input == null ? "The pause menu keeps a button. Choose another instead." : Game.Controls.SetMenu(input);
}

/// <summary>A key another mod keeps in its own settings, which it reads each time: changed there, it applies at once.</summary>
internal sealed class SettingBind(Mod mod, string key, bool keyIsNumber, string keyDefault, string pad, string padDefault) : Bind
{
    private readonly ModSettings _s = mod.Context?.Settings;
    public override bool CanSet(bool keyboard) => _s != null && (keyboard ? key : pad) != null;
    public override ControlInput Get(bool keyboard)
    {
        if (!CanSet(keyboard)) return null;
        if (!keyboard) return Words.Pad(_s.Get(pad, padDefault));
        return keyIsNumber ? ((Keys)_s.Get(key, (int)Enum.Parse<Keys>(keyDefault)) is var k && k != Keys.None ? ControlInput.OfKey(k) : null) : Words.Key(_s.Get(key, keyDefault));
    }
    public override string Set(bool keyboard, ControlInput input)
    {
        if (Words.From(input) is not { } word) return "This mod only takes the standard buttons.";
        if (!keyboard) _s.Set(pad, word);
        else if (keyIsNumber) _s.Set(key, (int)(input?.Key ?? Keys.None));
        else _s.Set(key, word);
        return null;
    }
}

/// <summary>A key written in another mod's code: shown, and counted in the conflicts, but not to change.</summary>
internal sealed class FixedBind(string key, string pad) : Bind
{
    public override bool CanSet(bool keyboard) => false;
    public override ControlInput Get(bool keyboard) => Words.Of(keyboard ? key : pad, keyboard);
    public override string Set(bool keyboard, ControlInput input) => "This mod's keys cannot be changed.";
}

/// <summary>What the player noted of a mod nothing is known of: it changes nothing in that mod, it finds the conflicts.</summary>
internal sealed class NotedBind(ModSettings own, string mod) : Bind
{
    private string At(bool keyboard) => $"noted.{mod}.{(keyboard ? "key" : "pad")}";
    public override ControlInput Get(bool keyboard) => Words.Of(own.Get(At(keyboard), ""), keyboard);
    public override string Set(bool keyboard, ControlInput input)
    {
        if (Words.From(input) is not { } word) return "Only the standard buttons can be noted.";
        own.Set(At(keyboard), word);
        return input == null ? null : "Noted, to find conflicts. It does not change the mod itself.";
    }
}

/// <summary>An action a mod told the manager of (ForModders/ModKey.cs).</summary>
internal sealed class ToldBind(IDictionary<string, object> told) : Bind
{
    private string Ask(string name) => (told.TryGetValue(name, out var v) ? v as Func<string> : null)?.Invoke();
    public override bool CanSet(bool keyboard) => told.TryGetValue(keyboard ? "setKey" : "setPad", out var v) && v is Action<string>;
    public override ControlInput Get(bool keyboard) => Words.Of(Ask(keyboard ? "getKey" : "getPad"), keyboard);
    public override string Set(bool keyboard, ControlInput input)
    {
        if (Words.From(input) is not { } word) return "This mod only takes the standard buttons.";
        ((Action<string>)told[keyboard ? "setKey" : "setPad"])(word);
        return null;
    }
}

/// <summary>Every action known now.</summary>
internal sealed class BindList(ModSettings own, string self)
{
    /// <summary>Where mods tell of their keys: a list any mod can reach without needing this one.</summary>
    public const string Shared = "Triforge.Keybinds.v1";

    public List<Bind> Read(IEnumerable<Mod> mods)
    {
        var all = new List<Bind>();
        all.AddRange(Game.Controls.All.Select(b => new GameBind(b)));
        all.Add(new MenuBind());
        var told = AppDomain.CurrentDomain.GetData(Shared) as IList<IDictionary<string, object>>;
        foreach (var mod in mods.Where(m => m.Id != self).OrderBy(m => m.Name))
        {
            int before = all.Count;
            if (told != null)
                lock (told)
                    foreach (var t in told.Where(t => t.TryGetValue("mod", out var id) && id as string == mod.Id))
                        all.Add(new ToldBind(t) { Id = $"mod.{mod.Id}.{t["id"]}", Owner = mod.Name, Name = t["name"] as string ?? "?", Scope = t.TryGetValue("scope", out var s) ? s as string ?? "" : "" });
            if (all.Count == before) all.AddRange(Known(mod));
            if (all.Count == before)
                all.Add(new NotedBind(own, mod.Id) { Id = $"noted.{mod.Id}", Owner = mod.Name, Name = "Its key, if it has one", Note = "This mod has not said which keys it uses. Note one here to check it for conflicts." });
        }
        return all;
    }

    // Mods that do not tell of their keys, but whose keys are known.
    private static IEnumerable<Bind> Known(Mod mod)
    {
        switch (mod.Id)
        {
            case "ItemMapChecklist":
                yield return new SettingBind(mod, "key", true, "T", "pad", "L3") { Id = "mod.ItemMapChecklist.open", Owner = mod.Name, Name = "Open the checklist" };
                yield return new SettingBind(mod, "hideKey", true, "H", null, null) { Id = "mod.ItemMapChecklist.hide", Owner = mod.Name, Name = "Hide collected items", Scope = "ItemMapChecklist", Note = "In the checklist only. On a controller it is Select." };
                break;
            case "Randomizer":
                yield return new FixedBind("Tab", "L2") { Id = "mod.Randomizer.tracker", Owner = mod.Name, Name = "Tracker", Note = "This mod's keys cannot be changed." };
                break;
        }
    }

    /// <summary>What else uses a bind's key or button at the same moment, in words.</summary>
    public static List<string> Conflicts(Bind bind, bool keyboard, IReadOnlyList<Bind> all)
    {
        var with = new List<string>();
        if (bind.Get(keyboard) is not { } input) return with;
        foreach (var o in all)
            if (!ReferenceEquals(o, bind) && (o.Scope == bind.Scope || o.Scope == "*" || bind.Scope == "*") && input.Equals(o.Get(keyboard)))
                with.Add($"{o.Owner}: {o.Name}");
        if (bind is not (GameBind or MenuBind) && input.Key is { } k && Reserved(k) is { } what) with.Add("Triforge: " + what);
        return with;
    }

    /// <summary>The keys Triforge keeps for itself.</summary>
    public static string Reserved(Keys k) => k switch
    {
        Keys.Escape => "Pause menu", Keys.P => "Pause", Keys.F11 => "Screenshot", Keys.F12 => "Test aid", Keys.OemTilde => "Turbo",
        Keys.LeftControl or Keys.RightControl => "Reset (Ctrl + R)", >= Keys.F1 and <= Keys.F10 => "Save states", _ => null,
    };
}
