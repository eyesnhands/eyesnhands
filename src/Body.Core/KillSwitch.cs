namespace Body.Core;

/// <summary>
/// The kill switch's counter (R-5, D-4): three presses of Esc within 1.5 seconds on the real keyboard.
/// A key held down repeats; only a fresh press counts. Sent input never reaches it (INV-1).
/// </summary>
public sealed class EscCounter
{
    public const int WindowMs = 1500;
    private readonly long[] _presses = new long[3];
    private int _count;
    private bool _down;

    /// <summary>Feed every real Esc key event. Returns true on the press that completes three in time.</summary>
    public bool OnEsc(bool keyDown, long timeMs)
    {
        if (!keyDown) { _down = false; return false; }
        if (_down) return false; // a repeat while held
        _down = true;
        _presses[0] = _presses[1];
        _presses[1] = _presses[2];
        _presses[2] = timeMs;
        _count = Math.Min(3, _count + 1);
        if (_count == 3 && unchecked(_presses[2] - _presses[0]) <= WindowMs)
        {
            _count = 0;
            return true;
        }
        return false;
    }

    /// <summary>Any other real key between the presses does not reset the count: an Esc in a menu is still an Esc.</summary>
    public void Reset() { _count = 0; _down = false; }
}

/// <summary>Real input from the owner, or input a program sent (INV-1, B-2).</summary>
public static class InputOrigin
{
    /// <summary>The tag the hands put on their own events: the high word of the extra info, with a sequence number below it.</summary>
    public const long HandsTag = 0xB0D1_0000L;
    public const long TagMask = 0xFFFF_0000L;

    public static long Tag(int seq) => HandsTag | (seq & 0xFFFF);

    public static bool IsOurs(long extraInfo) => (extraInfo & TagMask) == HandsTag;

    public static int SeqOf(long extraInfo) => (int)(extraInfo & 0xFFFF);

    /// <summary>Windows marks injected input; only unmarked input is the owner's.</summary>
    public static bool IsReal(bool injectedFlag, bool lowerIntegrityInjectedFlag) => !injectedFlag && !lowerIntegrityInjectedFlag;
}

/// <summary>
/// The hands check the listener (D-31, E8): every event the hands send must come back through the
/// listener. If one does not within <see cref="HearWithinMs"/>, the listener has stalled.
/// </summary>
public sealed class ListenerHealth
{
    public const int HearWithinMs = 600;
    private readonly object _lock = new();
    private readonly Queue<(int Seq, long At)> _unheard = new();
    private int _heard;

    public void Sent(int seq, long timeMs)
    {
        lock (_lock)
        {
            _unheard.Enqueue((seq, timeMs));
            while (_unheard.Count > 8192) _unheard.Dequeue();
        }
    }

    /// <summary>The listener heard the hands' event <paramref name="seq"/> (events come back in order).</summary>
    public void Heard(int seq)
    {
        lock (_lock)
        {
            _heard = seq;
            while (_unheard.Count > 0 && SeqAtLeast(seq, _unheard.Peek().Seq)) _unheard.Dequeue();
        }
    }

    /// <summary>True when the oldest event sent and not heard has waited too long.</summary>
    public bool Stalled(long nowMs)
    {
        lock (_lock) return _unheard.Count > 0 && nowMs - _unheard.Peek().At > HearWithinMs;
    }

    public bool AllHeard { get { lock (_lock) return _unheard.Count == 0; } }

    public void Forget() { lock (_lock) _unheard.Clear(); }

    public int LastHeard { get { lock (_lock) return _heard; } }

    /// <summary>Sequence numbers wrap at 16 bits.</summary>
    private static bool SeqAtLeast(int heard, int sent) => ((heard - sent) & 0xFFFF) < 0x8000;

    /// <summary>The minute check: Windows saw input after the listener's last event by more than a few seconds.</summary>
    public static bool MissedInput(long windowsLastInputMs, long listenerLastEventMs, long slackMs = 3000) =>
        windowsLastInputMs - listenerLastEventMs > slackMs;
}
