using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Triforge.Api;
using Triforge.Presentation.Ui;

namespace KeybindManager;

/// <summary>The table: Action, KB&amp;M, Controller. Conflicts in red, a new input by pressing it.</summary>
internal sealed class ManagerScreen(Func<IReadOnlyList<Bind>> read, Extras extras, Action defaults) : ModHdScreen
{
    private const int Listening = 360;    // updates before it gives up

    private abstract record Row;
    private sealed record Title(string Text) : Row;
    private sealed record Line(Bind Bind) : Row;
    private sealed record Reset : Row;

    private IReadOnlyList<Bind> _binds = read();
    private List<Row> _rows;
    private int _row = -1, _left, _calmFor;
    private bool _pad = Game.Controls.ConnectedControllers().Count > 0, _calm, _sure;
    private float _scroll, _height = 1;
    private Rectangle _list;
    private string _say = "";
    private readonly List<string> _together = new();    // held for a line that takes several
    private readonly HashSet<string> _before = new();    // held already when it began: not for it until let go

    private List<Row> Rows => _rows ??= _binds.Where(b => !b.Hidden).GroupBy(b => b.Owner).SelectMany(g => g.Select(b => (Row)new Line(b)).Prepend(new Title(g.Key))).Append(new Reset()).ToList();

    private void Again()
    {
        _binds = read();
        _rows = null;
    }

    private void Move(int by)
    {
        int at = _row, step = Math.Sign(by);
        for (int left = Math.Abs(by); left > 0; left--)
        {
            int next = at + step;
            while (next >= 0 && next < Rows.Count && Rows[next] is Title) next += step;
            if (next < 0 || next >= Rows.Count) break;
            at = next;
        }
        if (at != _row) (_say, _sure) = ("", false);
        _row = at;
        if (_list.Height <= 0) return;
        float top = _row > 0 && Rows[_row - 1] is Title ? _row - 1 : _row;    // with its title
        _scroll = Math.Min(Math.Max(_scroll, (_row + 1) * _height - _list.Height), top * _height);
        Clamp();
    }

    private void Clamp() => _scroll = Math.Clamp(_scroll, 0, Math.Max(0, Rows.Count * _height - _list.Height));

    public override void Update(UiInput input)
    {
        AndroidKeys.QuietUntil = Environment.TickCount64 + 200;    // here an extra button is only itself
        if (_row < 0) Move(1);
        if (_left > 0) { Listen(); return; }
        // the press just given is not one for this screen
        if (_calm && ++_calmFor < 90 && (Game.Controls.Held != 0 || input.Keyboard.GetPressedKeyCount() > 0)) return;
        if (_calm) { (_calm, _calmFor) = (false, 0); return; }

        if (input.Back) { Close(); return; }
        if (input.Up) Move(-1);
        if (input.Down) Move(1);
        if (input.PrevTab) Move(-6);
        if (input.NextTab) Move(6);
        if (input.Left || input.Right) (_pad, _say) = (input.Right, "");
        if (input.Wheel != 0) { _scroll -= input.Wheel * _height * 2; Clamp(); }
        bool confirm = input.Confirm;
        if (input.Click)
        {
            confirm = false;
            int row = _list.Contains(input.Mouse) && _height > 1 ? (int)((input.Mouse.Y - _list.Y + _scroll) / _height) : -1;
            if (row >= 0 && row < Rows.Count && Rows[row] is not Title)
            {
                // a click on a case changes it; on the name it only chooses the row
                bool onCase = input.Mouse.X >= KeyX - 12 || Rows[row] is Reset;
                if (row != _row) _sure = false;
                (_row, _say) = (row, "");
                if (onCase) _pad = input.Mouse.X >= PadX - 12;
                confirm = onCase;
            }
        }
        if (_row < 0 || _row >= Rows.Count) return;
        // Y on a controller, Delete on a keyboard
        bool clear = input.Keyboard.IsKeyDown(Keys.Delete) || input.PageUp && !input.Keyboard.IsKeyDown(Keys.PageUp);
        if (clear && Rows[_row] is Line l)
        {
            _say = !l.Bind.CanSet(!_pad) ? Fixed(l.Bind) : Clear(l.Bind) ?? "Cleared.";
            Again();
            _calm = true;
        }
        else if (confirm) Confirm();
    }

