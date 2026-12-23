using System.Runtime.InteropServices;
using GameFlow.Infrastructure.Runtime.Sdl;
using Xunit;

namespace GameFlow.Infrastructure.Tests.Runtime;

/// <summary>Exercise the shipped SDL library without sending effects to physical devices.</summary>
[Collection("SDL lifecycle")]
public sealed class SdlVirtualPadTests
{
    // SDL_VirtualJoystickDesc in SDL_joystick.h. Unused fields stay zero.
    [StructLayout(LayoutKind.Explicit, Size = 136)]
    private struct Description
    {
        [FieldOffset(0)] public uint Version;
        [FieldOffset(4)] public ushort Type;
        [FieldOffset(12)] public ushort Axes;
        [FieldOffset(14)] public ushort Buttons;
        [FieldOffset(88)] public nint Rumble;
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate byte RumbleCallback(nint user, ushort low, ushort high);

    [DllImport("SDL3")] private static extern int SDL_GetVersion();
    [DllImport("SDL3")] private static extern uint SDL_AttachVirtualJoystick(in Description description);
    [DllImport("SDL3")] private static extern byte SDL_DetachVirtualJoystick(uint id);
    [DllImport("SDL3")] private static extern byte SDL_SetJoystickVirtualButton(nint stick, int button, byte value);
    [DllImport("SDL3")] private static extern byte SDL_SetJoystickVirtualAxis(nint stick, int axis, short value);
    [DllImport("SDL3")] private static extern byte SDL_GamepadConnected(nint pad);

    [Fact]
    public void VirtualPadReconnectsNeutralAndReceivesBothRumbleChannels()
    {
        Assert.Equal(8, IntPtr.Size);
        Assert.Equal(3_004_020, SDL_GetVersion());
        SdlInterop.SetMainReady();
        Assert.True(SdlInterop.Init(SdlInterop.InitGamepad));
        (ushort Low, ushort High) motors = default;
        RumbleCallback callback = (_, low, high) =>
        {
            motors = (low, high);
            return 1;
        };
        var description = new Description
        {
            Version = 136,
            Type = 1,
            Axes = 6,
            Buttons = 15,
            Rumble = Marshal.GetFunctionPointerForDelegate(callback),
        };
        try
        {
            for (int pass = 0; pass < 2; pass++)
            {
                var id = SDL_AttachVirtualJoystick(in description);
                Assert.NotEqual(0u, id);
                nint pad = 0, stick = 0;
                bool detached = false;
                try
                {
                    Assert.True(SdlInterop.IsGamepad(id));
                    pad = SdlInterop.OpenGamepad(id);
                    stick = SdlInterop.OpenJoystick(id);
                    Assert.NotEqual(0, pad);
                    Assert.NotEqual(0, stick);
                    Assert.False(SdlInterop.GetGamepadButton(pad, SdlInterop.GamepadButton.South));
                    Assert.Equal(1, SDL_SetJoystickVirtualButton(stick, 0, 1));
                    Assert.Equal(1, SDL_SetJoystickVirtualAxis(stick, 0, 16384));
                    SdlInterop.UpdateJoysticks();
                    Assert.True(SdlInterop.GetGamepadButton(pad, SdlInterop.GamepadButton.South));
                    Assert.Equal(16384, SdlInterop.GetGamepadAxis(pad, SdlInterop.GamepadAxis.LeftX));
                    motors = default;
                    Assert.True(SdlInterop.RumbleGamepad(pad, 1234, 5678, 1000));
                    Assert.Equal(((ushort)1234, (ushort)5678), motors);
                    detached = SDL_DetachVirtualJoystick(id) != 0;
                    Assert.True(detached);
                    Assert.Equal(0, SDL_GamepadConnected(pad));
                }
                finally
                {
                    if (stick != 0) SdlInterop.CloseJoystick(stick);
                    if (pad != 0) SdlInterop.CloseGamepad(pad);
                    if (!detached) SDL_DetachVirtualJoystick(id);
                }
            }
        }
        finally
        {
            SdlInterop.QuitSubSystem(SdlInterop.InitGamepad);
            GC.KeepAlive(callback);
        }
    }
}

[CollectionDefinition("SDL lifecycle", DisableParallelization = true)]
public sealed class SdlLifecycleCollection;
