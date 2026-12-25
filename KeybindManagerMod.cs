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
    public override Version Version => new(0, 2, 0);
    public override string Author => "Ficus117";
    public override string Description => "Shows every key and button in one list, Triforge's and your mods', warns when two clash and lets you change them. Gives an action to extra controller buttons (Home, Back) on Android.";

    private BindList _list;
    private Extras _extras;
    private IReadOnlyList<Bind> _binds = Array.Empty<Bind>();
    private int _wait;
    private bool _told;

    public override void LoadServer(ModServer server) { }

    public override void Load(ModContext context)
    {
        _list = new BindList(context.Settings, Id);
        _extras = new Extras(context.Settings, () => _binds);
        context.AddMenu("Keys and buttons", () => new ManagerScreen(Refresh, _extras));
        context.AddMenu("Button tester", () => new TesterScreen(new Devices(), Log));
        Game.Ui.Hud.Add(_ => Watch());
    }

    public override void PostLoad(ModContext context) => Refresh();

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

    // Android's view can come late, or change.
    private void Watch()
    {
        if (!OperatingSystem.IsAndroid() || --_wait > 0) return;
        _wait = 60;
        AndroidKeys.Ensure(AndroidKeys.CurrentActivity(), _extras, Log);
    }
}