    private static string Fixed(Bind b) => b.Note != "" ? b.Note : "This one cannot be changed.";

    private string Clear(Bind b)
    {
        if (!_pad || extras.For(b.Id) == null) return b.Set(!_pad, "");
        extras.Give(b.Id, null);    // its extra button first
        return null;
    }

    private void Confirm()
    {
        switch (Rows[_row])
        {
            case Reset when !_sure:
                (_sure, _say) = (true, "Once more to put Triforge's own keys and buttons back. Your mods' keys stay.");
                break;
            case Reset:
                defaults();
                Again();
                (_sure, _say, _calm) = (false, "Done.", true);
                break;
            case Line l when !l.Bind.CanSet(!_pad):
                _say = Fixed(l.Bind);
                break;
            case Line:
                Game.Controls.StartListening();
                AndroidKeys.TakePressed();
                Mouse.Read();
                (_left, _say) = (Listening, "");
                _together.Clear();
                _before.Clear();
                if (Bound.HoldsTogether) _before.UnionWith(EngineBinds.HeldNow(!_pad));
                break;
        }
    }

    private Bind Bound => ((Line)Rows[_row]).Bind;

    // Several held together: each joins while the others are down, all are taken when one is let go.
    private void ListenTogether(ControlInput got)
    {
        var held = EngineBinds.HeldNow(!_pad);
        _before.IntersectWith(held);
        if (_together.Any(w => !held.Contains(w))) { Take(); return; }
        foreach (string w in held)
            if (!_before.Contains(w) && !_together.Contains(w) && _together.Count < 4) _together.Add(w);
        if (_together.Count > 0) return;
        if (got != null && got.IsKeyboard == _pad) _say = _pad ? "Press buttons on the controller." : "Press keys.";
        else if (Mouse.Pressed() != null) _say = "This one only takes keys, not the mouse.";
        if (--_left <= 0) Stop("Nothing changed.");
    }

    private void Take()
    {
        var bind = Bound;
        bool quit = bind is QuitBind;
        string Name(string w) => Words.Show(w, !_pad);
        if (!_pad && _together.FirstOrDefault(w => BindList.Reserved(w) != null) is { } kept) { Stop($"{Name(kept)} is Triforge's {BindList.Reserved(kept)}. Choose others."); return; }
        if (quit && _together.Count == 1) { Stop($"{Name(_together[0])} alone would quit too easily: hold two to four together."); return; }
        var other = _binds.FirstOrDefault(b => b.HoldsTogether && b.Id != bind.Id);
        if (other != null && _together.ToHashSet().SetEquals(other.Get(!_pad).Split(" + "))) { Stop($"{other.Name} has these already."); return; }
        string told = bind.Set(!_pad, EngineBinds.Together(_together));
        Again();
        var with = BindList.Conflicts(bind, !_pad, _binds.Where(b => b.Id != bind.Id).ToList());
        Stop(with.Count > 0 ? "Also used by: " + string.Join(", ", with) : told ?? "Changed.");
    }

