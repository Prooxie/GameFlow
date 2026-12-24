using System.Runtime.InteropServices;

namespace GameFlow.Infrastructure.Runtime.Input;

/// <summary>Translate physical key positions with the input layout of the calling Windows thread.</summary>
internal static class WindowsKeyboardLayout
{
    [ThreadStatic] private static nint cachedLayout;
    [ThreadStatic] private static IReadOnlyList<PhysicalKeyboardKey>? cachedKeys;

    internal static IReadOnlyList<PhysicalKeyboardKey> Current
    {
        get
        {
            var layout = GetKeyboardLayout(0);
            if (layout == 0) { return KeyboardPhysicalLayout.Ansi104; }
            if (layout != cachedLayout || cachedKeys is null)
            {
                cachedKeys = Build(scan => Translate(layout, scan));
                cachedLayout = layout;
            }
            return cachedKeys;
        }
    }

    internal static IReadOnlyList<PhysicalKeyboardKey> Build(
        Func<int, (int Vk, string Label, string? Hint)?> translate)
    {
        var keys = new List<PhysicalKeyboardKey>();
        var seen = new HashSet<int>();
        foreach (var position in KeyboardPhysicalLayout.Ansi104)
        {
            var key = position;
            if (position.ScanCode != 0 && translate(position.ScanCode) is { } mapped)
            {
                key = position with { VirtualKey = mapped.Vk, Label = mapped.Label, Hint = mapped.Hint };
            }
            // An incomplete translation must never give two buttons the same binding.
            if (!seen.Add(key.VirtualKey)) { return KeyboardPhysicalLayout.Ansi104; }
            keys.Add(key);
        }

        // Many US layouts alias the ISO position to the normal backslash key.
        // Make room beside Left Shift only when it has its own legend and VK.
        if (translate(0x56) is { } iso && !seen.Contains(iso.Vk) &&
            !keys.Any(k => k.ScanCode == 0x2B && k.Label == iso.Label && k.Hint == iso.Hint))
        {
            var shift = keys.FindIndex(key => key.VirtualKey == 0xA0);
            keys[shift] = keys[shift] with { Width = 38, Label = "Shift", Hint = "L" };
            keys.Insert(shift + 1, new(iso.Vk, iso.Label, iso.Hint, 42, 144, 30, 30) { ScanCode = 0x56 });
        }
        return keys;
    }

    private static (int Vk, string Label, string? Hint)? Translate(nint layout, int scan)
    {
        const uint scanToVirtualKey = 3;
        var vk = MapVirtualKeyExW((uint)scan, scanToVirtualKey, layout);
        if (vk is 0 or >= 255) { return null; }

        var state = new byte[256];
        var buffer = new char[8];
        string? Read()
        {
            // Bit 2 preserves the user's dead-key state while reading legends.
            const uint preserveState = 4;
            int count = ToUnicodeEx(vk, (uint)scan, state, buffer, buffer.Length, preserveState, layout);
            if (count == 0 || char.IsControl(buffer[0])) { return null; }
            return new string(buffer, 0, count < 0 ? 1 : Math.Min(count, buffer.Length));
        }

        var label = Read();
        if (string.IsNullOrWhiteSpace(label)) { return null; }
        state[0x10] = 0x80; // VK_SHIFT
        var hint = Read();
        if (string.Equals(label, hint, StringComparison.OrdinalIgnoreCase))
        {
            label = label.ToUpperInvariant();
            hint = null;
        }
        return ((int)vk, label, hint);
    }

    [DllImport("user32.dll")]
    private static extern nint GetKeyboardLayout(uint threadId);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern uint MapVirtualKeyExW(uint code, uint mapType, nint layout);

    [DllImport("user32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern int ToUnicodeEx(uint vk, uint scan, byte[] state, [Out] char[] buffer,
        int capacity, uint flags, nint layout);
}
