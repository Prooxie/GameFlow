using GameFlow.Core.Enums;
using GameFlow.Core.Models;
using GameFlow.Infrastructure.Runtime.Slots;
using Xunit;

namespace GameFlow.Infrastructure.Tests.Runtime;

public sealed class SharedPlayTests
{
    private static ControllerSnapshot Press(float x)
    {
        ButtonMask buttons = default;
        buttons[ButtonId.South] = true;
        return new() { Buttons = buttons, LeftStick = new(x, 0), LeftTrigger = 1 };
    }

    [Fact]
    public void MajorityAndRevoteAreIndependentForEachControl()
    {
        var vote = new PadVote();
        var empty = ControllerSnapshot.Empty();
        var left = Press(-1);
        var right = Press(0.8f);
        var tied = vote.Resolve([left, right], SharingMode.Revote);
        Assert.True(tied.Buttons[ButtonId.South]);
        Assert.Equal(0f, tied.LeftStick.X);
        var majority = vote.Resolve([left, right, right], SharingMode.Revote);
        Assert.Equal(0.8f, majority.LeftStick.X);
        Assert.Equal(1f, majority.LeftTrigger);
        Assert.False(vote.Resolve([left, empty, empty], SharingMode.Revote).Buttons[ButtonId.South]);
        Assert.True(vote.Resolve([left, empty, empty], SharingMode.Anarchy).Buttons[ButtonId.South]);
    }

    [Fact]
    public void RandomWinnerIsStableUntilTheTieBreaks()
    {
        var vote = new PadVote();
        ControllerSnapshot[] pads = [Press(-1), Press(1)];
        var winner = vote.Resolve(pads, SharingMode.RandomTie);
        Assert.Equal(1f, Math.Abs(winner.LeftStick.X));
        for (int i = 0; i < 50; i++)
            Assert.Equal(winner.LeftStick, vote.Resolve(pads, SharingMode.RandomTie).LeftStick);
    }

    [Fact]
    public async Task PrivateSessionRejectsWrongCodeAndReleasesStaleInput()
    {
        using var host = PadLink.Host(0, loopbackOnly: true);
        var bad = Convert.FromBase64String(host.Invite);
        bad[^1] ^= 1;
        using var impostor = PadLink.Join("127.0.0.1", host.Port, Convert.ToBase64String(new byte[56]));
        await Until(() => impostor.Failed);
        using var wrong = PadLink.Join("127.0.0.1", host.Port, Convert.ToBase64String(bad));
        await Until(() => wrong.Failed);
        Assert.Equal(0, host.GuestCount);
        using var guest = PadLink.Join("127.0.0.1", host.Port, host.Invite);
        await Until(() => guest.Connected);
        var pads = new List<ControllerSnapshot>();
        await Until(() =>
        {
            guest.Publish(Press(-1));
            host.AppendGuests(pads);
            return pads.Count > 0;
        });
        var remote = Assert.Single(pads);
        Assert.True(remote.Buttons[ButtonId.South]);
        Assert.Equal(-1f, remote.LeftStick.X);
        Assert.Equal(1f, remote.LeftTrigger);
        await Until(() =>
        {
            pads.Clear();
            host.AppendGuests(pads);
            return pads.Count == 0;
        });
        using var second = PadLink.Join("127.0.0.1", host.Port, host.Invite);
        await Until(() =>
        {
            guest.Publish(Press(-1));
            second.Publish(Press(1));
            pads.Clear();
            host.AppendGuests(pads);
            return pads.Count == 2;
        });
        Assert.Equal(0f, new PadVote().Resolve(pads, SharingMode.Revote).LeftStick.X);
        second.Dispose();
        guest.Dispose();
        await Until(() => host.GuestCount == 0);
    }

    private static async Task Until(Func<bool> ready)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(12));
        while (!ready()) await Task.Delay(20, timeout.Token);
    }
}
