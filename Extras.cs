using Triforge.Api;

namespace KeybindManager;

/// <summary>
/// The controller's buttons Triforge does not know (Home, Back and others, on Android), each made to act as one of the
/// actions: as that action's button is now, so it follows when the action is given another.
/// </summary>
internal sealed class Extras(ModSettings own, Func<IReadOnlyList<Bind>> binds)
{
    public static readonly (int Code, string Name)[] Usual = { (110, "Home"), (4, "Back") };
    // the ones the game reads itself: the d-pad, A to R3, Start, Select (C and Z, 98 and 101, are not)
    private static readonly HashSet<int> kGame = new() { 19, 20, 21, 22, 23, 96, 97, 99, 100, 102, 103, 104, 105, 106, 107, 108, 109 };

    public static bool IsExtra(int code) => !kGame.Contains(code);

    public IEnumerable<(int Code, string Name)> All() =>
        Usual.Concat((own.Get("extras", "") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).Where(c => Usual.All(u => u.Code != c)).Select(c => (c, NameOf(c))));

    private static string NameOf(int c) => c switch { 98 => "Button C", 101 => "Button Z", >= 188 and <= 203 => $"Button {c - 187}", _ => $"Button (key {c})" };

    /// <summary>A button of the controller was pressed: one never seen is added to the list.</summary>
    public void Seen(int code)
    {
        if (!IsExtra(code) || All().Any(e => e.Code == code)) return;
        own.Set("extras", string.Join(",", All().Select(e => e.Code).Append(code)));
    }

    public string Target(int code) => own.Get($"extra.{code}", "") ?? "";
    public void SetTarget(int code, string bind) => own.Set($"extra.{code}", bind);

    /// <summary>The Android key an extra button stands for now, and whether it is a controller's (else a keyboard's); null: none.</summary>
    public (int Code, bool Pad)? ActsAs(int code)
    {
        string target = Target(code);
        if (target == "" || binds().FirstOrDefault(b => b.Id == target) is not { } bind) return null;
        if (Words.From(bind.Get(false)) is { Length: > 0 } pad && PadCode(pad) is { } p) return (p, true);
        if (bind.Get(true)?.Key is { } key && KeyCode(key) is { } k) return (k, false);
        return null;
    }

    // Android's numbers. (The triggers and sticks are movements there, not keys: such an action needs its keyboard key.)
    internal static int? PadCode(string word) => word switch
    {
        "A" => 96, "B" => 97, "X" => 99, "Y" => 100, "Lb" => 102, "Rb" => 103, "L3" => 106, "R3" => 107, "Start" => 108, "Back" => 109,
        "DpadUp" => 19, "DpadDown" => 20, "DpadLeft" => 21, "DpadRight" => 22, _ => null,
    };

    internal static int? KeyCode(Microsoft.Xna.Framework.Input.Keys key)
    {
        string n = key.ToString();
        if (n.Length == 1 && n[0] is >= 'A' and <= 'Z') return 29 + n[0] - 'A';
        if (n.Length == 2 && n[0] == 'D' && char.IsDigit(n[1])) return 7 + n[1] - '0';
        return n switch { "Enter" => 66, "Space" => 62, "Tab" => 61, "Back" => 67, "LeftShift" => 59, "RightShift" => 60, "Up" => 19, "Down" => 20, "Left" => 21, "Right" => 22, _ => null };
    }
}
