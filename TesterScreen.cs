using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Triforge.Api;
using Triforge.Presentation.Ui;

namespace KeybindManager;

/// <summary>The button tester: press anything, see what it sends. Its own buttons being what is tested, only Esc or the back button held closes it.</summary>
internal sealed class TesterScreen : ModHdScreen
{
    private const int HoldToClose = 90;    // updates
    private readonly Devices _devices;
    private readonly Presses _presses = new();
    private Snapshot _now;
    private int _held;
    private bool _escape = true;

    public TesterScreen(Devices devices, Action<string> log)
    {
        _devices = devices;
        _presses.Judged += p => log($"Button tester: {p.Device}: {p.Signal} = {Say(p)}");
    }

    private static string Say(Press p) => p.Verdict switch
    {
        Verdict.Known => p.As,
        Verdict.Extra => "Extra button",
        Verdict.Key => "Keyboard key",
        _ => "...",
    };

    public override void Update(UiInput input)
    {
        _now = _devices.Read();
        _presses.Step(_now);
        bool escape = input.Keyboard.IsKeyDown(Keys.Escape);
        _held = Game.Controls.IsHeld(Triforge.Api.Buttons.B) && !input.Keyboard.GetPressedKeys().Any() ? _held + 1 : 0;
        if (escape && !_escape || _held >= HoldToClose) { Close(); return; }
        _escape = escape;
    }

    public override void Draw(UiPainter p)
    {
        float s = p.S, margin = 40 * s, w = p.Width - 2 * margin;
        p.Background();
        p.Text("Button tester", margin, 22 * s, UiTheme.Gold, UiTextSize.Title);
        float y = 76 * s;
        y += p.Paragraph("Press each button once, one at a time. Gold means Triforge does not know it, but the Keybind Manager can use it.", margin, y, w, UiTheme.Text) + 4 * s;
        string names = _devices.Names.Count == 0 ? "No controller found" : string.Join("   ", _devices.Names);
        y += p.Paragraph(names, margin, y, w, UiTheme.Dim, UiTextSize.Small) + 4 * s;
        if (!_devices.SeesRaw)
            y += p.Paragraph("Only Triforge's own buttons can be read on this device.", margin, y, w, UiTheme.Warn, UiTextSize.Small) + 4 * s;

        // held now
        var held = _now == null ? new List<string>() : _now.Buttons.Concat(_now.Raw.Select(r => r.Signal)).Concat(_now.Keys).ToList();
        var line = new Rectangle((int)margin, (int)(y + 4 * s), (int)w, (int)(p.LineHeight(UiTextSize.Normal) + 16 * s));
        p.Panel(line);
        p.Text(p.Ellipsis("Held now:  " + (held.Count == 0 ? "nothing" : string.Join(",  ", held)), w - 28 * s, UiTextSize.Normal), line.X + 14 * s, line.Y + 8 * s, held.Count == 0 ? UiTheme.Dim : UiTheme.GoldLight);
        y = line.Bottom + 12 * s;

        // every different press, the latest first
        float row = p.LineHeight(UiTextSize.Normal) + 12 * s, foot = p.Height - 56 * s, middle = margin + w * 0.5f;
        if (_presses.All.Count == 0)
            p.Text("Nothing pressed yet.", margin, y + 6 * s, UiTheme.Dim);
        foreach (var press in _presses.All)
        {
            if (y + row > foot) break;
            var box = new Rectangle((int)margin, (int)y, (int)w, (int)(row - 4 * s));
            bool extra = press.Verdict == Verdict.Extra;
            p.Round(box, extra ? UiTheme.RowSel : UiTheme.Row, 5 * s);
            p.Text(p.Ellipsis(press.Signal, w * 0.5f - 24 * s, UiTextSize.Normal), box.X + 12 * s, box.Y + 4 * s, extra ? UiTheme.Gold : UiTheme.Text);
            string times = press.Times > 1 ? $"x{press.Times}" : "";
            p.Text(p.Ellipsis(Say(press), w * 0.5f - 80 * s, UiTextSize.Normal), middle, box.Y + 4 * s, extra ? UiTheme.Gold : UiTheme.Dim);
            p.TextRight(times, box.Right - 12 * s, box.Y + 4 * s, UiTheme.Dim);
            y += row;
        }
        float x = margin, foot2 = p.Height - 40 * s;
        if (_held > 10)
        {
            p.Text($"Closing{new string('.', 1 + _held / 30)}", x, foot2, UiTheme.Gold, UiTextSize.Small);
            return;
        }
        x += p.Text("To close:", x, foot2, UiTheme.Dim, UiTextSize.Small) + 8 * s;
        x += p.Key("Esc", x, foot2) + 8 * s;
        x += p.Text("or hold", x, foot2, UiTheme.Dim, UiTextSize.Small) + 8 * s;
        // the picture of the button itself: the letter on it differs from one controller to the next
        x += p.GameButton(Triforge.Api.Buttons.B, x, foot2 + p.LineHeight(UiTextSize.Small) / 2) + 8 * s;
        p.Text("for 2 seconds. The pause menu's button closes it too.", x, foot2, UiTheme.Dim, UiTextSize.Small);
    }
}
