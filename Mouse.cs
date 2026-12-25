using Microsoft.Xna.Framework.Input;

namespace KeybindManager;

/// <summary>The mouse's buttons and wheel as inputs, on a computer (on a phone a finger would count as one).</summary>
internal static class Mouse
{
    private static readonly (string Word, string Name)[] kAll =
    {
        ("MouseLeft", "Left click"), ("MouseRight", "Right click"), ("MouseMiddle", "Middle click"), ("Mouse4", "Mouse 4"), ("Mouse5", "Mouse 5"),
        ("WheelUp", "Wheel up"), ("WheelDown", "Wheel down"),
    };
    /// <summary>Where it is read (the tests have their own).</summary>
    internal static Func<MouseState> Source = Microsoft.Xna.Framework.Input.Mouse.GetState;
    private static readonly HashSet<string> s_held = new(), s_before = new();
    private static int? s_wheel;

    public static bool Is(string word) => kAll.Any(m => m.Word == word);
    public static string NameOf(string word) => kAll.FirstOrDefault(m => m.Word == word).Name;
    public static bool Held(string word) => s_held.Contains(word);

    /// <summary>Reads it: once a frame, by whoever listens.</summary>
    public static void Read()
    {
        s_before.Clear();
        s_before.UnionWith(s_held);
        s_held.Clear();
        if (OperatingSystem.IsAndroid() || !EngineBinds.WindowActive) { s_wheel = null; return; }
        var m = Source();
        void On(bool held, string word) { if (held) s_held.Add(word); }
        On(m.LeftButton == ButtonState.Pressed, "MouseLeft");
        On(m.RightButton == ButtonState.Pressed, "MouseRight");
        On(m.MiddleButton == ButtonState.Pressed, "MouseMiddle");
        On(m.XButton1 == ButtonState.Pressed, "Mouse4");
        On(m.XButton2 == ButtonState.Pressed, "Mouse5");
        int by = m.ScrollWheelValue - (s_wheel ?? m.ScrollWheelValue);
        s_wheel = m.ScrollWheelValue;
        On(by > 0, "WheelUp");
        On(by < 0, "WheelDown");
    }

    /// <summary>One pressed since the reading before, or null.</summary>
    public static string Pressed() => s_held.FirstOrDefault(w => !s_before.Contains(w));
}
