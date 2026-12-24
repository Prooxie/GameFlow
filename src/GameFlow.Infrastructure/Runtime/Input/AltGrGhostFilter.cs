namespace GameFlow.Infrastructure.Runtime.Input;

/// <summary>
/// Tracks one keyboard. Some layouts send an extra Control event immediately
/// before Right Alt. Match adjacent packets by input time, even if the UI
/// thread was busy between them. Never pair an already held Control.
/// </summary>
internal sealed class AltGrGhostFilter(Func<long> timestampTicks)
{
    internal const int LeftControl = 0xA2;
    internal const int RightControl = 0xA3;
    internal const int RightAlt = 0xA5;
    internal static readonly TimeSpan PairingWindow = TimeSpan.FromMilliseconds(1);

    private readonly object gate = new();
    private readonly HashSet<int> pressed = [];
    private int candidate;
    private long candidateTime;
    private int suppressed;

    public void Apply(int virtualKey, bool keyUp)
    {
        lock (gate)
        {
            var previous = candidate;
            candidate = 0;
            if (keyUp)
            {
                pressed.Remove(virtualKey);
                if (virtualKey == RightAlt || virtualKey == suppressed) { suppressed = 0; }
                return;
            }

            // Ignore repeats of the synthetic Control until the pair releases.
            if (virtualKey == suppressed && suppressed != 0) { return; }
            if (!pressed.Add(virtualKey)) { return; }

            if (virtualKey is LeftControl or RightControl && !pressed.Contains(RightAlt))
            {
                candidate = virtualKey;
                candidateTime = timestampTicks();
            }
            else if (virtualKey == RightAlt && previous != 0)
            {
                var elapsed = timestampTicks() - candidateTime;
                if (elapsed >= 0 && elapsed <= PairingWindow.Ticks)
                {
                    pressed.Remove(previous);
                    suppressed = previous;
                }
            }
        }
    }

    /// <summary>A point-in-time copy of the pressed keys.</summary>
    public IReadOnlySet<int> Snapshot()
    {
        lock (gate) { return new HashSet<int>(pressed); }
    }
}
