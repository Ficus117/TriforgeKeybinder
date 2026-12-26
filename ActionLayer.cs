using Triforge.Api;
using Buttons = Triforge.Api.Buttons;

namespace KeybindManager;

/// <summary>What the layer asks of the game.</summary>
internal interface IWorld
{
    /// <summary>Link walks about (not a menu, a text, the title).</summary>
    bool Playing { get; }
    /// <summary>A game file is played (not the title, the game files, the opening scenes).</summary>
    bool InFile { get; }
    bool InText { get; }
    bool Carrying { get; }
    bool Swimming { get; }
    /// <summary>The sword is out.</summary>
    bool Swinging { get; }
    /// <summary>What the game's A would do to what Link faces: an action's id; "dash" when there is nothing.</summary>
    string Faces();
    /// <summary>Someone near could answer.</summary>
    bool Company { get; }
    /// <summary>The coming frame, A does nothing to Link himself: only people and things near him hear it.</summary>
    void OnlyOthers();
    /// <summary>Someone or something answered in the frame just run.</summary>
    bool Answered { get; }
    /// <summary>Notes how things are, before asking <see cref="Answered"/>.</summary>
    void Note();
}

/// <summary>
/// Plays the actions: from the inputs held, the console's buttons the game gets. An input can have several actions: the
/// ones about what Link faces go first, when they apply; else the other one (a sign is read, a pot lifted, else the sword).
/// </summary>
internal sealed class ActionLayer(IWorld world, Func<string, bool, string> wordOf, Func<string, bool, bool> held)
{
    private const Buttons Directions = Buttons.Up | Buttons.Down | Buttons.Left | Buttons.Right;

    private sealed class Press
    {
        public Buttons Out;          // held for the game as long as the input is
        public Buttons Pending;      // to give next, after a frame without it when the game already has it
        public List<GameAction> Asking;    // A was given to people and things: these are left if nobody answers
        public bool Up, Given;
        public int Asked;            // frames since the A: the game acts on a button one frame after it gets it
    }

    private readonly Dictionary<(string Word, bool Keyboard), Press> _presses = new();
    private readonly HashSet<(string, bool)> _stale = new();
    private Buttons _sent;
    private bool _first = true;

    /// <summary>The next frame comes after a screen or a pause: what is held was not pressed for the game.</summary>
    public void Resume() => _first = true;

    /// <summary>The console's buttons for the coming frame. others: held by something else than the inputs (the touch screen, a test).</summary>
    public Buttons Step(Buttons others)
    {
        var groups = new Dictionary<(string, bool), List<GameAction>>();
        foreach (var a in GameAction.All)
            foreach (bool keyboard in new[] { true, false })
                if (wordOf(a.Id, keyboard) is { Length: > 0 } w)
                {
                    if (!groups.TryGetValue((w, keyboard), out var l)) groups[(w, keyboard)] = l = new();
                    l.Add(a);
                }

        if (_first) { _presses.Clear(); _stale.Clear(); }
        foreach (var (input, actions) in groups)
        {
            bool down = held(input.Item1, input.Item2);
            if (_first && down) _stale.Add(input);
            if (!down) _stale.Remove(input);
            if (_stale.Contains(input)) continue;
            if (_presses.TryGetValue(input, out var p)) p.Up = !down;
            else if (down) _presses[input] = Start(actions);
        }
        foreach (var input in _presses.Keys.Where(k => !groups.ContainsKey(k)).ToList()) _presses[input].Up = true;    // given another meanwhile
        _first = false;

        var bits = others;
        var gap = Buttons.None;
        foreach (var (input, p) in _presses.ToList())
        {
            if (p.Asking != null && p.Asked == 2)
            {
                if (!world.Answered) { p.Out = 0; p.Pending = Other(p.Asking); }
                p.Asking = null;
            }
            if (p.Pending != 0)
            {
                if ((_sent & p.Pending) != 0) { gap |= p.Pending; continue; }    // the game must see it let go first
                (p.Out, p.Pending, p.Given) = (p.Pending, 0, false);
            }
            if (p.Up && p.Given && p.Asking == null) { _presses.Remove(input); continue; }    // (a tap shorter than all this is given all the same)
            if (p.Asking != null && p.Asked++ == 1) { world.Note(); world.OnlyOthers(); }
            bits |= p.Out;
            p.Given = true;
        }
        _sent = bits & ~gap;
        return _sent;
    }

    private Press Start(List<GameAction> actions)
    {
        if (!world.Playing)
        {
            var menu = actions.Where(a => a.Kind == ActKind.Menu).ToList();
            var give = Buttons.None;
            if (menu.Count > 0) foreach (var a in menu) give |= a.Button;
            else foreach (var a in actions) if (a.Kind == ActKind.Always && a.Id is not ("slash" or "dash") || a.Kind == ActKind.Facing && world.InText && a.Id != "swim") give |= a.Button;
            return new Press { Pending = give };
        }
        bool Has(string id) => actions.Any(a => a.Id == id);
        if (world.Carrying) return new Press { Pending = Has("lift") ? Buttons.A : Other(actions, "dash") };
        if (world.Swimming) return new Press { Pending = Has("swim") ? Buttons.A : Other(actions, "dash") };
        if (!actions.Any(a => a.Kind == ActKind.Facing || a.Id == "dash")) return new Press { Pending = Other(actions) };

        if (world.Swinging && !Has("dash") && Other(actions) == Buttons.B) return new Press { Pending = Buttons.B };    // swing after swing

        string faces = world.Faces();
        if (faces != "dash" && Has(faces)) return new Press { Pending = Buttons.A };
        if (faces == "dash" && Has("talk") && Has("dash")) return new Press { Pending = Buttons.A };    // the game's own A: both at once
        var left = faces == "dash" ? actions : actions.Where(a => a.Id != "dash").ToList();    // (the dash is the game's A when there is nothing there)
        if ((Has("talk") || Has("grab")) && world.Company && (_sent & Buttons.A) == 0) return new Press { Out = Buttons.A, Asking = left };
        return new Press { Pending = Other(left) };
    }

    // The action that needs nothing before Link: the first one of the list.
    private static Buttons Other(List<GameAction> actions, string but = null) => actions.FirstOrDefault(a => a.Kind == ActKind.Always && a.Id != but)?.Button ?? Buttons.None;

    public static Buttons OnlyDirections(Buttons b) => b & Directions;
}
