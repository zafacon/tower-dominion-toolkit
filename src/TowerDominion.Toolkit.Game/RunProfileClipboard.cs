using System.Runtime.InteropServices;
using System.Text;
using MelonLoader;

namespace TowerDominion.Toolkit.Game;

// Windows game process, including under Proton. CF_UNICODETEXT owns a
// movable global allocation after SetClipboardData succeeds.
internal static class RunProfileClipboard
{
    private const uint UnicodeText = 13;
    private const uint MoveableZeroInit = 0x0042;
    [DllImport("user32.dll")] private static extern IntPtr GetActiveWindow();
    [DllImport("user32.dll", SetLastError = true)] private static extern bool OpenClipboard(IntPtr owner);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool CloseClipboard();
    [DllImport("user32.dll", SetLastError = true)] private static extern bool EmptyClipboard();
    [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr SetClipboardData(uint format, IntPtr memory);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr GlobalAlloc(uint flags, UIntPtr bytes);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr GlobalLock(IntPtr memory);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GlobalUnlock(IntPtr memory);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr GlobalFree(IntPtr memory);

    internal static bool TryCopy(string text)
    {
        IntPtr allocation = IntPtr.Zero;
        bool opened = false;
        try
        {
            byte[] bytes = Encoding.Unicode.GetBytes(text.Replace("\0", "").Replace("\r\n", "\n").Replace("\n", "\r\n") + "\0");
            allocation = GlobalAlloc(MoveableZeroInit, (UIntPtr)bytes.Length);
            if (allocation == IntPtr.Zero) return Fail("allocation");
            IntPtr address = GlobalLock(allocation);
            if (address == IntPtr.Zero) return Fail("lock");
            try { Marshal.Copy(bytes, 0, address, bytes.Length); }
            finally { GlobalUnlock(allocation); }
            IntPtr owner = GetActiveWindow();
            if (owner == IntPtr.Zero) return Fail("window unavailable");
            opened = OpenClipboard(owner);
            if (!opened) return Fail("open");
            if (!EmptyClipboard()) return Fail("empty");
            if (SetClipboardData(UnicodeText, allocation) == IntPtr.Zero) return Fail("set");
            allocation = IntPtr.Zero; // Ownership transferred to the OS.
            MelonLogger.Msg("[Run Profile] Copied native Unicode clipboard text");
            return true;
        }
        catch (Exception ex)
        {
            MelonLogger.Warning("[Run Profile] Clipboard: " + ex.Message);
            return false;
        }
        finally
        {
            if (opened) CloseClipboard();
            if (allocation != IntPtr.Zero) GlobalFree(allocation);
        }
    }

    private static bool Fail(string step)
    {
        MelonLogger.Warning($"[Run Profile] Clipboard {step} failed ({Marshal.GetLastWin32Error()})");
        return false;
    }
}
