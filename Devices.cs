using Microsoft.Xna.Framework.Input;
using Triforge.Api;

namespace KeybindManager;

/// <summary>Reads everything: Triforge's own buttons, and what lies under them (a computer's raw joysticks, Android's key events).</summary>
public sealed class Devices
{
    // the names ControlInput.OfController knows, with the ones to show
    private static readonly (string Id, string Name)[] kButtons =
    {
        ("A", "A"), ("B", "B"), ("X", "X"), ("Y", "Y"), ("Back", "Back / Select"), ("Guide", "Guide / Home"), ("Start", "Start"), ("L3", "Left stick click"), ("R3", "Right stick click"),
        ("Lb", "LB"), ("Rb", "RB"), ("L2", "LT"), ("R2", "RT"), ("DpadUp", "D-pad Up"), ("DpadDown", "D-pad Down"), ("DpadLeft", "D-pad Left"), ("DpadRight", "D-pad Right"),
        ("LsUp", "Left stick"), ("LsDown", "Left stick"), ("LsLeft", "Left stick"), ("LsRight", "Left stick"),
        ("RsUp", "Right stick"), ("RsDown", "Right stick"), ("RsLeft", "Right stick"), ("RsRight", "Right stick"),
    };
    private readonly (ControlInput Input, string Name)[] _buttons = kButtons.Select(b => (ControlInput.OfController(b.Id), b.Name)).Where(b => b.Item1 != null).ToArray();
    private readonly Dictionary<(int, int), int> _rest = new();
    private bool _joysticks = !OperatingSystem.IsAndroid();
    private AndroidKeys _android => AndroidKeys.Current;

    /// <summary>False: on this device only Triforge's own buttons can be read.</summary>
    public bool SeesRaw => _joysticks || _android != null;

    public IReadOnlyList<string> Names { get; private set; } = Array.Empty<string>();

    public Snapshot Read()
    {
        AndroidKeys.QuietUntil = Environment.TickCount64 + 400;    // each button as it is, while it is tested
        var buttons = _buttons.Where(b => Game.Controls.IsHeld(b.Input)).Select(b => b.Name).ToHashSet();
        var raw = new HashSet<(string, string)>();
        var names = new List<string>();
        if (_joysticks)
            try { ReadJoysticks(raw, names); }
            catch (Exception) { _joysticks = false; }    // no such thing on this system
        _android?.Read(raw);
        Names = names.Count > 0 ? names : Game.Controls.ConnectedControllers();
        var keys = Keyboard.GetState().GetPressedKeys().Where(k => k != Keys.None).Select(k => k.ToString()).ToHashSet();
        if (_android != null) keys.Clear();    // (Android's own events have them, with more to say)
        return new Snapshot(buttons, raw, keys);
    }

    private void ReadJoysticks(HashSet<(string, string)> raw, List<string> names)
    {
        for (int j = 0; j < 8; j++)
        {
            var s = Joystick.GetState(j);
            if (!s.IsConnected) continue;
            var caps = Joystick.GetCapabilities(j);
            string name = string.IsNullOrEmpty(caps.DisplayName) ? $"Controller {j + 1}" : caps.DisplayName;
            names.Add($"{name}: {s.Buttons.Length} buttons, {s.Axes.Length} axes, {s.Hats.Length} hats");
            for (int b = 0; b < s.Buttons.Length; b++)
                if (s.Buttons[b] == ButtonState.Pressed) raw.Add((name, $"button {b}"));
            for (int h = 0; h < s.Hats.Length; h++)
                if (s.Hats[h] != default) raw.Add((name, $"hat {h}"));
            for (int a = 0; a < s.Axes.Length; a++)
            {
                // from where it rests: a trigger may rest at one end
                if (!_rest.TryGetValue((j, a), out int rest)) _rest[(j, a)] = rest = Math.Abs(s.Axes[a]) > 28000 ? s.Axes[a] : 0;
                if (Math.Abs(s.Axes[a] - rest) > 20000) raw.Add((name, $"axis {a}"));
            }
        }
    }
}
