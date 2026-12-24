using System.Net;
using System.Net.Sockets;
using GameFlow.Core.Enums;
using GameFlow.Core.Models;
using GameFlow.Infrastructure.Runtime.Slots;
using Xunit;

namespace GameFlow.Infrastructure.Tests.Runtime;

public sealed class SharedPlayTests
{
    [Fact]
    public void HostAddressesPreferTheLanAndRetainDistinctVpnAddresses()
    {
        var addresses = PadLink.OrderAddresses([
            (IPAddress.Loopback, true),
            (IPAddress.IPv6Loopback, true),
            (IPAddress.Any, false),
            (IPAddress.Parse("192.0.2.1"), true),
            (IPAddress.Parse("169.254.1.1"), false),
            (IPAddress.Parse("10.8.0.2"), false),
            (IPAddress.Parse("192.168.1.3"), true),
            (IPAddress.Parse("192.168.1.3"), false)]);
        Assert.Equal(["192.168.1.3", "10.8.0.2", "192.0.2.1", "169.254.1.1"], addresses);
    }

    [Fact]
    public void HostAddressesMatchLocalIPv4Interfaces()
    {
        var addresses = PadLink.LocalAddresses();
        Assert.Equal(addresses.Count, addresses.Distinct().Count());
        Assert.All(addresses, text =>
        {
            var address = IPAddress.Parse(text);
            Assert.Equal(AddressFamily.InterNetwork, address.AddressFamily);
            Assert.False(IPAddress.IsLoopback(address));
        });
    }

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
        Assert.Equal(["127.0.0.1"], host.HostAddresses);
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

    [Fact]
    public async Task HostCanRestartOnSamePortWithoutReusingAnInvitation()
    {
        using var first = PadLink.Host(0, loopbackOnly: true);
        using var guest = PadLink.Join("127.0.0.1", first.Port, first.Invite);
        await Until(() => guest.Connected && first.GuestCount == 1);
        first.Dispose();
        using var second = PadLink.Host(first.Port, loopbackOnly: true);
        Assert.NotEqual(first.Invite, second.Invite);
        await Until(() => !guest.Connected);
        using var oldInvite = PadLink.Join("127.0.0.1", second.Port, first.Invite);
        await Until(() => oldInvite.Failed);
        Assert.Equal(0, second.GuestCount);
    }

    [Fact]
    public void FullLobbyKeepsTiedControlsNeutralAndDoesNotAllocatePerBallot()
    {
        var vote = new PadVote();
        var pads = Enumerable.Range(0, 16).Select(i => Press(i < 8 ? 1 : -1)).ToList();
        for (int i = 0; i < 100; i++) vote.Resolve(pads, SharingMode.Revote);
        var before = GC.GetAllocatedBytesForCurrentThread();
        var sample = vote.Resolve(pads, SharingMode.Revote);
        for (int i = 1; i < 1000; i++) sample = vote.Resolve(pads, SharingMode.Revote);
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.True(bytes < 512_000, $"Voting allocated {bytes} bytes for 1000 frames.");
        Assert.Equal(default, sample.LeftStick);
        Assert.True(sample.Buttons[ButtonId.South]);
        pads.RemoveAt(0);
        Assert.Equal(-1f, vote.Resolve(pads, SharingMode.Revote).LeftStick.X);
    }

    [Fact]
    public async Task StalledSeatReleasesInputAndCannotReplayQueuedPresses()
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var token = limit.Token;
        using var host = PadLink.Host(0, loopbackOnly: true);
        using var other = PadLink.Host(0, loopbackOnly: true);
        using var independent = PadLink.Join("127.0.0.1", other.Port, other.Invite);
        using var relay = new TcpListener(IPAddress.Loopback, 0);
        relay.Start();
        using var guest = PadLink.Join("127.0.0.1", ((IPEndPoint)relay.LocalEndpoint).Port, host.Invite);
        using var inbound = await relay.AcceptTcpClientAsync(token);
        using var outbound = new TcpClient();
        await outbound.ConnectAsync(IPAddress.Loopback, host.Port, token);
        var up = inbound.GetStream();
        var down = outbound.GetStream();
        var reverse = down.CopyToAsync(up, token);
        var stall = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var resume = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int pause = 0;
        async Task ForwardAsync()
        {
            var bytes = new byte[16384];
            while (true)
            {
                int count = await up.ReadAsync(bytes, token);
                if (count == 0) return;
                if (Volatile.Read(ref pause) != 0)
                {
                    stall.TrySetResult();
                    await resume.Task.WaitAsync(token);
                    await down.WriteAsync(bytes.AsMemory(0, count), token);
                    return;
                }
                await Task.Delay(45, token);
                await down.WriteAsync(bytes.AsMemory(0, count), token);
            }
        }
        var forward = ForwardAsync();
        var pads = new List<ControllerSnapshot>();
        await Until(() =>
        {
            guest.Publish(Press(-1));
            independent.Publish(Press(1));
            pads.Clear();
            host.AppendGuests(pads);
            other.AppendGuests(pads);
            return pads.Count == 2;
        });
        Assert.Equal(-1f, pads[0].LeftStick.X);
        Assert.Equal(1f, pads[1].LeftStick.X);
        Volatile.Write(ref pause, 1);
        await stall.Task.WaitAsync(token);
        await Task.Delay(400, token);
        pads.Clear();
        host.AppendGuests(pads);
        Assert.Empty(pads);
        resume.SetResult();
        await forward;
        await Until(() =>
        {
            host.AppendGuests(pads);
            Assert.Empty(pads);
            return host.GuestCount == 0;
        });
        await reverse.WaitAsync(token);
        Assert.Equal(1, other.GuestCount);
    }

    private static async Task Until(Func<bool> ready)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(12));
        while (!ready()) await Task.Delay(20, timeout.Token);
    }
}