    private void Listen()
    {
        var bind = Bound;
        var got = Game.Controls.Listen();
        Mouse.Read();
        string word = got != null ? Words.From(got) : null, wait = null;
        bool keyboard = got?.IsKeyboard ?? true;
        int? extra = AndroidKeys.TakePressed();
        if (got?.Key == Keys.Escape) { Stop("Nothing changed."); return; }
        if (bind is QuitBind && extra != null) { _say = "This one only takes the usual buttons."; return; }
        if (bind.HoldsTogether && extra == null) { ListenTogether(got); return; }
        if (extra is { } code) (word, keyboard) = (Words.OfExtra(code), false);
        else if (got == null && Mouse.Pressed() is { } click) word = click;

        if (word == null) { if (--_left <= 0) Stop("Nothing changed."); return; }
        if (keyboard == _pad) wait = _pad ? "Press a button on the controller." : "Press a key or a mouse button.";
        else if (keyboard && BindList.Reserved(word) is { } what) wait = $"{Words.Show(word, true)} is Triforge's {what}. Press another.";
        else if (Mouse.Is(word) && !bind.TakesMouse) wait = "This one only takes keys, not the mouse.";
        else if (word.StartsWith("Wheel") && bind is TurboBind { WhileHeld: true }) wait = "The wheel cannot be held. Press another.";
        else if (extra != null && !bind.TakesExtra && Extras.ActsAs(bind) == null) wait = "Give this a usual button first: an extra one then does the same.";
        if (wait != null) { _say = wait; return; }

        string told;
        if (extra is { } c && !bind.TakesExtra) { extras.Give(bind.Id, c); told = $"{Extras.NameOf(c)} does it too."; }
        else told = bind.Set(!_pad, word);
        Again();
        var with = BindList.Conflicts(bind, !_pad, _binds.Where(b => b.Id != bind.Id).ToList());
        Stop(with.Count > 0 ? "Also used by: " + string.Join(", ", with) : told ?? "Changed.");
    }

    private void Stop(string say) => (_left, _calm, _say) = (0, true, say);

    // ---------------------------------------------------------------- drawing

    private float KeyX => _list.X + _list.Width * 0.46f;
    private float PadX => _list.X + _list.Width * 0.73f;

    private string Shown(Bind b, bool keyboard)
    {
        string own = string.Join(" + ", b.Get(keyboard).Split(" + ").Select(w => Words.Show(w, keyboard)));
        return !keyboard && extras.For(b.Id) is { } c ? $"{own}, {Extras.NameOf(c)}" : own;
    }

    public override void Draw(UiPainter p)
    {
        float s = p.S, margin = 40 * s;
        p.Background();
        p.Text("Keybinds", margin, 22 * s, UiTheme.Gold, UiTextSize.Title);
        bool clash = _binds.Any(b => !b.Hidden && (BindList.Conflicts(b, true, _binds).Count > 0 || BindList.Conflicts(b, false, _binds).Count > 0));
        p.TextRight(clash ? "Conflicts found" : "No conflicts", p.Width - margin, 34 * s, clash ? UiTheme.Bad : UiTheme.Ok);

        _height = p.LineHeight(UiTextSize.Normal) + 14 * s;
        float top = 74 * s, foot = p.Height - 112 * s, head = p.LineHeight(UiTextSize.Normal) + 12 * s;
        _list = new Rectangle((int)margin, (int)(top + head + 4 * s), (int)(p.Width - 2 * margin), 0);
        _list.Height = (int)(foot - _list.Y);
        int bar = (int)(14 * s), line = Math.Max(1, (int)(2 * s));
        p.Fill(new Rectangle(_list.X, (int)top, _list.Width - bar, (int)head), UiTheme.RowSel);
        p.Text("Action", _list.X + 14 * s, top + 6 * s, UiTheme.GoldLight);
        p.Text("KB&M", KeyX, top + 6 * s, UiTheme.GoldLight);
        p.Text("Controller", PadX, top + 6 * s, UiTheme.GoldLight);

        Clamp();
        p.Clip(_list);
        for (int i = 0; i < Rows.Count; i++)
        {
            float y = _list.Y + i * _height - _scroll;
            if (y > _list.Bottom || y + _height < _list.Y) continue;
            DrawRow(p, Rows[i], i == _row, new Rectangle(_list.X, (int)y, _list.Width - bar, (int)(_height - 3 * s)));
        }
        p.Clip(null);
        foreach (float x in new[] { KeyX, PadX })
            p.Fill(new Rectangle((int)(x - 14 * s), (int)top, line, (int)(_list.Bottom - top)), UiTheme.SectionLine);
        float all = Rows.Count * _height;
        if (all > _list.Height)
        {
            int w = (int)(5 * s);
            p.Fill(new Rectangle(_list.Right - w, _list.Y, w, _list.Height), UiTheme.ScrollTrack);
            p.Fill(new Rectangle(_list.Right - w, _list.Y + (int)(_scroll / all * _list.Height), w, (int)(_list.Height * _list.Height / all)), UiTheme.Scroll);
        }

        var (text, color) = Help();
        p.Text(p.Ellipsis(text, p.Width - 2 * margin, UiTextSize.Normal), margin, foot + 14 * s, color);
        string K(string name) => Game.Texts.Engine["keys." + name].Text;
        float hx = margin, hy = p.Height - 40 * s;
        if (_left > 0) { p.Text("Waiting for a press...", hx, hy, UiTheme.Dim, UiTextSize.Small); return; }
        hx += p.Hints(hx, hy, (K("updown"), "Choose"), (K("leftright"), "Column"), (K("confirm"), "Change"));
        hx += p.GameButton(Triforge.Api.Buttons.Y, hx, hy + p.LineHeight(UiTextSize.Small) / 2) + 6 * s;
        hx += p.Text("Clear", hx, hy, UiTheme.Dim, UiTextSize.Small) + 20 * s;
        p.Hints(hx, hy, (K("back"), "Close"));
    }

