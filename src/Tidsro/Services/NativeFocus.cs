using System.Runtime.InteropServices;
using System.Text;

namespace Tidsro.Services;

internal static class NativeFocus
{
    [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hWnd, StringBuilder className, int maxCount);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hWnd, int attribute, out int value, int size);
    private const int DWMWA_CLOAKED = 14;

    /// <summary>Hand focus back to a window, if the user can still type into it (see <see cref="IsRestorable"/>).
    /// Otherwise focus stays where Windows puts it.</summary>
    internal static void Restore(IntPtr hWnd)
    {
        if (IsRestorable(hWnd)) SetForegroundWindow(hWnd);
    }

    internal static void SetForeground(IntPtr hWnd)
    {
        if (hWnd != IntPtr.Zero) SetForegroundWindow(hWnd);
    }

    /// <summary>True for a window the user can see and type into. False for one that is gone, hidden
    /// (Tidsro's main window closed to the tray), minimized, cloaked (the Start menu or search once
    /// closed, a window on another virtual desktop) or the taskbar: focus there would take keystrokes
    /// the user can't see.</summary>
    internal static bool IsRestorable(IntPtr hWnd)
    {
        if (hWnd == IntPtr.Zero || !IsWindowVisible(hWnd) || IsIconic(hWnd)) return false;
        if (DwmGetWindowAttribute(hWnd, DWMWA_CLOAKED, out var cloaked, sizeof(int)) == 0 && cloaked != 0) return false;
        var name = new StringBuilder(64);
        GetClassName(hWnd, name, name.Capacity);
        return name.ToString() is not ("Shell_TrayWnd" or "Shell_SecondaryTrayWnd");
    }

    /// <summary>True when the window belongs to another app, false for Tidsro's own windows (the tray
    /// icon's hidden window, the main window, a card) and for a window that no longer exists.</summary>
    internal static bool BelongsToOtherProcess(IntPtr hWnd)
    {
        if (hWnd == IntPtr.Zero || GetWindowThreadProcessId(hWnd, out var pid) == 0) return false;
        return pid != (uint)Environment.ProcessId;
    }
}
