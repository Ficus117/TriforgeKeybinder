using Microsoft.Xna.Framework.Input;
using Triforge.Api;

namespace KeybindManager;

/// <summary>
/// The controller's buttons Triforge does not know (Home, Back and others, on Android). The game's actions read them
/// themselves (ActionLayer). For the others (the pause menu, moving, a mod's key) an extra button stands for the action's own
/// button or key, as it is now.
/// </summary>
internal sealed class Extras(ModSettings own, Func<IReadOnlyList<Bind>> binds)
{
    // the ones the game reads itself: the d-pad, A to R3, Start, Select (C and Z, 98 and 101, are not)
    private static readonly HashSet<int> kGame = new() { 19, 20, 21, 22, 23, 96, 97, 99, 100, 102, 103, 104, 105, 106, 107, 108, 109 };

    public static bool IsExtra(int code) => !kGame.Contains(code);
    public static string NameOf(int c) => c switch { 110 => "Home", 4 => "Back button", 98 => "Button C", 101 => "Button Z", >= 188 and <= 203 => $"Button {c - 187}", _ => $"Button (key {c})" };

    /// <summary>One of the game's actions has it.</summary>
    public bool IsUsed(string word) => binds().Any(b => b.TakesExtra && b.Get(false) == word);

    /// <summary>The extra button that stands for a bind, or null.</summary>
    public int? For(string bind) => own.Get("extra.of." + bind, 0) is var c && c != 0 ? c : null;

    /// <summary>Gives a bind an extra button (null: takes it away); the bind that had it loses it.</summary>
    public void Give(string bind, int? code)
    {
        if (code is { } c && Target(c) is { } old) own.Set("extra.of." + old, 0);
        own.Set("extra.of." + bind, code ?? 0);
    }

    private string Target(int code) => binds().FirstOrDefault(b => !b.TakesExtra && For(b.Id) == code)?.Id;

    /// <summary>The Android key an extra button stands for now, and whether it is a controller's (else a keyboard's); null: none.</summary>
    public (int Code, bool Pad)? ActsAs(int code) => Target(code) is { } id ? ActsAs(binds().First(b => b.Id == id)) : null;

    public static (int Code, bool Pad)? ActsAs(Bind bind)
    {
        if (PadCode(bind.Get(false)) is { } p) return (p, true);
        if (Enum.TryParse(bind.Get(true), out Keys key) && KeyCode(key) is { } k) return (k, false);
        return null;
    }

    // Android's numbers. (The triggers and sticks are movements there, not keys: such an action needs its keyboard key.)
    internal static int? PadCode(string word) => word switch
    {
        "A" => 96, "B" => 97, "X" => 99, "Y" => 100, "Lb" => 102, "Rb" => 103, "L3" => 106, "R3" => 107, "Start" => 108, "Back" => 109,
        "DpadUp" => 19, "DpadDown" => 20, "DpadLeft" => 21, "DpadRight" => 22, _ => null,
    };

    internal static int? KeyCode(Keys key)
    {
        string n = key.ToString();
        if (n.Length == 1 && n[0] is >= 'A' and <= 'Z') return 29 + n[0] - 'A';
        if (n.Length == 2 && n[0] == 'D' && char.IsDigit(n[1])) return 7 + n[1] - '0';
        return n switch { "Enter" => 66, "Escape" => 111, "Space" => 62, "Tab" => 61, "Back" => 67, "LeftShift" => 59, "RightShift" => 60, "Up" => 19, "Down" => 20, "Left" => 21, "Right" => 22, _ => null };
    }
}
