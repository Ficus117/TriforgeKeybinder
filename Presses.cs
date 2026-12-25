namespace KeybindManager;

public enum Verdict { Waiting, Known, Extra, Key }

/// <summary>One press noticed: what sent it, and whether Triforge has a button for it.</summary>
public sealed class Press
{
    public string Device { get; init; }
    public string Signal { get; init; }
    /// <summary>The button Triforge saw at the same time (Known).</summary>
    public string As { get; set; }
    public Verdict Verdict { get; set; }
    public int Times { get; set; } = 1;
    internal int At;
}

/// <summary>What is held at one moment: Triforge's own buttons, the devices' raw signals (device, signal), the keys.</summary>
public sealed record Snapshot(IReadOnlySet<string> Buttons, IReadOnlySet<(string Device, string Signal)> Raw, IReadOnlySet<string> Keys);

/// <summary>
/// Sorts presses: a raw signal that comes with one of Triforge's buttons is that button; one that comes alone is an extra
/// button. The two may be a few updates apart (a trigger's travel), so a signal waits a little before it is judged.
/// </summary>
public sealed class Presses
{
    private const int Near = 10;
    private readonly List<Press> _all = new();
    private readonly List<(string Button, int At)> _recent = new();
    private Snapshot _before;
    private int _now;

    /// <summary>The latest first.</summary>
    public IReadOnlyList<Press> All => _all;
    /// <summary>A press judged (once for each different one).</summary>
    public event Action<Press> Judged;

    public void Step(Snapshot s)
    {
        _now++;
        if (_before == null) { _before = s; return; }    // what is held as it opens is not a press
        foreach (string b in s.Buttons.Where(b => !_before.Buttons.Contains(b)))
        {
            _recent.Add((b, _now));
        }
        _recent.RemoveAll(r => _now - r.At > 2 * Near && !s.Buttons.Contains(r.Button));
        foreach (var (device, signal) in s.Raw.Where(r => !_before.Raw.Contains(r)))
            Add(device, signal, Verdict.Waiting);
        foreach (string k in s.Keys.Where(k => !_before.Keys.Contains(k)))
            Add("Keyboard", k, Verdict.Key);
        foreach (var p in _all.Where(p => p.Verdict == Verdict.Waiting).ToArray())
        {
            var near = _recent.Where(r => Math.Abs(r.At - p.At) <= Near).OrderBy(r => Math.Abs(r.At - p.At)).Select(r => r.Button).FirstOrDefault();
            if (near == null && _now - p.At <= Near) continue;
            p.As = near;
            p.Verdict = near == null ? Verdict.Extra : Verdict.Known;
            Judged?.Invoke(p);
        }
        _before = s;
    }

    private void Add(string device, string signal, Verdict verdict)
    {
        var p = _all.Find(x => x.Device == device && x.Signal == signal);
        if (p == null)
        {
            p = new Press { Device = device, Signal = signal, Verdict = verdict, At = _now };
            if (verdict == Verdict.Key) Judged?.Invoke(p);
        }
        else
        {
            _all.Remove(p);
            p.Times++;
            // judged again: two buttons pressed together the first time are told apart the next
            if (p.Verdict == Verdict.Known) p.Verdict = Verdict.Waiting;
            p.At = _now;
        }
        _all.Insert(0, p);
    }
}
