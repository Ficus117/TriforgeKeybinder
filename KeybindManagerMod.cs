using System.Reflection;
using Triforge.Api;

namespace KeybindManager;

/// <summary>
/// Every key and button in one place, Triforge's and the mods': what each does, which ones clash, and a new one for any.
/// The buttons Triforge does not know (a controller's Home, Back...) can be given an action too.
/// </summary>
public sealed class KeybindManagerMod : Mod
{
    public override string Id => "KeybindManager";
    public override string Name => "Keybind Manager";
    public override Version Version => new(0, 4, 3);
    public override string Author => "Ficus117";
    public override string Description =>
        "Give each action its own key and button: swing, dash, talk, read, lift, grab and more, each set apart from the others.\n" +
        "\n" +
        "- One table with three columns: the action, its key or mouse button, its controller button. Open it from Options > Controls > Keybinds.\n" +
        "- One button can do several things. Put swing, read, talk and lift together: Link does what fits what he faces, and swings when nothing does.\n" +
        "- Two actions that clash are shown in red, with the name of the other one.\n" +
        "- Save and quit and the pause menu are in the table too. Each can take several buttons held together.\n" +
        "- Turbo has two lines, one to hold and one to turn on and off. Use either or both, on the keyboard, the mouse or a controller.\n" +
        "- The keys of mods made to work with it are in the same table, such as Item Map and Checklist and Cheats.\n" +
        "- A button tester shows what each button of your controller sends.\n" +
        "- On Android, extra controller buttons such as Home and Back can be used.\n" +
        "\n" +
        "Your present buttons stay as they are until you change them.\n" +
        "\n" +
        "GOOD TO KNOW\n" +
        "- It takes the place of Change buttons and Turbo key in Options > Controls. Turbo speed stays there.\n" +
        "- Mouse buttons work on computers only, and not for moving, the pause menu or Save and quit.\n" +
        "- Mods that do not work with it are not listed, and their keys are not checked.\n" +
        "- Some controllers' back paddles only copy another button. No mod can tell the two apart; the button tester shows which yours do.";

    private BindList _list;
    private Extras _extras;
    private IReadOnlyList<Bind> _binds = Array.Empty<Bind>();
    private int _wait;
    private bool _told, _failed, _first;
    private Action<InputArgs> _play;
    private ActionLayer _layer;
    private Turbo _turbo;
    private World _world;
    private bool _inFile;
    private long _last;

    public override void LoadServer(ModServer server) { }

    public override void Load(ModContext context)
    {
        bool actions = EngineBinds.Works && World.Works;
        if (actions && Turbo.Works) (_turbo = new Turbo(context.Settings)).Start();
        _list = new BindList(context.Settings, Id, actions, _turbo);
        _extras = new Extras(context.Settings, () => _binds);
        var own = context.Settings;
        ManagerScreen Screen() => new(Refresh, _extras, () => { EngineBinds.Defaults(own); _turbo?.Defaults(); });
        context.AddMenu("Keybinds", Screen);
        if (actions)
        {
            ControlsLine.Put(() => Game.Ui.Screens.Open(Screen()), _turbo != null, Log);
            EngineBinds.Start(own);
            EngineBinds.TakeMenus(own);
            _layer = new ActionLayer(_world = new World(), (id, keyboard) => own.Get($"act.{id}.{(keyboard ? "key" : "pad")}", ""), Words.Held);
            Game.Events.Input.Read.Subscribe(_play = Play);
        }
        else Log("This version of Triforge keeps its buttons to itself: its actions cannot be bound one by one.");
        context.AddMenu("Button tester", () => new TesterScreen(new Devices(), Log));
        Game.Ui.Hud.Add(_ => Watch());
    }

    public override void PostLoad(ModContext context)
    {
        Refresh();
        if (_layer != null && !(_first = FirstInLine.Put(Game.Events.Input.Read, _play)))
            Log("This version of Triforge does not let this mod read the buttons before the others.");
    }

    private IReadOnlyList<Bind> Refresh() => _binds = _list.Read(LoadedMods());

    // Triforge has no public list of the mods: read by name. A version without it leaves Triforge's own keys, and a line in the log.
    private IEnumerable<Mod> LoadedMods()
    {
        if (typeof(Mod).Assembly.GetType("Triforge.Modding.ModLoader")?.GetProperty("Loaded", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null) is IEnumerable<Mod> mods)
            return mods.ToList();
        if (!_told) Log("The other mods cannot be listed on this version of Triforge.");
        _told = true;
        return Array.Empty<Mod>();
    }

    // Before each frame of the game: the buttons it gets come from the actions. The directions stay Triforge's (a stick too),
    // and so does what comes from elsewhere (the buttons on a touch screen, other mods).
    private void Play(InputArgs e)
    {
        if (_failed) return;
        try
        {
            long now = Environment.TickCount64;
            if (now - _last > 200) _turbo?.Resume();
            if (now - _last > 200) _layer.Resume();    // a screen was open, or the game was not running
            _last = now;
            bool inFile = _world.InFile;
            if (_inFile && !inFile) _layer.Resume();    // back at the title or the game files: what is still held was for the game left
            _inFile = inFile;
            Mouse.Read();
            Speed();
            var given = e.Held;
            var player = Game.Controls.Held;
            // What Triforge, or a mod before this one, took out stays out: L + R + Start + Select saves and quits, Start alone
            // of them must not open the item menu.
            var taken = player & ~given;
            e.Held = _layer.Step(ActionLayer.OnlyDirections(given) | given & ~player | given & EngineBinds.Touch) & ~taken;
            // Before a file is played, Triforge presses Start by itself to pass the title after a save and quit, the player's
            // own Start still held: its buttons go through as they are.
            if (!inFile) e.Held |= given;
        }
        catch (Exception ex)
        {
            _failed = true;
            Log("The actions stopped, Triforge's own twelve buttons are back: " + ex);
        }
    }

    private void Speed()
    {
        try { _turbo?.Step(); }
        catch (Exception ex)
        {
            Log("The turbo's keys stopped, Triforge's own is back: " + ex);
            _turbo.Stop();
            _turbo = null;
        }
    }

    // Android's view can come late, or change.
    private void Watch()
    {
        if (!OperatingSystem.IsAndroid() || --_wait > 0) return;
        _wait = 60;
        AndroidKeys.Ensure(AndroidKeys.CurrentActivity(), _extras, Log);
    }
}
