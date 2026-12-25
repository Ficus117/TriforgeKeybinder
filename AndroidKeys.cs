using System.Reflection;

namespace KeybindManager;

/// <summary>
/// Android's key events, listened to on the game's view before the game reads them. An extra button with an action is
/// replaced by the button or key of that action, given to the same view: the game, its menus and every mod then see that
/// one. Everything else is left as it is. A mod is built with no Android library, so all is reached by name.
/// </summary>
internal sealed class AndroidKeys
{
    private const int Gamepad = 0x401, Joystick = 0x1000010;
    internal static Type Keyboard = typeof(Microsoft.Xna.Framework.Input.Keyboard);
    private static AndroidKeys s_current;
    private static bool s_failed;

    private readonly object _view;
    private readonly EventInfo _event;
    private readonly Action<string> _log;
    private readonly Extras _extras;
    private Delegate _handler;
    private readonly HashSet<(string, string)> _held = new(), _tapped = new();
    private readonly Dictionary<int, (int Code, bool Pad)> _acting = new();
    private readonly HashSet<int> _down = new();
    private int? _pressed;
    private bool _canAct = true;

    public static bool IsDown(int code)
    {
        if (s_current is not { } k || Environment.TickCount64 < QuietUntil) return false;
        lock (k._held) return k._down.Contains(code);
    }

    /// <summary>The extra button pressed since the last call, or null.</summary>
    public static int? TakePressed()
    {
        if (s_current is not { } k) return null;
        lock (k._held) { var p = k._pressed; k._pressed = null; return p; }
    }

    /// <summary>The one listening, or null (not on Android, or not possible).</summary>
    public static AndroidKeys Current => s_current;
    /// <summary>Until then (Environment.TickCount64) the extra buttons do nothing: the tester is open.</summary>
    public static long QuietUntil { get; set; }
    /// <summary>Replacing a button failed: it is only listened to.</summary>
    public bool CanAct => _canAct;

    private AndroidKeys(object view, EventInfo e, Extras extras, Action<string> log) { _view = view; _event = e; _extras = extras; _log = log; }

    /// <summary>The game's activity (MonoGame's Game.Activity, only on Android), or null.</summary>
    public static object CurrentActivity() =>
        typeof(Microsoft.Xna.Framework.Game).GetProperty("Activity", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);

    /// <summary>Listens to the view that has the focus, if not done already. Call it now and then: the view can change.</summary>
    public static void Ensure(object activity, Extras extras, Action<string> log)
    {
        if (s_failed || activity == null) return;
        try
        {
            object view = Get(activity, "CurrentFocus");
            if (view == null || ReferenceEquals(view, s_current?._view) || view.Equals(s_current?._view)) return;
            s_current?.Stop();
            s_current = null;
            var e = view.GetType().GetEvent("KeyPress") ?? throw new MissingMemberException(view.GetType().Name, "KeyPress");
            var keys = new AndroidKeys(view, e, extras, log);
            keys._handler = typeof(AndroidKeys).GetMethod(nameof(OnKey), BindingFlags.NonPublic | BindingFlags.Instance)
                .MakeGenericMethod(e.EventHandlerType.GetGenericArguments()[0]).CreateDelegate(e.EventHandlerType, keys);
            e.AddEventHandler(view, keys._handler);
            s_current = keys;
        }
        catch (Exception ex) { s_failed = true; log("Android's key events cannot be read: " + ex.Message); }
    }

    private void Stop()
    {
        try { _event.RemoveEventHandler(_view, _handler); }
        catch (Exception) { }
    }

    private static object Get(object o, string name) => o?.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.FlattenHierarchy)?.GetValue(o);

    private void OnKey<T>(object sender, T args)
    {
        var handled = typeof(T).GetProperty("Handled");
        handled.SetValue(args, false);    // the game reads it as ever
        try
        {
            object e = Get(args, "Event");
            if (e == null) return;
            object code = Get(e, "KeyCode");
            int number = Convert.ToInt32(code), source = Convert.ToInt32(Get(e, "Source")) | Convert.ToInt32(Get(Get(e, "Device"), "Sources") ?? 0);
            bool pad = (source & Gamepad) == Gamepad || (source & Joystick) == Joystick;
            string action = Get(e, "Action")?.ToString(), device = Get(Get(e, "Device"), "Name") as string;
            Note((string.IsNullOrEmpty(device) ? "Unknown device" : device, $"{code} (key {number}, scan {Get(e, "ScanCode")})"), action);
            if (!pad || !Extras.IsExtra(number)) return;
            lock (_held)
            {
                if (action == "Down") { if (_down.Add(number)) _pressed = number; }
                else if (action == "Up") _down.Remove(number);
            }
            if (_extras.IsUsed(Words.OfExtra(number))) { handled.SetValue(args, true); return; }    // the actions read it themselves
            if (action == "Down")
            {
                if (_acting.ContainsKey(number)) { handled.SetValue(args, true); return; }    // held: Android says it again
                if (!_canAct || Environment.TickCount64 < QuietUntil || _extras.ActsAs(number) is not { } a) return;
                Send(e, a, true);
                _acting[number] = a;
                handled.SetValue(args, true);
            }
            else if (action == "Up" && _acting.Remove(number, out var was))
            {
                handled.SetValue(args, true);
                Send(e, was, false);
            }
        }
        catch (Exception ex)
        {
            _canAct = false;
            _log("An extra button could not be given its action: " + (ex.InnerException ?? ex));
        }
    }

    // The view gets the action's own button, as if from the same controller.
    private void Send(object like, (int Code, bool Pad) a, bool down)
    {
        if (!a.Pad)
        {
            // MonoGame's view only takes keys from a real keyboard: its own list of held keys is told
            var tell = Keyboard.GetMethod(down ? "KeyDown" : "KeyUp", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static)
                ?? throw new MissingMethodException("Keyboard", "KeyDown");
            tell.Invoke(null, new[] { Enum.ToObject(tell.GetParameters()[0].ParameterType, a.Code) });
            return;
        }
        var type = like.GetType();
        var make = type.GetConstructors().First(c => c.GetParameters() is { Length: 10 } p && p[0].ParameterType == typeof(long));
        var ps = make.GetParameters();
        object As(int i, object v) => ps[i].ParameterType.IsEnum ? Enum.ToObject(ps[i].ParameterType, v) : Convert.ChangeType(v, ps[i].ParameterType);
        long time = Convert.ToInt64(Get(like, "EventTime"));
        // down time, event time, action (0 down, 1 up), key, repeat, shift..., device, scan code, flags, source
        object e = make.Invoke(new[] { As(0, time), As(1, time), As(2, down ? 0 : 1), As(3, a.Code), As(4, 0), As(5, 0),
            As(6, Get(like, "DeviceId")), As(7, 0), As(8, 0), As(9, Convert.ToInt32(Get(like, "Source"))) });
        var on = _view.GetType().GetMethod(down ? "OnKeyDown" : "OnKeyUp", new[] { ps[3].ParameterType, type }) ?? throw new MissingMethodException("OnKeyDown");
        on.Invoke(_view, new[] { As(3, a.Code), e });
    }

    private void Note((string, string) signal, string action)
    {
        lock (_held)
        {
            if (action == "Down") { _held.Add(signal); _tapped.Add(signal); }
            else if (action == "Up") _held.Remove(signal);
        }
    }

    /// <summary>What is held, with what was pressed and let go since the last call.</summary>
    public void Read(HashSet<(string, string)> into)
    {
        lock (_held)
        {
            into.UnionWith(_held);
            into.UnionWith(_tapped);
            _tapped.Clear();
        }
    }
}
