using System.Runtime.InteropServices;

namespace Tidsro.Services;

internal static class NativeFocus
{
    [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);

    /// <summary>Hand focus back to a window, if it is still on screen. A window hidden since (Tidsro's
    /// main window closed to the tray) would take keystrokes the user can't see, and one that is gone
    /// can't take focus at all; either way focus stays where Windows puts it.</summary>
    internal static void Restore(IntPtr hWnd)
    {
        if (hWnd != IntPtr.Zero && IsWindowVisible(hWnd)) SetForegroundWindow(hWnd);
    }

    internal static void SetForeground(IntPtr hWnd)
    {
        if (hWnd != IntPtr.Zero) SetForegroundWindow(hWnd);
    }

    /// <summary>True when the window belongs to another app, false for Tidsro's own windows (the tray
    /// icon's hidden window, the main window, a card) and for a window that no longer exists.</summary>
    internal static bool BelongsToOtherProcess(IntPtr hWnd)
    {
        if (hWnd == IntPtr.Zero || GetWindowThreadProcessId(hWnd, out var pid) == 0) return false;
        return pid != (uint)Environment.ProcessId;
    }
}
