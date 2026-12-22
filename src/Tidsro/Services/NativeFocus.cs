using System.Runtime.InteropServices;

namespace Tidsro.Services;

internal static class NativeFocus
{
    [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    internal static void Restore(IntPtr hWnd) => SetForeground(hWnd);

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
