using GameFlow.Core.Enums;
using GameFlow.Core.Models;
using GameFlow.Core.Models.Rules;
using GameFlow.Infrastructure.Runtime;
using GameFlow.Infrastructure.Runtime.Effects;
using GameFlow.Infrastructure.Runtime.Input;
using GameFlow.Infrastructure.Runtime.Slots;
using GameFlow.Infrastructure.Runtime.Templates;
using GameFlow.Infrastructure.Tests.Profiles;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace GameFlow.Infrastructure.Tests.Runtime.Slots;

public sealed class SlotFailureSafetyTests
{
    [Fact]
    public async Task ReadFailureReleasesPreviouslyHeldControlsAndReportsRecovery()
    {
        var directory = Directory.CreateTempSubdirectory("gameflow-slot-safety-").FullName;
        try
        {
            var registry = new SlotRegistry(NullLogger<SlotRegistry>.Instance, Path.Combine(directory, "slots.json"));
            var slot = registry.CreateSlot(VirtualControllerKind.Xbox360)!;
            registry.SetEnabled(slot.Id, true);
            registry.AssignDevice(slot.Id, "device");
            var sink = new RecordingSink();
            var factory = new Mock<IOutputSinkFactory>();
            factory.Setup(value => value.Create(It.IsAny<string>())).Returns(sink);
            var snapshots = new SlotSnapshotStore();
            await using var runtime = new SlotRuntime(registry, factory.Object, snapshots, new InMemoryProfileRepository(), new NullMouseOutputWriter(),
                new DeviceSettingsStore(NullLogger<DeviceSettingsStore>.Instance, Path.Combine(directory, "devices.json")), new RumbleFeedbackStore(), NullLogger.Instance);
            await runtime.RebuildAsync(new ProfileDocument(), "preview");
            var buttons = ButtonMask.Empty;
            buttons[ButtonId.South] = true;
            var input = new Mock<IMultiDeviceInputSource>();
            input.SetupSequence(value => value.ReadDevice("device"))
                .Returns(ControllerSnapshot.Empty().WithButtons(buttons))
                .Throws(new IOException("Device disconnected"))
                .Returns(ControllerSnapshot.Empty());

            await runtime.TickAsync(input.Object, DateTimeOffset.UtcNow, TestContext.Current.CancellationToken);
            Assert.True(sink.Last.IsPressed(ButtonId.South));
            await runtime.TickAsync(input.Object, DateTimeOffset.UtcNow, TestContext.Current.CancellationToken);
            Assert.False(sink.Last.IsPressed(ButtonId.South));
            Assert.False(snapshots.Get(slot.Id).Virtual.IsPressed(ButtonId.South));
            Assert.Contains("controls released", snapshots.GetOutputStatus(slot.Id));
            await runtime.TickAsync(input.Object, DateTimeOffset.UtcNow, TestContext.Current.CancellationToken);
            Assert.Equal(sink.DisplayName, snapshots.GetOutputStatus(slot.Id));
        }
        finally
        {
            foreach (var file in Directory.EnumerateFiles(directory)) { File.Delete(file); }
            Directory.Delete(directory);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task EditDuringRebuildIsNotLost(bool delete)
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.json");
        try
        {
            var registry = new SlotRegistry(NullLogger<SlotRegistry>.Instance, path);
            var slot = registry.CreateSlot(VirtualControllerKind.Xbox360)!;
            var factory = new Mock<IOutputSinkFactory>();
            var sink = new RecordingSink();
            factory.Setup(f => f.Create(It.IsAny<string>())).Returns(() =>
            {
                if (delete) { registry.DeleteSlot(slot.Id); }
                else { registry.SetEnabled(slot.Id, false); }
                return sink;
            });
            await using var runtime = new SlotRuntime(registry, factory.Object, new(), new InMemoryProfileRepository(),
                new NullMouseOutputWriter(), new DeviceSettingsStore(NullLogger<DeviceSettingsStore>.Instance, path + ".devices"),
                new RumbleFeedbackStore(), NullLogger.Instance);
            await runtime.RebuildAsync(new ProfileDocument(), "preview");
            Assert.True(runtime.NeedsRebuild);
            Assert.False(runtime.HasEnabledSlots);
            await runtime.RebuildAsync(new ProfileDocument(), "preview");
            Assert.False(runtime.NeedsRebuild);
            Assert.True(sink.Disposed);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task StaleInputBypassesInversionAndFailedNeutralDoesNotClaimRelease()
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.json");
        try
        {
            var registry = new SlotRegistry(NullLogger<SlotRegistry>.Instance, path);
            var slot = registry.CreateSlot(VirtualControllerKind.Xbox360)!;
            registry.AssignDevice(slot.Id, "pad");
            var factory = new Mock<IOutputSinkFactory>();
            var sink = new RecordingSink();
            factory.Setup(f => f.Create(It.IsAny<string>())).Returns(sink);
            var snapshots = new SlotSnapshotStore();
            await using var runtime = new SlotRuntime(registry, factory.Object, snapshots, new InMemoryProfileRepository(),
                new NullMouseOutputWriter(), new DeviceSettingsStore(NullLogger<DeviceSettingsStore>.Instance, path + ".devices"),
                new RumbleFeedbackStore(), NullLogger.Instance);
            var profile = new ProfileDocument
            {
                Rules = [new AxisInvertRule { Axes = new AxisInvert { LeftTrigger = true, ShowInLayout = true } }]
            };
            await runtime.RebuildAsync(profile, "preview");
            var input = new Mock<IMultiDeviceInputSource>();
            var sample = ControllerSnapshot.Empty();
            input.Setup(i => i.ReadDevice("pad")).Returns(() => sample);
            async Task Tick() => await runtime.TickAsync(input.Object, DateTimeOffset.UtcNow, TestContext.Current.CancellationToken);
            await Tick();
            Assert.Equal(1, sink.Last.LeftTrigger);
            sample = sample with { IsStale = true };
            sink.LastWriteStatus = OutputWriteStatus.Failed;
            await Tick();
            Assert.Equal(0, sink.Last.LeftTrigger);
            Assert.Equal(1, snapshots.Get(slot.Id).Virtual.LeftTrigger);
            Assert.Equal(SlotSnapshotStore.ReleaseFailed, snapshots.GetOutputStatus(slot.Id));
            sink.LastWriteStatus = OutputWriteStatus.Accepted;
            await Tick();
            Assert.Equal(0, snapshots.Get(slot.Id).Virtual.LeftTrigger);
            Assert.Equal(SlotSnapshotStore.InputReleased, snapshots.GetOutputStatus(slot.Id));
            registry.AssignDevice(slot.Id, "live");
            input.Setup(i => i.ReadDevice("live")).Returns(ControllerSnapshot.Empty() with { LeftStick = new(0, 1) });
            await runtime.RebuildAsync(profile, "preview");
            await Tick();
            Assert.Equal(1, sink.Last.LeftStick.Y);
            Assert.Equal(sink.DisplayName, snapshots.GetOutputStatus(slot.Id));
        }
        finally { File.Delete(path); }
    }

    private sealed class RecordingSink : IOutputSink
    {
        public bool Disposed { get; private set; }
        public OutputWriteStatus LastWriteStatus { get; set; }
        public string DisplayName => "Test output";
        public ControllerSnapshot Last = ControllerSnapshot.Empty();
        public ValueTask WriteAsync(ControllerSnapshot snapshot, CancellationToken cancellationToken) { Last = snapshot; return ValueTask.CompletedTask; }
        public ValueTask DisposeAsync() { Disposed = true; return ValueTask.CompletedTask; }
    }
}
