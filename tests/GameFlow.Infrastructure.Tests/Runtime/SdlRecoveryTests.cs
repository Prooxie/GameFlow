using GameFlow.Core.Models;
using GameFlow.Infrastructure.Runtime;
using GameFlow.Infrastructure.Runtime.Sdl;
using Xunit;

namespace GameFlow.Infrastructure.Tests.Runtime;

public sealed class SdlRecoveryTests
{
    private sealed class Clock : TimeProvider
    {
        public long Ticks { get; set; }
        public override long GetTimestamp() => Ticks;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
    }

    [Fact]
    public void ExpireOnlyTheStalledDeviceAndResumeWithFreshInput()
    {
        var clock = new Clock();
        var primary = new SdlSampleBuffer(clock);
        var slot = new SdlSampleBuffer(clock);
        var held = ControllerSnapshot.Empty() with { LeftStick = new(0, 1), RightTrigger = 1 };
        Assert.Null(slot.Read());
        primary.Publish(held, clock.Ticks);
        slot.Publish(held, clock.Ticks);
        clock.Ticks = SdlSampleBuffer.Timeout.Ticks - 1;
        Assert.Same(held, slot.Read());
        primary.Publish(held, clock.Ticks);
        clock.Ticks++;
        Assert.Same(held, primary.Read());
        var expired = slot.Read()!;
        Assert.True(expired.IsStale);
        Assert.Equal(StickVector.Zero, expired.LeftStick);
        Assert.Equal(0f, expired.RightTrigger);

        // A read that was blocked for 30 seconds must not refresh old data on return.
        var started = clock.Ticks;
        clock.Ticks += TimeSpan.FromSeconds(30).Ticks;
        slot.Publish(held, started);
        Assert.True(slot.Read()!.IsStale);
        Assert.True(primary.Read()!.IsStale);
        slot.Publish(held, clock.Ticks);
        Assert.Same(held, slot.Read());
    }

    [Fact]
    public void SameStableIdRequiresReopenOnlyOnConfirmedInstanceChange()
    {
        var live = new Dictionary<string, uint> { ["other"] = 2 };
        Assert.False(SdlUnifiedInputSource.InstanceChanged(live, "pad", 1));
        live["pad"] = 1;
        Assert.False(SdlUnifiedInputSource.InstanceChanged(live, "pad", 1));
        live["pad"] = 2;
        Assert.True(SdlUnifiedInputSource.InstanceChanged(live, "pad", 1));
    }
}
