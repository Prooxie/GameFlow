using GameFlow.Core.Enums;
using GameFlow.Core.Models;

namespace GameFlow.Infrastructure.Runtime.Slots;

public enum SharingMode { Anarchy, Revote, RandomTie }

/// <summary>One ballot per button, stick direction and trigger. Keep a random
/// winner while the same choices remain tied so held inputs do not flicker.</summary>
public sealed class PadVote
{
    private static readonly ButtonId[] Buttons = Enum.GetValues<ButtonId>();
    private SharingMode previous;
    private readonly int[] ties = new int[36];
    private readonly int[] winners = new int[36];

    public ControllerSnapshot Resolve(IReadOnlyList<ControllerSnapshot> pads, SharingMode mode)
    {
        if (previous != mode) Array.Clear(ties);
        previous = mode;
        if (pads.Count < 2 || mode == SharingMode.Anarchy)
        {
            Array.Clear(ties);
            return ControllerSnapshotMerger.Merge("Merged", pads);
        }

        ButtonMask buttons = default;
        Span<int> counts = stackalloc int[9];
        foreach (var button in Buttons)
        {
            if (button == ButtonId.None) continue;
            counts.Clear();
            for (int i = 0; i < pads.Count; i++) counts[pads[i].Buttons[button] ? 1 : 0]++;
            buttons[button] = Winner(counts, (int)button, mode) == 1;
        }

        return new ControllerSnapshot
        {
            DeviceName = "Democracy",
            Buttons = buttons,
            LeftStick = Stick(pads, true, mode),
            RightStick = Stick(pads, false, mode),
            LeftTrigger = Trigger(pads, true, mode),
            RightTrigger = Trigger(pads, false, mode),
        };
    }

    private StickVector Stick(IReadOnlyList<ControllerSnapshot> pads, bool left, SharingMode mode)
    {
        Span<int> counts = stackalloc int[9];
        Span<float> strength = stackalloc float[9];
        counts.Clear();
        strength.Clear();
        for (int i = 0; i < pads.Count; i++)
        {
            var pad = pads[i];
            var v = left ? pad.LeftStick : pad.RightStick;
            int sector = v.Magnitude < 0.2f ? 0 :
                1 + (((int)MathF.Round(MathF.Atan2(v.Y, v.X) * 4 / MathF.PI) + 8) % 8);
            counts[sector]++;
            strength[sector] += v.Magnitude;
        }
        int index = Winner(counts, left ? 32 : 33, mode);
        if (index == 0) return default;
        float angle = (index - 1) * MathF.PI / 4;
        float magnitude = strength[index] / counts[index];
        return new(MathF.Cos(angle) * magnitude, MathF.Sin(angle) * magnitude);
    }

    private float Trigger(IReadOnlyList<ControllerSnapshot> pads, bool left, SharingMode mode)
    {
        Span<int> counts = stackalloc int[2];
        counts.Clear();
        float sum = 0;
        for (int i = 0; i < pads.Count; i++)
        {
            var pad = pads[i];
            float value = left ? pad.LeftTrigger : pad.RightTrigger;
            if (value >= 0.5f) { counts[1]++; sum += value; }
            else counts[0]++;
        }
        return Winner(counts, left ? 34 : 35, mode) == 1 ? sum / counts[1] : 0;
    }

    private int Winner(ReadOnlySpan<int> counts, int control, SharingMode mode)
    {
        int max = 0, mask = 0;
        for (int i = 0; i < counts.Length; i++)
        {
            if (counts[i] > max) { mask = 0; max = counts[i]; }
            if (counts[i] == max) mask |= 1 << i;
        }
        if (mask != ties[control])
        {
            ties[control] = mask;
            int n = System.Numerics.BitOperations.PopCount((uint)mask);
            int skip = n == 1 ? 0 : mode == SharingMode.Revote ? -1 : Random.Shared.Next(n);
            winners[control] = 0;
            for (int i = 0; i < counts.Length; i++)
                if ((mask & (1 << i)) != 0 && skip-- == 0) { winners[control] = i; break; }
        }
        return winners[control];
    }
}
