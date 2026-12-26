using GameFlow.Core.Models;

namespace GameFlow.Infrastructure.Runtime.Sdl;

/// <summary>One SDL worker publication. Readers never wait on a native call.</summary>
internal sealed class SdlSampleBuffer(TimeProvider clock)
{
    // At the minimum polling rate (30 Hz) this allows fifteen missed samples.
    internal static readonly TimeSpan Timeout = TimeSpan.FromMilliseconds(500);
    private static readonly ControllerSnapshot Expired = ControllerSnapshot.Empty("SDL input stalled") with { IsStale = true };
    private readonly Lock gate = new();
    private ControllerSnapshot? sample;
    private long started;

    public void Publish(ControllerSnapshot snapshot, long readStarted)
    {
        lock (gate)
        {
            sample = snapshot;
            started = readStarted;
        }
    }

    public ControllerSnapshot? Read()
    {
        lock (gate)
        {
            return sample is not null && clock.GetElapsedTime(started) >= Timeout ? Expired : sample;
        }
    }
}
