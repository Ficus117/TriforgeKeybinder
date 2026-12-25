using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Triforge.Api;
using Triforge.Presentation.Ui;

namespace KeybindManager;

/// <summary>The list of every action with its key and its button: conflicts in red, a new input by pressing it.</summary>
internal sealed class ManagerScreen(Func<IReadOnlyList<Bind>> read, Extras extras) : ModHdScreen
{
    private const int Listening = 360;    // updates before it gives up

    private abstract record Row;
    private sealed record Title(string Text) : Row;
    private sealed record Action(Bind Bind) : Row;
    private sealed record Extra(int Code, string Name) : Row;
    private sealed record Choice(string Id, string Text) : Row;

    private IReadOnlyList<Bind> _binds = read();
    private List<Row> _rows;
    private int _row = -1, _left, _back, _calmFor;
    private bool _pad = Game.Controls.ConnectedControllers().Count > 0, _calm;
    private float _scroll, _height = 1;
    private Rectangle _list;
    private Extra _choosing;    // the extra button whose action is being chosen
    private string _say = "";

    private List<Row> Rows => _rows ??= Build();

    private List<Row> Build()
    {
        var rows = new List<Row>();
        if (_choosing != null)
        {
            rows.Add(new Choice("", "Nothing"));
            rows.AddRange(_binds.Where(b => b is not NotedBind && b.Scope is "" or "*").Select(b => new Choice(b.Id, $"{b.Owner}: {b.Name}")));
            return rows;
        }
        if (AndroidKeys.Current != null)
        {
            rows.Add(new Title("Extra controller buttons"));
            rows.AddRange(extras.All().Select(e => new Extra(e.Code, e.Name)));
        }
        foreach (var g in _binds.GroupBy(b => b.Owner))
        {
            rows.Add(new Title(g.Key));
            rows.AddRange(g.Select(b => new Action(b)));
        }
        return rows;
    }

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
        if (at != _row) _say = "";
        _row = at;
        Follow();
    }

    private void Follow()
    {
        if (_list.Height <= 0) return;
        float top = _row > 0 && Rows[_row - 1] is Title ? _row - 1 : _row;    // with its title
        _scroll = Math.Min(Math.Max(_scroll, (_row + 1) * _height - _list.Height), top * _height);
        _scroll = Math.Clamp(_scroll, 0, Math.Max(0, Rows.Count * _height - _list.Height));
    }

    public override void Update(UiInput input)
    {
        if (_row < 0) Move(1);
        if (_left > 0) { Listen(input); return; }
        // the press just given is not one for this screen
        if (_calm && ++_calmFor < 90 && (Game.Controls.Held != 0 || input.Keyboard.GetPressedKeyCount() > 0)) return;
        if (_calm) { (_calm, _calmFor) = (false, 0); return; }

        if (input.Back)
        {
            if (_choosing == null) { Close(); return; }
            Done();
            return;
        }
        if (input.Up) Move(-1);
        if (input.Down) Move(1);
        if (input.PrevTab) Move(-6);
        if (input.NextTab) Move(6);
        if (_choosing == null && (input.Left || input.Right)) { _pad = input.Right; _say = ""; }
        if (input.Wheel != 0) _scroll = Math.Clamp(_scroll - input.Wheel * _height * 2, 0, Math.Max(0, Rows.Count * _height - _list.Height));
        bool confirm = input.Confirm;
        if (input.Click)
        {
            confirm = false;
            int row = _list.Contains(input.Mouse) && _height > 1 ? (int)((input.Mouse.Y - _list.Y + _scroll) / _height) : -1;
            if (row >= 0 && row < Rows.Count && Rows[row] is not Title)
            {
                bool pad = _choosing == null && Rows[row] is Action && input.Mouse.X >= PadX || Rows[row] is not Action && _pad;
                confirm = row == _row && pad == _pad || _choosing != null;
                (_row, _pad, _say) = (row, pad, "");
            }
        }
        if (_row < 0 || _row >= Rows.Count) return;
        // Y on a controller, Delete on a keyboard
        bool clear = input.Keyboard.IsKeyDown(Keys.Delete) || input.PageUp && !input.Keyboard.IsKeyDown(Keys.PageUp);
        if (clear) Clear();
        else if (confirm) Confirm();
    }

    private void Confirm()
    {
        switch (Rows[_row])
        {
            case Choice c:
                extras.SetTarget(_choosing.Code, c.Id);
                Done();
                break;
            case Extra e:
                (_back, _choosing, _rows) = (_row, e, null);
                _row = Math.Max(0, Rows.FindIndex(r => r is Choice c && c.Id == extras.Target(e.Code)));
                _scroll = 0;
                Follow();
                break;
            case Action a when !a.Bind.CanSet(!_pad):
                _say = a.Bind.Note != "" ? a.Bind.Note : "This one cannot be changed.";
                break;
            case Action:
                Game.Controls.StartListening();
                _left = Listening;
                _say = "";
                break;
        }
    }

    private void Done()
    {
        (_choosing, _rows, _row, _scroll, _calm) = (null, null, _back, 0, true);
        Follow();
    }

    private void Clear()
    {
        if (Rows[_row] is Extra e) extras.SetTarget(e.Code, "");
        else if (Rows[_row] is Action a) _say = a.Bind.CanSet(!_pad) ? a.Bind.Set(!_pad, null) ?? "Cleared." : a.Bind.Note;
        Again();
        _calm = true;
    }

    private void Listen(UiInput input)
    {
        var bind = ((Action)Rows[_row]).Bind;
        var got = Game.Controls.Listen();
        if (got == null && --_left > 0) return;
        if (got?.Key == Keys.Escape) got = null;
        if (got != null && got.IsKeyboard == _pad)    // the other device: go on waiting
        {
            _say = _pad ? "Press a button on the controller. Esc cancels." : "Press a key on a keyboard. Esc cancels.";
            return;
        }
        _left = 0;
        _calm = true;
        if (got == null) { _say = "Nothing changed."; return; }
        string told = bind.Set(!_pad, got);
        Again();
        var with = BindList.Conflicts(bind, !_pad, _binds.Where(b => b.Id != bind.Id).ToList());
        _say = told ?? (with.Count > 0 ? "Also used by " + string.Join(", ", with) : "Changed.");
    }

    // ---------------------------------------------------------------- drawing

    private float KeyX => _list.X + _list.Width * 0.48f;
    private float PadX => _list.X + _list.Width * 0.74f;

    private int CountConflicts() => _binds.SelectMany(b => new[] { true, false }.Select(k => (b, k))).Count(x => BindList.Conflicts(x.b, x.k, _binds).Count > 0);

    public override void Draw(UiPainter p)
    {
        float s = p.S, margin = 40 * s;
        p.Background();
        float x = margin + p.Text(_choosing == null ? "Keys and buttons" : $"{_choosing.Name} does...", margin, 22 * s, UiTheme.Gold, UiTextSize.Title) + 24 * s;
        int clash = CountConflicts();
        if (_choosing == null)
            p.TextRight(clash == 0 ? "No conflicts" : "Conflicts found", p.Width - margin, 34 * s, clash == 0 ? UiTheme.Ok : UiTheme.Bad);

        _height = p.LineHeight(UiTextSize.Normal) + 14 * s;
        float top = 78 * s, foot = p.Height - 112 * s;
        _list = new Rectangle((int)margin, (int)(top + p.LineHeight(UiTextSize.Small) + 8 * s), (int)(p.Width - 2 * margin), 0);
        _list.Height = (int)(foot - _list.Y);
        if (_choosing == null)
        {
            p.Text("Keyboard", KeyX, top, _pad ? UiTheme.Dim : UiTheme.Gold, UiTextSize.Small);
            p.Text("Controller", PadX, top, _pad ? UiTheme.Gold : UiTheme.Dim, UiTextSize.Small);
        }
        Follow2();
        p.Clip(_list);
        for (int i = 0; i < Rows.Count; i++)
        {
            float y = _list.Y + i * _height - _scroll;
            if (y > _list.Bottom || y + _height < _list.Y) continue;
            DrawRow(p, Rows[i], i == _row, new Rectangle(_list.X, (int)y, _list.Width - (int)(14 * s), (int)(_height - 4 * s)));
        }
        p.Clip(null);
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
        x = margin;
        float hy = p.Height - 40 * s;
        if (_left > 0) { p.Text("Waiting for a press...", x, hy, UiTheme.Dim, UiTextSize.Small); return; }
        x += p.Hints(x, hy, (K("updown"), "Choose"), (K("confirm"), _choosing != null ? "Give this" : "Change"));
        if (_choosing == null)
        {
            x += p.GameButton(Triforge.Api.Buttons.Y, x, hy + p.LineHeight(UiTextSize.Small) / 2) + 6 * s;
            x += p.Text("Clear", x, hy, UiTheme.Dim, UiTextSize.Small) + 20 * s;
        }
        p.Hints(x, hy, (K("back"), _choosing != null ? "Cancel" : "Close"));
    }

    // (the window may have changed size)
    private void Follow2() => _scroll = Math.Clamp(_scroll, 0, Math.Max(0, Rows.Count * _height - _list.Height));

    private void DrawRow(UiPainter p, Row row, bool on, Rectangle box)
    {
        float s = p.S, ty = box.Y + 5 * s;
        if (row is Title t) { p.Text(t.Text, box.X, ty, UiTheme.Gold); return; }
        p.Round(box, on ? UiTheme.RowSel : UiTheme.Row, 5 * s);
        float x = box.X + 14 * s;
        switch (row)
        {
            case Choice c:
                p.Text(c.Text, x, ty, on ? UiTheme.GoldLight : UiTheme.Text);
                if (extras.Target(_choosing.Code) == c.Id) p.Check(new Vector2(box.Right - 20 * s, box.Center.Y), 9 * s, UiTheme.Ok);
                break;
            case Extra e:
                p.Text(e.Name, x, ty, on ? UiTheme.GoldLight : UiTheme.Text);
                var target = _binds.FirstOrDefault(b => b.Id == extras.Target(e.Code));
                p.Text(p.Ellipsis(target == null ? "Nothing" : $"{target.Owner}: {target.Name}", box.Right - KeyX - 14 * s, UiTextSize.Normal), KeyX, ty, target == null ? UiTheme.Dim : UiTheme.Text);
                break;
            case Action a:
                p.Text(p.Ellipsis(a.Bind.Name, KeyX - x - 10 * s, UiTextSize.Normal), x, ty, on ? UiTheme.GoldLight : UiTheme.Text);
                foreach (bool pad in new[] { false, true })
                {
                    float cx = pad ? PadX : KeyX, cw = _list.Width * 0.24f;
                    bool here = on && pad == _pad, clash = BindList.Conflicts(a.Bind, !pad, _binds).Count > 0;
                    if (here) p.RoundFrame(new Rectangle((int)(cx - 10 * s), box.Y + (int)(2 * s), (int)cw, box.Height - (int)(4 * s)), UiTheme.Gold, 4 * s);
                    string shown = here && _left > 0 ? "Press..." : a.Bind.Show(!pad) is { Length: > 0 } v ? v : a.Bind.CanSet(!pad) ? "-" : "";
                    p.Text(p.Ellipsis(shown + (clash ? "  !" : ""), cw - 20 * s, UiTextSize.Normal), cx, ty, clash ? UiTheme.Bad : a.Bind.CanSet(!pad) ? UiTheme.Text : UiTheme.Dim);
                }
                break;
        }
    }

    // the line under the list: what just happened, else what is to know of the chosen row
    private (string, Color) Help()
    {
        if (_left > 0) return (_say != "" ? _say : _pad ? "Press the new button on the controller. Esc cancels." : "Press the new key. Esc cancels.", UiTheme.Gold);
        if (_say != "") return (_say, UiTheme.Gold);
        if (_row < 0 || _row >= Rows.Count) return ("", UiTheme.Dim);
        switch (Rows[_row])
        {
            case Extra e when AndroidKeys.Current is { CanAct: false }:
                return ("Extra buttons do not work on this version of Triforge.", UiTheme.Bad);
            case Extra e when extras.Target(e.Code) != "" && extras.ActsAs(e.Code) == null:
                return ("That action has no key or button this one can stand for. Give it one below.", UiTheme.Bad);
            case Extra:
                return ("Choose what this button does. It follows the action's own button.", UiTheme.HelpText);
            case Action a:
                var with = BindList.Conflicts(a.Bind, !_pad, _binds);
                return with.Count > 0 ? ("Also used by " + string.Join(", ", with), UiTheme.Bad) : (a.Bind.Note, UiTheme.HelpText);
            default:
                return ("", UiTheme.Dim);
        }
    }
}