    private void DrawRow(UiPainter p, Row row, bool on, Rectangle box)
    {
        float s = p.S, ty = box.Y + 5 * s;
        if (row is Title t) { p.Text(t.Text, box.X + 2 * s, ty, UiTheme.Gold); return; }
        p.Fill(box, on ? UiTheme.RowSel : UiTheme.Row);
        float x = box.X + 14 * s;
        if (row is Reset) { p.Text("Put everything back to Triforge's defaults", x, ty, on ? UiTheme.GoldLight : UiTheme.Dim); return; }
        var b = ((Line)row).Bind;
        p.Text(p.Ellipsis(b.Name, KeyX - x - 24 * s, UiTextSize.Normal), x, ty, on ? UiTheme.GoldLight : UiTheme.Text);
        foreach (bool pad in new[] { false, true })
        {
            float cx = pad ? PadX : KeyX, cw = (pad ? box.Right : PadX - 14 * s) - cx;
            bool here = on && pad == _pad, clash = BindList.Conflicts(b, !pad, _binds).Count > 0;
            if (here) p.RoundFrame(new Rectangle((int)(cx - 8 * s), box.Y + (int)(2 * s), (int)cw, box.Height - (int)(4 * s)), UiTheme.Gold, 4 * s);
            string shown = here && _left > 0 ? "Press..." : Shown(b, !pad) is { Length: > 0 } v ? v : b.CanSet(!pad) ? "-" : "";
            p.Text(p.Ellipsis(shown + (clash ? "  !" : ""), cw - 18 * s, UiTextSize.Normal), cx, ty, clash ? UiTheme.Bad : b.CanSet(!pad) ? UiTheme.Text : UiTheme.Dim);
        }
    }

    // the line under the list: what just happened, else what is to know of the chosen row
    private (string, Color) Help()
    {
        if (_say != "") return (_say, UiTheme.Gold);
        if (_left > 0 && Bound.HoldsTogether)
            return (_together.Count > 0 ? string.Join(" + ", _together.Select(w => Words.Show(w, !_pad))) + "  (let go to keep)"
                : (_pad ? "Hold the buttons together" : "Hold the keys together") + (Bound is QuitBind ? ", two to four, then let go. Esc cancels." : ", or press just one, then let go. Esc cancels."), UiTheme.Gold);
        if (_left > 0) return (_pad ? "Press the new button on the controller. Esc cancels." : "Press the new key or mouse button. Esc cancels.", UiTheme.Gold);
        if (_row < 0 || _row >= Rows.Count || Rows[_row] is not Line l) return ("", UiTheme.Dim);
        if (_pad && extras.For(l.Bind.Id) != null && AndroidKeys.Current is { CanAct: false }) return ("Its extra button does not work on this version of Triforge.", UiTheme.Bad);
        var with = BindList.Conflicts(l.Bind, !_pad, _binds);
        return with.Count > 0 ? ("Also used by: " + string.Join(", ", with), UiTheme.Bad) : (l.Bind.Note, UiTheme.HelpText);
    }
}
