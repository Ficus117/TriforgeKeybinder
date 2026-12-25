using System.Reflection;
using Triforge.Api;

namespace KeybindManager;

/// <summary>
/// The buttons have to be the actions' before any other mod looks at them: a mod that takes a press for itself (an item
/// menu of its own on Start) takes it out, and nothing may put it back. Triforge asks the mods in the order they loaded and has
/// no way to be first: its list is reached by name.
/// </summary>
internal static class FirstInLine
{
    public static bool Put<T>(GameEvent<T> e, Action<T> handler)
    {
        const BindingFlags any = BindingFlags.NonPublic | BindingFlags.Instance;
        var snapshot = typeof(GameEvent<T>).GetField("_snapshot", any);
        if (typeof(GameEvent<T>).GetField("_handlers", any)?.GetValue(e) is not List<Action<T>> list || snapshot?.FieldType != typeof(Action<T>[]) || !list.Remove(handler)) return false;
        list.Insert(0, handler);
        snapshot.SetValue(e, list.ToArray());
        return true;
    }
}
