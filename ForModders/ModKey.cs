using Microsoft.Xna.Framework.Input;
using Triforge.Api;

/// <summary>
/// A key of your mod that the player can change, shown in the Keybind Manager when it is installed. Your mod does not
/// need the Keybind Manager: copy this one file into your project and it works alone too.
///
///     private ModKey _open;
///     Load(context):    _open = new ModKey(context, "open", "Open my screen", Keys.J);
///     each frame:       if (_open.Pressed()) ...
/// </summary>
public sealed class ModKey
{
    private readonly ModContext _context;
    private readonly string _id, _key, _pad;
    private bool _was;

    /// <param name="id">Its name in your settings: never change it.</param>
    /// <param name="name">What the player reads.</param>
    /// <param name="key">The key at first (Keys.None: none).</param>
    /// <param name="pad">The controller's button at first, by Triforge's names ("A", "Lb", "L3", "DpadUp"...; "": none).</param>
    /// <param name="scope">"" while playing; a name of your own for a key that counts in one screen of yours only.</param>
    public ModKey(ModContext context, string id, string name, Keys key, string pad = "", string scope = "")
    {
        (_context, _id, _key, _pad) = (context, id, key.ToString(), pad);
        const string shared = "Triforge.Keybinds.v1";
        var all = AppDomain.CurrentDomain.GetData(shared) as IList<IDictionary<string, object>>;
        if (all == null) AppDomain.CurrentDomain.SetData(shared, all = new List<IDictionary<string, object>>());
        lock (all)
            all.Add(new Dictionary<string, object>
            {
                ["mod"] = context.Mod.Id, ["id"] = id, ["name"] = name, ["scope"] = scope, ["mouse"] = true,
                ["getKey"] = (Func<string>)(() => KeyName), ["setKey"] = (Action<string>)(v => context.Settings.Set($"key.{id}", v)),
                ["getPad"] = (Func<string>)(() => PadName), ["setPad"] = (Action<string>)(v => context.Settings.Set($"pad.{id}", v)),
            });
    }

    /// <summary>The key now ("" or "None": none).</summary>
    public string KeyName => _context.Settings.Get($"key.{_id}", _key);
    /// <summary>The controller's button now ("": none).</summary>
    public string PadName => _context.Settings.Get($"pad.{_id}", _pad);

    /// <summary>Held now, on the keyboard or a controller.</summary>
    public bool Held =>
        Click(KeyName) ||
        Enum.TryParse(KeyName, out Keys k) && k != Keys.None && Game.Controls.IsHeld(ControlInput.OfKey(k))
        || !string.IsNullOrEmpty(PadName) && ControlInput.OfController(PadName) is { } p && Game.Controls.IsHeld(p);

    // a mouse button the player chose (on a computer: on a phone a finger would count as one)
    private static bool Click(string name)
    {
        if (name == null || !name.StartsWith("Mouse") || OperatingSystem.IsAndroid()) return false;
        var m = Mouse.GetState();
        return (name switch { "MouseLeft" => m.LeftButton, "MouseRight" => m.RightButton, "MouseMiddle" => m.MiddleButton, "Mouse4" => m.XButton1, "Mouse5" => m.XButton2, _ => ButtonState.Released }) == ButtonState.Pressed;
    }

    /// <summary>Just pressed. Call it once each frame.</summary>
    public bool Pressed()
    {
        bool held = Held, pressed = held && !_was;
        _was = held;
        return pressed;
    }
}
