using System.Buffers.Binary;
using GameFlow.Core.Models;
using GameFlow.Infrastructure.Runtime.HidMaestro;
using GameFlow.Infrastructure.Runtime.Templates;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace GameFlow.HidMaestro.Tests;

/// <summary>
/// The catalog comes from the SDK's embedded profiles. These tests read it
/// through a real session, so a renamed profile or a changed identity in a
/// new SDK fails here and not on a user's machine.
/// </summary>
public sealed class HidMaestroCatalogTests
{
    // One session for the class: each HMContext starts its own warm-up work.
    private static readonly Lazy<HidMaestroSession> Session = new(() => new HidMaestroSession(NullLogger.Instance));

    private static HidMaestroCatalogProfile Profile(string id) =>
        Assert.Single(Session.Value.Catalog, p => p.Id == id);

    [WindowsFact]
    public void Xbox360HidReport_PreservesStickDirectionsAcrossNeutralFrames()
    {
        var profile = Session.Value.GetProfile("xbox-360-wired")!;
        var writer = new HidMaestroStateWriter(profile);
        var builder = HIDMaestro.Internal.HidReportBuilder.Parse(profile.GetDescriptorBytes()!, profile.AxisMap);
        var state = new HIDMaestro.HMGamepadState();

        void Check(float leftY, float rightY, ushort expectedLeft, ushort expectedRight)
        {
            writer.Fill(ref state, ControllerSnapshot.Empty("pad") with
            {
                LeftStick = new StickVector(0, leftY),
                RightStick = new StickVector(0, rightY),
            });
            var report = builder.BuildReport(state.Axes);

            // The wired 360 descriptor starts with four unsigned 16-bit axes X, Y, Rx, Ry.
            Assert.Equal(expectedLeft, BinaryPrimitives.ReadUInt16LittleEndian(report.AsSpan(2)));
            Assert.Equal(expectedRight, BinaryPrimitives.ReadUInt16LittleEndian(report.AsSpan(6)));
        }

        Check(1f, -1f, 0, ushort.MaxValue);
        Check(0f, 0f, 32768, 32768);
        Check(-1f, 1f, ushort.MaxValue, 0);
    }

    [WindowsFact]
    public void EveryKindDefault_IsADeployableCatalogProfile()
    {
        foreach (var kind in Enum.GetValues<VirtualControllerKind>())
        {
            if (kind == VirtualControllerKind.GenericDirectInput)
            {
                continue;
            }

            var id = HidMaestroProfiles.DefaultProfileId(kind);
            Assert.NotNull(id);
            var profile = Session.Value.Catalog.SingleOrDefault(p => p.Id == id);
            Assert.True(profile is not null, $"{kind}: '{id}' is not in the catalog.");
            Assert.True(profile.IsDeployable, $"{kind}: '{id}' is not deployable.");
        }
    }

    [WindowsTheory]
    [InlineData("dualshock-4-v1-full", 0x054C, 0x05C4)]
    [InlineData("xbox-one-s-bt", 0x045E, 0x02FD)]
    [InlineData("dualsense", 0x054C, 0x0CE6)]
    public void KindDefaults_CarryTheirRealSignatures(string id, int vendorId, int productId)
    {
        var profile = Profile(id);

        Assert.Equal(vendorId, profile.VendorId);
        Assert.Equal(productId, profile.ProductId);
    }

    [WindowsFact]
    public void Project_CarriesTypeAndExtendedInput()
    {
        Assert.True(Profile("dualsense-bt").HasExtendedInput);
        // In SDK 2.0.1 the USB profile declares an extended report too, with no armOn.
        Assert.True(Profile("dualsense").HasExtendedInput);
        Assert.False(Profile("xbox-360-wired").HasExtendedInput);
        Assert.Equal("gamepad", Profile("xbox-360-wired").Type);
        Assert.Equal("wheel", Profile("asetek-forte").Type);
    }

    private static bool CanArm(string id)
    {
        var profile = Session.Value.GetProfile(id);
        Assert.NotNull(profile);
        return HidMaestroSession.CanArmExtendedInput(profile);
    }

    /// <summary>USB Sony profiles must send their complete input report without a Bluetooth handshake.</summary>
    [WindowsTheory]
    [InlineData("dualsense")]
    [InlineData("dualsense-edge")]
    [InlineData("dualshock-4-v1-full")]
    public void GetProfileUsbSonyEnablesCompleteInputReport(string id)
    {
        var profile = Session.Value.GetProfile(id);

        Assert.NotNull(profile);
        Assert.True(profile.ExtendedReport!.AlwaysArmed);
        Assert.True(HidMaestroSession.CanArmExtendedInput(profile));
        Assert.Equal("usb", profile.Connection);
    }

    /// <summary>Preparing output must preserve the SDK catalog and Bluetooth handshake.</summary>
    [WindowsFact]
    public void GetProfilePreservesCatalogAndBluetoothHandshake()
    {
        var original = new HIDMaestro.HMContext();
        _ = original.LoadDefaultProfiles();
        var prepared = Session.Value.GetProfile("dualsense");
        var bluetooth = Session.Value.GetProfile("dualsense-bt");

        Assert.False(original.GetProfile("dualsense")!.ExtendedReport!.AlwaysArmed);
        Assert.Same(prepared, Session.Value.GetProfile("dualsense"));
        Assert.False(bluetooth!.ExtendedReport!.AlwaysArmed);
        Assert.NotEmpty(bluetooth.ExtendedReport.ArmOn!);
    }

    [WindowsFact]
    public void CanArmExtendedInputUsbDualSenseIsTrue() => Assert.True(CanArm("dualsense"));

    [WindowsFact]
    public void CanArmExtendedInput_BluetoothDualSense_IsTrue() => Assert.True(CanArm("dualsense-bt"));

    [WindowsFact]
    public void CanArmExtendedInputUsbDualShock4IsTrue() => Assert.True(CanArm("dualshock-4-v1-full"));

    [WindowsFact]
    public void CanArmExtendedInput_Xbox360_IsFalse() => Assert.False(CanArm("xbox-360-wired"));
}
