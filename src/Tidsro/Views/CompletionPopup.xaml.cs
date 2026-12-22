using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using Tidsro.Services;
using Tidsro.ViewModels;

namespace Tidsro.Views;

public partial class CompletionPopup : Window
{
    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hWnd, int nIndex);
    [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
    private const int GWL_EXSTYLE = -20, WS_EX_NOACTIVATE = 0x08000000;

    private readonly PopupViewModel _vm;
    private IntPtr _previousForeground;
    private bool _suppressFocusRestore;
    private bool _focusedForKeyboard;   // set by the hotkey or the tray item, cleared when the card loses activation

    public CompletionPopup(PopupViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        vm.CloseRequested += (_, _) => Close();

        // remember who had focus so we can return it on dismiss
        _previousForeground = NativeFocus.GetForegroundWindow();

        SourceInitialized += (_, _) =>
        {
            var h = new WindowInteropHelper(this).Handle;
            SetWindowLong(h, GWL_EXSTYLE, GetWindowLong(h, GWL_EXSTYLE) | WS_EX_NOACTIVATE);
        };

        // FocusForKeyboard clears NOACTIVATE to grab focus; re-arm it on blur so the
        // card returns to its calm, non-focus-stealing behavior
        Deactivated += (_, _) =>
        {
            _focusedForKeyboard = false;
            var h = new WindowInteropHelper(this).Handle;
            if (h != IntPtr.Zero)
                SetWindowLong(h, GWL_EXSTYLE, GetWindowLong(h, GWL_EXSTYLE) | WS_EX_NOACTIVATE);
        };

        // reveal actions on hover OR keyboard focus anywhere in the card
        MouseEnter += (_, _) => Actions.Opacity = 1;
        MouseLeave += (_, _) => { if (!IsKeyboardFocusWithin) Actions.Opacity = 0; };
        IsKeyboardFocusWithinChanged += (_, e) => { if ((bool)e.NewValue) Actions.Opacity = 1; else if (!IsMouseOver) Actions.Opacity = 0; };

        Loaded += (_, _) =>
        {
            UiaNotifier.Announce(this, _vm.AnnouncementText);
            if (!SystemParameters.ClientAreaAnimation)   // reduced motion -> no fade/slide
            {
                Opacity = 1;
                if (Root.RenderTransform is System.Windows.Media.TranslateTransform t0) t0.Y = 0;
                return;
            }
            Opacity = 0;
            var dur = (Duration)FindResource("DurationBase");
            BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(0, 1, dur)
            { EasingFunction = new System.Windows.Media.Animation.CubicEase() });
            if (Root.RenderTransform is System.Windows.Media.TranslateTransform tt)
                tt.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty,
                    new System.Windows.Media.Animation.DoubleAnimation(12, 0, dur)
                    { EasingFunction = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut } });
        };
        // Hand focus back only when the hotkey (or the tray item) gave this card focus and it still has
        // it. A card that closes in the background (at its alarm's fire time, or by a mouse click, which
        // never makes it the foreground window) leaves focus where the user has put it since, not on the
        // window that was in front when the card appeared, up to five minutes earlier (#83). Being in
        // front is not enough on its own: a UI Automation Invoke (a screen reader pressing Dismiss)
        // makes the card the foreground window just before it closes.
        Closing += (_, _) =>
        {
            var h = new WindowInteropHelper(this).Handle;
            if (!_focusedForKeyboard || h == IntPtr.Zero || NativeFocus.GetForegroundWindow() != h)
                _suppressFocusRestore = true;
        };
        Closed += (_, _) => { if (!_suppressFocusRestore) NativeFocus.Restore(_previousForeground); };
    }

    /// <summary>Never hand focus back when this card closes, however it closes. For a card shown
    /// while Tidsro itself is in front, where the window it captured is Tidsro.</summary>
    public void KeepFocusOnClose() => _suppressFocusRestore = true;

    /// <summary>Close without restoring the window that was foreground when this card appeared. Used
    /// when a bulk wipe closes every open card at once — restoring each card's own captured foreground
    /// (often a different, unrelated app) would push the modal Settings dialog behind it.</summary>
    public void CloseWithoutRestoringFocus()
    {
        KeepFocusOnClose();
        Close();
    }

    // The window to hand focus back to when the hotkey (or the tray item) pulls this card into focus.
    // The constructor captured the window in front when the card appeared, up to five minutes ago; the
    // hotkey is pressed from wherever the user is now. So another app's window wins, and so does one of
    // Tidsro's own visible windows (the main window, Settings). A card the hotkey focused earlier hands
    // over its own target: it may be gone by the time this one closes. The tray item leaves Tidsro's
    // hidden tray window in front, which is no place to return to: the constructor's capture stays.
    private IntPtr RestoreTargetFrom(IntPtr foreground)
    {
        if (NativeFocus.BelongsToOtherProcess(foreground)) return foreground;
        if (foreground == IntPtr.Zero) return _previousForeground;
        return HwndSource.FromHwnd(foreground)?.RootVisual switch
        {
            CompletionPopup card when ReferenceEquals(card, this) => _previousForeground,
            CompletionPopup card => card._previousForeground,
            Window { IsVisible: true } => foreground,
            _ => _previousForeground,
        };
    }

    /// <summary>Called by the global hotkey: pull this card into keyboard focus on demand.</summary>
    public void FocusForKeyboard()
    {
        // Activate() can't focus a WS_EX_NOACTIVATE window; clear the flag first, then
        // foreground + activate so WPF keyboard focus actually lands (Tab works on first press)
        var h = new WindowInteropHelper(this).Handle;
        _previousForeground = RestoreTargetFrom(NativeFocus.GetForegroundWindow());
        SetWindowLong(h, GWL_EXSTYLE, GetWindowLong(h, GWL_EXSTYLE) & ~WS_EX_NOACTIVATE);
        NativeFocus.SetForeground(h);
        Activate();   // now allowed (flag cleared) — ensures WPF activates the window
        // After Activate, so a Deactivated from an earlier activation can't clear it. Windows may refuse
        // the foreground (another app holds the lock): then no Deactivated will come to re-arm the flag,
        // so re-arm it here and leave the card calm.
        _focusedForKeyboard = NativeFocus.GetForegroundWindow() == h;
        if (_focusedForKeyboard)
            _suppressFocusRestore = false;   // KeepFocusOnClose was about the old target; this one is fresh
        else
            SetWindowLong(h, GWL_EXSTYLE, GetWindowLong(h, GWL_EXSTYLE) | WS_EX_NOACTIVATE);
        Actions.Opacity = 1;
        Keyboard.Focus(DismissX);   // Deactivated re-arms NOACTIVATE on blur
    }
}
