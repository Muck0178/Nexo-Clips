global using static NexoClips.HotkeyService;
using System.Runtime.InteropServices;
using System.Windows.Input;
using Forms = System.Windows.Forms;
namespace NexoClips;

sealed class HotkeyService
{
    internal const int ShortcutCount = 6;
    internal IntPtr hwnd;
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint key);
    [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(IntPtr h, int id);
    internal bool Register(int id, string chord)
    {
        var keys = chord.Split(" + ");
        uint mod = 0x4000;
        foreach (var k in keys.SkipLast(1))
            mod |= k switch
            {
                "Ctrl" => 2u,
                "Alt" => 1u,
                "Shift" => 4u,
                "Win" => 8u,
                _ => 0u
            };
        if (!Enum.TryParse<Forms.Keys>(keys.Last(), out var code) || !RegisterHotKey(hwnd, id, mod, (uint)code))
            return false;
        shortcuts[id] = ((int)code, (int)mod & 15);
        held[id] = Down((int)code);
        return true;
    }
    internal static string ApplyChord(int vk, ModifierKeys mods)
    {
        return (mods.HasFlag(ModifierKeys.Control) ? "Ctrl + " : "") + (mods.HasFlag(ModifierKeys.Shift) ? "Shift + " : "") +
      (mods.HasFlag(ModifierKeys.Alt) ? "Alt + " : "") + (mods.HasFlag(ModifierKeys.Windows) ? "Win + " : "") + (Forms.Keys)vk;
    }
    internal static string Shortcut(string key)
    {
        var names = key.Split(" + ");
        var name = names.Last();
        if (name.Length == 2 && name[0] == 'D' && char.IsDigit(name[1]))
            names[^1] = name[1..];
        return string.Join(" + ", names);
    }
    [StructLayout(LayoutKind.Sequential)]
    struct KeyboardDevice
    {
        public ushort page, usage; public uint flags; public IntPtr target;
    }
    [DllImport("user32.dll")] static extern bool RegisterRawInputDevices(ref KeyboardDevice device, uint count, uint size);
    [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr handle, uint command, out RawKeyboard buffer, ref uint size, uint header);
    // Windows x64 RAWINPUTHEADER (24 bytes), followed by RAWKEYBOARD.
    [StructLayout(LayoutKind.Explicit, Size = 40)]
    struct RawKeyboard
    {
        [FieldOffset(0)] internal uint Type;
        [FieldOffset(26)] internal ushort Flags;
        [FieldOffset(30)] internal ushort Key;
    }
    internal bool rawEnabled;
    internal void RawMode(bool enable)
    {
        if (rawEnabled == enable)
            return;
        var device = new KeyboardDevice { page = 1, usage = 6, flags = enable ? 0x100u : 1u, target = enable ? hwnd : 0 };
        if (RegisterRawInputDevices(ref device, 1, (uint)Marshal.SizeOf<KeyboardDevice>()))
            rawEnabled = enable;
    }
    static int Modifiers() => (Down(18) ? 1 : 0) | (Down(17) ? 2 : 0) | (Down(16) ? 4 : 0) | (Down(91) || Down(92) ? 8 : 0);
    internal readonly bool[] rawHeld = new bool[ShortcutCount + 1];
    internal void KeyboardInput(IntPtr handle, Action<int> action)
    {
        if (!rawEnabled)
            return;
        const int header = 24;
        uint size = 40;
        if (GetRawInputData(handle, 0x10000003, out var input, ref size, header) != 40 || input.Type != 1)
            return;
        bool down = (input.Flags & 1) == 0;
        foreach (var (id, chord) in shortcuts)
        {
            if (input.Key != chord.key) continue;
            bool edge = down && !rawHeld[id];
            rawHeld[id] = down;
            if (edge && Modifiers() == chord.mods)
                action(id);
        }
    }
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    internal static bool Down(int key) => (GetAsyncKeyState(key) & 0x8000) != 0;
    internal readonly Dictionary<int, (int key, int mods)> shortcuts = new();
    internal readonly bool[] held = new bool[ShortcutCount + 1];
}