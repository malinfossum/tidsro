using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Tidsro.Models;
using Tidsro.Services;

namespace Tidsro.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly SchedulerService _scheduler;
    private readonly ISoundService _sound;

    public ObservableCollection<TimerItemViewModel> Running { get; } = new();
    public int[] Presets { get; } = { 15, 30, 60 };

    // Whether a custom .wav is installed right now. A live read, not a snapshot: Settings can add or
    // clear one while this view-model lives, and the pickers have to follow.
    private readonly Func<bool> _hasCustomSound;

    /// <summary>Sounds offered by the timer picker.</summary>
    public SoundChoice[] SoundOptions => SoundOptionList.For(_hasCustomSound(), SelectedSound);

    /// <summary>Sounds offered by the Schedule tab's alarm picker. Separate from the timer picker's
    /// list only because each keeps its own current choice in view — see SoundOptionList.</summary>
    public SoundChoice[] AlarmSoundOptions => SoundOptionList.For(_hasCustomSound(), AlarmSound);

    /// <summary>Sounds to offer a row being edited, keeping that row's own choice in the list.</summary>
    public SoundChoice[] SoundOptionsFor(SoundChoice current) => SoundOptionList.For(_hasCustomSound(), current);

    /// <summary>Settings added or cleared the custom sound: re-read every picker's list.</summary>
    public void RefreshSoundOptions()
    {
        OnPropertyChanged(nameof(SoundOptions));
        OnPropertyChanged(nameof(AlarmSoundOptions));
    }

    [ObservableProperty] private string _customInput = "";
    [ObservableProperty] private string _label = "";
    [ObservableProperty] private string? _customError;
    [ObservableProperty] private SoundChoice _selectedSound;

    public ObservableCollection<AlarmItemViewModel> Alarms { get; } = new();

    /// <summary>The Week tab's projection. Constructed once and held for the app's lifetime.</summary>
    public TimetableViewModel Timetable { get; }

    [ObservableProperty] private string _alarmTimeInput = "";
    [ObservableProperty] private string _alarmEndInput = "";
    [ObservableProperty] private string _alarmLabel = "";
    [ObservableProperty] private string? _alarmError;
    [ObservableProperty] private SoundChoice _alarmSound;

    public RepeatOption[] RepeatOptions { get; } =
        { RepeatOption.Once, RepeatOption.Daily, RepeatOption.Weekdays, RepeatOption.Weekends, RepeatOption.Custom };

    [ObservableProperty] private RepeatOption _alarmRepeat = RepeatOption.Once;

    /// <summary>Whether the add form offers an end time. Only a repeating alarm can have one: an end
    /// is a timetable block's length, and the Week tab draws recurring alarms alone.</summary>
    public bool ShowAlarmEndInput => AlarmRepeat != RepeatOption.Once;
    [ObservableProperty] private bool _alarmWarnBefore;
    [ObservableProperty] private int _selectedTabIndex;

    public IReadOnlyList<DayToggleViewModel> AlarmDayToggles { get; } = DayToggleViewModel.Week();

    public bool ShowCustomDays => AlarmRepeat == RepeatOption.Custom;

    partial void OnAlarmRepeatChanged(RepeatOption value)
    {
        OnPropertyChanged(nameof(ShowCustomDays));
        OnPropertyChanged(nameof(ShowAlarmEndInput));
    }

    // Both derived flags depend on the selected tab, and CommunityToolkit only raises
    // SelectedTabIndex itself.
    partial void OnSelectedTabIndexChanged(int value)
    {
        OnPropertyChanged(nameof(ShowHero));
        OnPropertyChanged(nameof(ShowStrip));
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAnythingToClear))]
    private string? _missedNote;

    // Snapshot of (id, fire-time) the agenda was last built from. A recurring alarm advances its
    // EndsAt on firing without changing its id, so reconciling on ids alone would leave a stale row.
    private HashSet<(Guid Id, DateTimeOffset? EndsAt)> _agendaSignature = new();
    private HashSet<(Guid Id, DateTimeOffset? EndsAt)> AgendaSignature() =>
        _scheduler.Alarms.Select(a => (a.Id, a.EndsAt)).ToHashSet();

    // A skip also falls by itself: when a skipped time passes, EndsAt stays put but the row's
    // "Skipped" cue must change. Rather than look up every alarm's skips on every tick, the rebuild
    // stores the earliest skipped time, and the agenda holds while the clock stays between the last
    // check and that time.
    private DateTimeOffset? _earliestSkip;
    private DateTimeOffset _skipsCheckedAt;

    // The day the rows were built on. "tomorrow" is relative to it, so the rows go stale at midnight.
    private DateTime _agendaDay;

    // Only a one-time alarm says "tomorrow": a recurring row shows its days instead. Exactly
    // tomorrow, because an alarm that is off can keep a date that has already passed.
    private static bool IsTomorrow(TimerItem alarm, DateTime today) =>
        alarm.RecurringDays is null && alarm.EndsAt is { } e && e.Date == today.AddDays(1);

    // Null when nothing is skipped.
    private DateTimeOffset? EarliestSkip() => _scheduler.Alarms.Select(_scheduler.FirstSkipped).Min();

    /// <summary>Record what the agenda is built from. Must run before the rows are built.</summary>
    private void SnapshotAgenda()
    {
        _skipsCheckedAt = _scheduler.Now;
        _agendaDay = _skipsCheckedAt.Date;
        _agendaSignature = AgendaSignature();
        _earliestSkip = EarliestSkip();
    }

    private bool AgendaIsStale()
    {
        if (!AgendaSignature().SetEquals(_agendaSignature)) return true;
        var now = _scheduler.Now;
        if (now.Date != _agendaDay)
        {
            // A new day changes a row only where a one-time alarm's "tomorrow" tag comes or goes.
            // Otherwise the rows, and keyboard focus, stay in place.
            // A loop, not Any: a lambda capturing `now` would allocate a closure on every tick.
            foreach (var a in _scheduler.Alarms)
                if (IsTomorrow(a, _agendaDay) != IsTomorrow(a, now.Date)) return true;
            _agendaDay = now.Date;
        }
        if (now >= _skipsCheckedAt && (_earliestSkip is null || now < _earliestSkip)) return false;

        // The clock left the window. Forward past the earliest skip, that skip is gone. Back past
        // the last check, a skip may come back, and it would land before the stored earliest. Either
        // way the earliest moves if anything changed, and a time sync that changes nothing keeps
        // the rows, and keyboard focus, in place.
        if (EarliestSkip() != _earliestSkip) return true;
        _skipsCheckedAt = now;
        return false;
    }

    private TimerItem? _pendingDelete;
    private TimeSpan? _pendingDeleteRemaining;   // non-null when the pending item is a canceled countdown
    [ObservableProperty] private string? _pendingDeleteLabel;
    public bool HasPendingDelete => _pendingDelete is not null;

    /// <summary>Raised when the armed alarm set changes (add/edit/delete-commit) so the App persists.</summary>
    public event EventHandler? AlarmsChanged;
    /// <summary>Raised with a short message for the View to announce via UIA (no focus change).</summary>
    public event EventHandler<string>? Announcement;
    /// <summary>Raised when the user picks an agenda row to edit, so the View opens the modal Edit-alarm dialog.</summary>
    public event EventHandler<AlarmItemViewModel>? EditAlarmRequested;

    /// <summary>Raised after a row action rebuilt the agenda, which destroyed the focused control.
    /// The view puts focus back on the same control in the same alarm's new row.</summary>
    public event EventHandler<AlarmRowFocus>? AlarmRowFocusRequested;
    /// <summary>Raised after Cancel or Undo changed the timer list, which destroyed or brought back
    /// the focused button. The view focuses the named timer's Pause/Resume, or Undo.</summary>
    public event EventHandler<TimerRowFocus>? TimerRowFocusRequested;
    /// <summary>Raised just before a clock tick rebuilds the rows (midnight, a passed skip, a fired
    /// alarm), while the old rows still exist. The view notes the focused row control here and puts
    /// focus back on it after. Row actions ask for their own target instead.</summary>
    public event EventHandler? RowsRebuildingOnTick;
    /// <summary>Raised before a bulk wipe so the View can close open completion cards — their Snooze
    /// would otherwise re-arm an alarm into the schedule we are emptying.</summary>
    public event EventHandler? ClosePopupsRequested;

    public bool IsDayEmpty => Alarms.Count == 0;

    /// <summary>The countdown the bottom strip shows. SortRunning already puts active timers first in
    /// finish order and parks paused ones below, so Running[0] is "the soonest active timer, or the
    /// first paused one when nothing is active" — which is exactly what the strip should show. An
    /// IsNext-based strip would go blank the moment every timer was paused.</summary>
    public TimerItemViewModel? StripTimer => Running.FirstOrDefault();

    /// <summary>The hero countdown at the top of Quick timers. Same timer the strip would show.</summary>
    public bool ShowHero => StripTimer is not null && SelectedTabIndex == QuickTimersTab;

    /// <summary>The bottom strip exists to keep a running timer visible from the OTHER tab. On Quick
    /// timers the hero already shows it, and rendering both repeats the value on screen and reports
    /// one piece of state twice to a screen reader.</summary>
    public bool ShowStrip => StripTimer is not null && SelectedTabIndex != QuickTimersTab;

    private const int QuickTimersTab = 0;

    /// <summary>The timers the strip is not showing, or null when there is only one.</summary>
    public string? StripExtraText => Running.Count > 1 ? $"+{Running.Count - 1} more" : null;

    // Driven off the collection, not off RefreshAll: Add, CancelTimer, UndoDelete and ClearAllAlarms
    // all mutate Running directly, so a tick-driven strip would keep showing a wiped timer for up to
    // 250 ms after "Clear all alarms" — exactly when the user is looking for confirmation. This also
    // catches the Move calls in SortRunning, which change Running[0] without changing the count.
    private void RefreshStrip()
    {
        OnPropertyChanged(nameof(StripTimer));
        OnPropertyChanged(nameof(ShowStrip));
        OnPropertyChanged(nameof(ShowHero));
        OnPropertyChanged(nameof(StripExtraText));
        MarkHero();
    }

    /// <summary>Flag the one timer whose countdown the hero card is already rendering, so its row in
    /// the list below can drop its own numerals. The hero and the Running list are bound to the SAME
    /// collection, so without this the countdown sits on screen twice on Quick timers — the
    /// duplication that collapsing the strip there was meant to prevent.
    ///
    /// Only the numerals go. The row itself stays, with its pause/reset/cancel buttons bound to their
    /// own item, its label, its finish time, its sound tag and its IsNext dot. Hiding the whole row
    /// cost all of that, and it collapsed a focusable subtree out from under the caret whenever a
    /// resumed timer sorted to the front — the failure MainWindow's RescueFocusFromHiddenPanel exists
    /// to prevent for panels. A TextBlock cannot hold focus, so hiding only that is inert.
    ///
    /// Marking at the item level is deliberate: re-projecting the ItemsSource as Running.Skip(1) would
    /// hand the ItemsControl a new collection on every one-second tick, rebuilding every container and
    /// restarting the rows' fade-in. Only Running[0] can be the hero's, so no tab check is needed —
    /// the hero and the list live in the same panel and appear together.</summary>
    private void MarkHero()
    {
        var hero = StripTimer;
        foreach (var vm in Running) vm.IsCountdownInHero = ReferenceEquals(vm, hero);
    }

    /// <summary>True when Settings' "Clear all alarms" would actually change anything: armed alarms,
    /// running timers, or a missed note left over from a one-shot alarm that fired while away (the
    /// note has no armed alarm behind it, so alarmCount alone would miss it).</summary>
    public bool HasAnythingToClear => _scheduler.Alarms.Count + _scheduler.Running.Count > 0 || MissedNote is not null;

    /// <param name="hasCustomSound">Whether a user-supplied .wav is installed. Required rather than
    /// optional on purpose: a trailing optional parameter on an arm method is what quietly lost every
    /// imported end time in v2.5.0, so the compiler names each call site instead.</param>
    public MainViewModel(SchedulerService scheduler, ISoundService sound, SoundChoice defaultSound,
        Func<bool> hasCustomSound)
    {
        _scheduler = scheduler;
        _sound = sound;
        _hasCustomSound = hasCustomSound;
        _selectedSound = defaultSound;   // seed the picker from the global default; per-timer override lives here after
        _alarmSound = defaultSound;   // the alarm sound picker starts at the global default too
        // No AlarmsChanged hook for the week. That event means "the alarm set is now worth writing to
        // disk", which is not the same question as "does the week still draw what the scheduler
        // holds" — DeleteAlarm deliberately does NOT raise it, because the delete is not committed
        // until the undo window closes, and the week was consequently stale for the whole nine
        // seconds. RebuildAgenda is the honest funnel: it runs on every path that changes what is
        // armed, including delete and undo. See RebuildAgenda.
        Timetable = new TimetableViewModel(scheduler);
        Running.CollectionChanged += (_, e) =>
        {
            // A row removed from the collection is not the hero's, and MarkHero only walks what is
            // still in Running — so unmark the departing rows here. (Clear() reports no OldItems,
            // but it discards every row anyway.)
            if (e.OldItems is not null)
                foreach (TimerItemViewModel row in e.OldItems) row.IsCountdownInHero = false;
            RefreshStrip();
        };
    }

    // The Settings "default sound" changed: move the picker to match (last edit wins with a manual per-timer pick).
    public void SetDefaultSound(SoundChoice sound) => SelectedSound = sound;

    // Restores Ctrl+Tab: the header-only TabControl template puts the panels beside Tabs rather than
    // inside it, so a keypress in a panel never reaches the control's own Ctrl+Tab handler. Bound from
    // a window-level KeyBinding instead, and testable here without a window. AppSettings.TabCount, not
    // a literal 2, so the Week tab needs no change to this wrap.
    [RelayCommand]
    private void AdvanceTab() => SelectedTabIndex = (SelectedTabIndex + 1) % AppSettings.TabCount;

    [RelayCommand(CanExecute = nameof(CanPreviewSound))]
    private void PreviewSound() => Preview(SelectedSound);
    private bool CanPreviewSound() => SelectedSound != SoundChoice.None;   // nothing to hear when silent

    partial void OnSelectedSoundChanged(SoundChoice value) => PreviewSoundCommand.NotifyCanExecuteChanged();

    // The "Your day" sound picker has its own preview, gated on AlarmSound (independent of the timer sound above).
    [RelayCommand(CanExecute = nameof(CanPreviewAlarmSound))]
    private void PreviewAlarmSound() => Preview(AlarmSound);
    private bool CanPreviewAlarmSound() => AlarmSound != SoundChoice.None;   // nothing to hear when silent

    // The preview this window started, so hiding the window can end it: My sound can run for minutes.
    private int _previewId;

    private void Preview(SoundChoice choice)
    {
        StopPreview();
        _previewId = _sound.Play(choice);
    }

    /// <summary>Stop this window's preview if it is still playing. Called when the window hides to the tray.</summary>
    public void StopPreview()
    {
        if (_previewId == 0) return;
        _sound.Stop(_previewId);
        _previewId = 0;
    }

    partial void OnAlarmSoundChanged(SoundChoice value) => PreviewAlarmSoundCommand.NotifyCanExecuteChanged();

    [RelayCommand]
    private void StartPreset(int minutes) =>
        Add(TimeSpan.FromMinutes(minutes));

    [RelayCommand]
    private void StartCustom()
    {
        if (!CountdownRules.TryParse(CustomInput, out var d, out var error))
        { CustomError = error; return; }
        CustomError = null;
        Add(d);
        CustomInput = "";
    }

    private void Add(TimeSpan duration)
    {
        var item = _scheduler.StartCountdown(duration, CleanLabel(Label), SelectedSound);
        Running.Add(new TimerItemViewModel(item, _scheduler));
        Label = "";   // consumed by this timer — clear so it can't carry into the next one (preset or custom)
        SortRunning();
        MarkNextRunning();
    }

    private static string CapitalizeFirst(string s) =>
        s.Length == 0 ? s : char.ToUpper(s[0]) + s[1..];

    // Capitalized, then held to the same rule the data file applies on load, so a label never changes
    // between what shows now and what the next launch reads back. Null when blank.
    private static string? CleanLabel(string? raw) =>
        string.IsNullOrWhiteSpace(raw) ? null : TidsroData.NormalizeLabel(CapitalizeFirst(raw.Trim()));

    // Flag the active timer that will reach zero soonest, so the View highlights it like the agenda's
    // "next" alarm. Only Running timers qualify — a paused or already-fired countdown isn't what fires next.
    private void MarkNextRunning()
    {
        var next = Running
            .Where(vm => vm.Item.State == TimerState.Running)
            .OrderBy(vm => _scheduler.Remaining(vm.Item))
            .FirstOrDefault();
        foreach (var vm in Running)
            vm.IsNext = ReferenceEquals(vm, next);
    }

    // Stack the active timers soonest-first, like the agenda; paused timers aren't counting down, so they
    // park below the active ones. Reorder in place with Move so a focused row keeps focus and its
    // screen-reader state — rebuilding the collection each tick would drop both. Running countdowns never
    // change relative order, so this is a no-op on almost every tick (only an add, pause, or resume shifts it).
    private void SortRunning()
    {
        var desired = Running
            .OrderBy(vm => vm.Item.State == TimerState.Running ? 0 : 1)
            .ThenBy(vm => _scheduler.Remaining(vm.Item))
            .ToList();
        for (var i = 0; i < desired.Count; i++)
        {
            var current = Running.IndexOf(desired[i]);
            if (current != i) Running.Move(current, i);
        }
    }

    [RelayCommand]
    private void CancelTimer(TimerItemViewModel? row)
    {
        if (row is null) return;
        CommitPendingDelete();                       // only one outstanding undo at a time
        var item = row.Item;
        var remaining = _scheduler.Remaining(item);  // capture BEFORE canceling
        var index = Running.IndexOf(row);
        _scheduler.Cancel(item);
        Running.Remove(row);                         // instant removal — no 1s tick lag
        MarkNextRunning();                           // highlight jumps to the new soonest at once
        if (item.State == TimerState.Fired)
        {
            // It already rang, so there is nothing to count down again. Restoring it would leave a
            // 00:00 row that never fires and never clears, so canceling it is final.
            Announce("Timer canceled");
            RequestFocusAfterCancel(index, undoable: false);
            return;
        }
        _pendingDelete = item;
        _pendingDeleteRemaining = remaining;
        PendingDeleteLabel = $"Timer canceled{(string.IsNullOrEmpty(item.Label) ? "" : $" · {item.Label}")}";
        OnPropertyChanged(nameof(HasPendingDelete));
        Announce("Timer canceled");
        RequestFocusAfterCancel(index, undoable: true);
    }

    // The canceled row took its focused Cancel button with it. Focus goes to Pause/Resume on the timer
    // now in its place, or the nearest one before it, or the nearest after, or Undo when none is left. Not Cancel: one more
    // Space press would cancel a second timer and commit the first, and only the latest is undoable.
    // Timers that already rang are passed over: their rows go once their cards close, taking focus
    // with them. A fired timer leaves no Undo: with no timer to focus either, nothing is left.
    private void RequestFocusAfterCancel(int index, bool undoable)
    {
        var next = Running.Skip(index).Take(1).Concat(Running.Take(index).Reverse()).Concat(Running.Skip(index + 1))
            .FirstOrDefault(r => r.Item.State != TimerState.Fired);
        TimerRowFocusRequested?.Invoke(this,
            next is not null ? TimerRowFocus.PauseResumeOf(next.Item.Id)
            : undoable ? TimerRowFocus.Undo
            : TimerRowFocus.None);
    }

    public void RefreshAll()
    {
        // drop rows whose underlying timer is no longer running (canceled/fired+dismissed)
        for (var i = Running.Count - 1; i >= 0; i--)
        {
            if (!_scheduler.Running.Contains(Running[i].Item)) Running.RemoveAt(i);
            else Running[i].Refresh();
        }

        // reconcile: Snooze/Restart add items to the scheduler directly (no row),
        // so give every running timer without a row a fresh one — otherwise a
        // +5/Restart countdown runs headless until it fires (can't see/pause/cancel)
        foreach (var item in _scheduler.Running)
            if (!Running.Any(vm => vm.Item == item))
                Running.Add(new TimerItemViewModel(item, _scheduler));

        SortRunning();       // keep the soonest-first order current as timers are added, pause, or resume
        MarkNextRunning();   // keep the "next" highlight current as timers count down, pause, or fire

        // Reconcile the alarm agenda only when it actually changed — an add/remove/one-shot fire (ids)
        // or a recurring roll-forward (EndsAt). Otherwise leave the collection alone so focus and
        // announcements aren't disrupted every second. The same signature also catches an alarm armed
        // straight on the scheduler (Snooze/Restart-style, bypassing AlarmsChanged) for the Week tab.
        if (AgendaIsStale())
        {
            RowsRebuildingOnTick?.Invoke(this, EventArgs.Empty);   // the view notes the focused row control
            RebuildAgenda();                                       // rebuilds the week too
        }

        Timetable.RefreshForTick();
    }

    // Add-only now: editing happens in the modal Edit-alarm dialog (see BeginEditAlarm / ApplyAlarmEdit).
    [RelayCommand]
    private void AddAlarm()
    {
        CommitPendingDelete();
        var days = ResolveDays();
        // Custom with nothing ticked would otherwise fall through as a one-shot, silently.
        if (AlarmRepeat == RepeatOption.Custom && days == Weekdays.None)
        { AlarmError = "Pick at least one day."; return; }

        // A one-shot has no end to give: end times are a timetable feature, drawn for recurring alarms only.
        var endInput = days == Weekdays.None ? null : AlarmEndInput;
        if (!ClockTimeRules.TryParseWindow(AlarmTimeInput, endInput, out var hour, out var minute, out var endMinute, out var error))
        { AlarmError = error; return; }
        AlarmError = null;

        var label = CleanLabel(AlarmLabel);

        if (days == Weekdays.None)
        {
            var fireAt = ClockTimeRules.ComputeFireAt(_scheduler.Now, _scheduler.Zone, hour, minute);
            _scheduler.ArmClockAlarm(fireAt, label, AlarmSound, warnBefore: AlarmWarnBefore,
                startMinute: hour * 60 + minute);
            Announce($"Alarm added for {fireAt:HH\\:mm}");
        }
        else
        {
            _scheduler.ArmRecurringAlarm(hour, minute, days, label, AlarmSound, warnBefore: AlarmWarnBefore,
                endMinute: endMinute);
            Announce($"Alarm added for {hour:00}:{minute:00}, {RecurrenceRules.CadenceLabel(days)}");
        }

        RebuildAgenda();
        ClearEditor();
        AlarmsChanged?.Invoke(this, EventArgs.Empty);
    }

    // Custom uses the picked toggles; every other option is a fixed preset (Once -> None -> one-shot).
    private Weekdays ResolveDays() => AlarmRepeat == RepeatOption.Custom
        ? AlarmDayToggles.Where(t => t.IsSelected).Aggregate(Weekdays.None, (acc, t) => acc | t.Flag)
        : RecurrenceRules.DaysFor(AlarmRepeat, Weekdays.None);

    [RelayCommand]
    private void BeginEditAlarm(AlarmItemViewModel? row)
    {
        if (row is null) return;
        CommitPendingDelete();                 // settle any outstanding undo first
        EditAlarmRequested?.Invoke(this, row);
    }

    /// <summary>For the Edit dialog: the skipped dates this edit would ring on after all. Empty when
    /// the alarm is gone or nothing is lost.</summary>
    public IReadOnlyList<DateOnly> PreviewLostSkips(Guid id, int hour, int minute, Weekdays days) =>
        _scheduler.Alarms.FirstOrDefault(a => a.Id == id) is { } existing
            ? _scheduler.PreviewLostSkips(existing, hour, minute, days)
            : [];

    // Called by the Edit-alarm dialog on Save. Replaces the alarm in place (same Id), normalizing the
    // label like the add path. Mirrors the former in-place edit branch.
    public void ApplyAlarmEdit(Guid id, int hour, int minute, Weekdays days, string? label, SoundChoice sound,
        bool warnBefore, int? endMinute = null)
    {
        var existing = _scheduler.Alarms.FirstOrDefault(a => a.Id == id);
        // An edit re-arms from scratch, which on its own would switch an alarm that is Off back on and
        // silently undo a skip. Carry both across. The skip travels as dates, so a new time or new days
        // still pass over the days that were skipped, never just the same number of occurrences.
        var enabled = existing?.IsEnabled ?? true;
        var skippedDates = existing is null ? [] : _scheduler.SkippedDates(existing);
        if (existing is not null) _scheduler.RemoveAlarm(existing);
        var clean = CleanLabel(label);
        TimerItem rearmed;
        string announcement;
        if (days == Weekdays.None)
        {
            var fireAt = ClockTimeRules.ComputeFireAt(_scheduler.Now, _scheduler.Zone, hour, minute);
            rearmed = _scheduler.ArmClockAlarm(fireAt, clean, sound, id, warnBefore: warnBefore, enabled: enabled,
                startMinute: hour * 60 + minute);
            announcement = $"Alarm updated for {fireAt:HH\\:mm}";
        }
        else
        {
            rearmed = _scheduler.ArmRecurringAlarm(hour, minute, days, clean, sound, id, warnBefore: warnBefore,
                enabled: enabled, endMinute: endMinute);
            announcement = $"Alarm updated for {hour:00}:{minute:00}, {RecurrenceRules.CadenceLabel(days)}";
        }
        var lost = _scheduler.ReapplySkips(rearmed, skippedDates);
        if (lost.Count > 0)
            announcement += $". The skip no longer applies to {RecurrenceRules.ShortDates(lost)}";
        Announce(announcement);
        RebuildAgenda();
        AlarmsChanged?.Invoke(this, EventArgs.Empty);
        // The view runs this once the dialog has closed and the main window is active again.
        AlarmRowFocusRequested?.Invoke(this, new AlarmRowFocus(id, AlarmRowAction.Edit));
    }

    [RelayCommand]
    private void DeleteAlarm(AlarmItemViewModel? row)
    {
        if (row is null) return;
        CommitPendingDelete();                 // only one outstanding undo at a time

        var item = row.Item;
        var match = Alarms.FirstOrDefault(r => r.Item.Id == item.Id);   // by id: a row from an older build still counts
        var index = match is null ? -1 : Alarms.IndexOf(match);
        _scheduler.RemoveAlarm(item);          // disarm at once: it can't fire during the undo window
        _pendingDelete = item;
        _pendingDeleteRemaining = null;        // this is an alarm (re-armed on undo, not a countdown)
        PendingDeleteLabel = $"Deleted {row.TimeText}{(string.IsNullOrEmpty(row.Item.Label) ? "" : $" · {row.Item.Label}")}";
        OnPropertyChanged(nameof(HasPendingDelete));

        RebuildAgenda();
        Announce($"Alarm at {row.TimeText} deleted");
        // Note: not persisted yet. The on-disk record survives until CommitPendingDelete (auto-timeout / quit).

        // Focus goes to the row that took this one's place, or the one above when it was the last, or
        // Undo when none is left. On Edit, not Delete: another Space on Delete would commit this
        // delete and remove a second alarm, and only the latest delete can be undone.
        AlarmRowFocusRequested?.Invoke(this, Alarms.Count == 0
            ? new AlarmRowFocus(Guid.Empty, AlarmRowAction.UndoDelete)
            : new AlarmRowFocus(Alarms[Math.Clamp(index, 0, Alarms.Count - 1)].Item.Id, AlarmRowAction.Edit));
    }

    /// <summary>Wipe every countdown, alarm and missed note. Walks the scheduler rather than the view:
    /// SaveData persists from _scheduler.Alarms, so anything the agenda hasn't caught up with would
    /// survive the wipe and be written straight back. Called from Settings; confirmation happens there.</summary>
    public void ClearAllAlarms()
    {
        CommitPendingDelete();                 // settle any outstanding undo first
        ClosePopupsRequested?.Invoke(this, EventArgs.Empty);

        foreach (var item in _scheduler.Running.ToList()) _scheduler.Cancel(item);
        foreach (var item in _scheduler.Alarms.ToList()) _scheduler.Cancel(item);

        Running.Clear();
        Alarms.Clear();
        MissedNote = null;
        // ClearAllAlarms manages Alarms itself rather than going through RebuildAgenda (clearing a
        // collection is cheaper than re-deriving an empty one), so it owes RebuildAgenda's two other
        // duties by hand: re-project the week, and resync the signature so the next RefreshAll tick
        // does not mismatch against the now-empty scheduler and redo the whole thing 250 ms later.
        Timetable.Rebuild();
        SnapshotAgenda();

        OnPropertyChanged(nameof(IsDayEmpty));
        AlarmsChanged?.Invoke(this, EventArgs.Empty);
        Announce("All alarms cleared");
    }

    /// <summary>Replace the whole schedule with an imported one. This is ClearAllAlarms with an arming
    /// pass on the end, and it keeps that method's three invariants: walk the scheduler rather than the
    /// derived view collections (SaveData persists from the scheduler, so anything the agenda has not
    /// caught up with would survive and be written straight back), disarm before emptying so nothing
    /// can fire from the tick in between, and close open cards first — an open card's Snooze would
    /// re-arm into the set we are about to discard.</summary>
    public void ReplaceAllAlarms(IEnumerable<AlarmRecord> alarms, IEnumerable<RecurringAlarmRecord> recurring)
    {
        CommitPendingDelete();                 // settle any outstanding undo first
        ClosePopupsRequested?.Invoke(this, EventArgs.Empty);

        foreach (var item in _scheduler.Running.ToList()) _scheduler.Cancel(item);
        foreach (var item in _scheduler.Alarms.ToList()) _scheduler.Cancel(item);

        Running.Clear();
        Alarms.Clear();
        MissedNote = null;

        var armed = 0;
        foreach (var r in alarms)
        {
            // A residual bad record must never abort the import — the same posture as launch.
            try
            {
                _scheduler.ArmClockAlarm(LocalToOffset(r.FireAt), r.Label, r.Sound, r.Id, r.WarnBefore, r.Enabled,
                    r.StartMinute);
                armed++;
            }
            catch { /* skip it and keep going */ }
        }

        foreach (var r in recurring)
        {
            try
            {
                _scheduler.ArmRecurringAlarm(r.Hour, r.Minute, r.Days, r.Label, r.Sound, r.Id,
                    LocalToOffset(r.NextFireAt), r.WarnBefore, r.Enabled, r.EndMinute);
                armed++;
            }
            catch { /* skip it and keep going */ }
        }

        RebuildAgenda();
        OnPropertyChanged(nameof(IsDayEmpty));
        AlarmsChanged?.Invoke(this, EventArgs.Empty);
        Announce(armed == 1 ? "Imported 1 alarm" : $"Imported {armed} alarms");
    }

    // A persisted alarm time is a wall-clock local time; tag it Local before lifting to DateTimeOffset
    // so the scheduler compares against the right instant. Mirrors App's loader.
    private static DateTimeOffset LocalToOffset(DateTime local) =>
        new(DateTime.SpecifyKind(local, DateTimeKind.Local));

    [RelayCommand]
    private void ToggleAlarm(AlarmItemViewModel? row)
    {
        if (row is null) return;
        CommitPendingDelete();                          // settle any outstanding undo first
        var item = row.Item;
        _scheduler.SetEnabled(item, !item.IsEnabled);   // switched on after its time, it moves to its next one
        RebuildAgenda();
        AlarmsChanged?.Invoke(this, EventArgs.Empty);   // the on/off change is persisted
        // A one-time alarm switched on after its time moves to its next one, which is tomorrow when
        // its clock time has passed today. Say so, since the toggle's name carries no day.
        var when = item.IsEnabled && IsTomorrow(item, _agendaDay) ? " for tomorrow" : "";
        Announce($"Alarm at {row.TimeText} turned {(item.IsEnabled ? "on" : "off")}{when}");
        AlarmRowFocusRequested?.Invoke(this, new AlarmRowFocus(item.Id, AlarmRowAction.Toggle));
    }

    [RelayCommand]
    private void SkipAlarm(AlarmItemViewModel? row)
    {
        if (row is null) return;
        CommitPendingDelete();                          // settle any outstanding undo first
        var item = row.Item;
        if (item.EndsAt is not { } skipped) return;
        if (!_scheduler.SkipNext(item))
        {
            // Only the cap refuses a row that offers Skip; say so rather than ignore the press.
            if (row.CanSkip) Announce($"Cannot skip more than {SchedulerService.MaxSkips} occurrences ahead");
            return;
        }
        RebuildAgenda();
        AlarmsChanged?.Invoke(this, EventArgs.Empty);   // the new next time is what gets saved
        Announce($"Skipped the alarm at {row.TimeText} on {RecurrenceRules.ShortDate(skipped)}. Next: {DescribeNext(item)}");
        AlarmRowFocusRequested?.Invoke(this, new AlarmRowFocus(item.Id, AlarmRowAction.Skip));
    }

    [RelayCommand]
    private void UndoSkipAlarm(AlarmItemViewModel? row)
    {
        if (row is null) return;
        CommitPendingDelete();
        var item = row.Item;
        if (!_scheduler.UndoSkip(item)) return;
        RebuildAgenda();
        AlarmsChanged?.Invoke(this, EventArgs.Empty);
        Announce($"Skip undone. Next: {DescribeNext(item)}");
        AlarmRowFocusRequested?.Invoke(this, new AlarmRowFocus(item.Id, AlarmRowAction.UndoSkip));
    }

    private static string DescribeNext(TimerItem item) =>
        item.EndsAt is { } next ? $"{RecurrenceRules.ShortDate(next)} {next:HH\\:mm}" : "";

    [RelayCommand]
    private void UndoDelete()
    {
        if (_pendingDelete is not { } item) return;
        if (item.TriggerType == TriggerType.Countdown)
        {
            // The same item, not a new countdown: a new one would take the remaining time as its full
            // duration and come back running even when it was paused.
            _scheduler.RestoreCountdown(item, _pendingDeleteRemaining ?? TimeSpan.Zero);
            Running.Add(new TimerItemViewModel(item, _scheduler));
            SortRunning();
            MarkNextRunning();
            Announce("Timer restored");
        }
        else if (item.RecurringDays is { } days && item.EndsAt is { } next && item.SetMinute is { } start)
        {
            _scheduler.ArmRecurringAlarm(start / 60, start % 60, days, item.Label, item.Sound, item.Id, next,
                item.WarnBefore, item.IsEnabled, item.EndMinute);
            RebuildAgenda();
            Announce("Alarm restored");
            // No persist needed: the record was never removed from disk.
        }
        else if (item.EndsAt is { } fireAt)
        {
            _scheduler.ArmClockAlarm(fireAt, item.Label, item.Sound, item.Id, item.WarnBefore, item.IsEnabled,
                item.StartMinute);   // re-arm; next tick re-checks grace if past
            RebuildAgenda();
            Announce("Alarm restored");
            // No persist needed: the record was never removed from disk.
        }
        _pendingDelete = null;
        _pendingDeleteRemaining = null;
        PendingDeleteLabel = null;
        OnPropertyChanged(nameof(HasPendingDelete));
        // Undo hides itself with the bar, so focus goes to the restored row. The view's landing for the
        // hidden bar steps aside while this request is on its way. A restored timer gets its Pause/Resume,
        // not Cancel: one more Space press would cancel it again.
        if (Alarms.Any(r => r.Item.Id == item.Id))
            AlarmRowFocusRequested?.Invoke(this, new AlarmRowFocus(item.Id, AlarmRowAction.Edit));
        else if (Running.Any(r => r.Item.Id == item.Id))
            TimerRowFocusRequested?.Invoke(this, TimerRowFocus.PauseResumeOf(item.Id));
    }

    /// <summary>Finalize an outstanding delete: for alarms, it leaves disk now. Called on timeout, on quit, or before another action.</summary>
    public void CommitPendingDelete()
    {
        if (_pendingDelete is not { } item) return;
        var wasAlarm = item.TriggerType is TriggerType.ClockTime or TriggerType.Recurring;
        _pendingDelete = null;
        _pendingDeleteRemaining = null;
        PendingDeleteLabel = null;
        OnPropertyChanged(nameof(HasPendingDelete));
        if (wasAlarm) AlarmsChanged?.Invoke(this, EventArgs.Empty);   // disk now reflects the alarm removal
    }

    private void ClearEditor()
    {
        AlarmTimeInput = "";
        AlarmEndInput = "";
        AlarmLabel = "";
        AlarmError = null;
        AlarmRepeat = RepeatOption.Once;
        foreach (var t in AlarmDayToggles) t.IsSelected = false;
        AlarmWarnBefore = false;
    }

    private void Announce(string message) => Announcement?.Invoke(this, message);

    /// <summary>Record an alarm that expired beyond the grace (sleep or app-closed) as one quiet line.</summary>
    public void AddMissed(TimerItem item)
    {
        var time = item.EndsAt is null ? "" : AlarmItemViewModel.SetTimeText(item);
        var label = string.IsNullOrWhiteSpace(item.Label) ? "Alarm" : item.Label!.Trim();
        var line = $"{label} · {time}";
        MissedNote = MissedNote is null
            ? $"Missed while away: {line}"
            : $"{MissedNote}; {line}";
        Announce($"Missed while away: {line}");
    }

    [RelayCommand]
    private void DismissMissedNote() => MissedNote = null;

    /// <summary>Rebuild the agenda from the scheduler's armed alarms: sorted, with tomorrow/next cues.
    ///
    /// <para>Also re-projects the Week tab, and this is the ONLY place that does for anything short of
    /// a bulk wipe. Both views read the same scheduler set, so anything that moves one moves the
    /// other; hanging the week off AlarmsChanged instead left DeleteAlarm — which does not raise it,
    /// because the record stays on disk through the undo window — drawing a deleted alarm for nine
    /// seconds, with RefreshAll's signature gate comparing equal on every tick in between because
    /// this method resyncs it.</para></summary>
    private void RebuildAgenda()
    {
        // First: the clock is read before the rows, so a skip that passes mid-build is still the
        // stored earliest one and the next tick rebuilds. Taken after, a row could keep that skip.
        SnapshotAgenda();

        // Enabled alarms first, in fire-time order.
        var enabled = _scheduler.Alarms
            .Where(a => a.IsEnabled)
            .OrderBy(a => a.EndsAt)
            .ThenBy(a => a.Label)
            .ThenBy(a => a.Id);
        // Disabled alarms park below, ordered by time-of-day — a disabled recurring alarm's date can
        // be stale (frozen while off), so the full timestamp would mis-sort it.
        var disabled = _scheduler.Alarms
            .Where(a => !a.IsEnabled)
            .OrderBy(a => a.SetMinute)
            .ThenBy(a => a.Label)
            .ThenBy(a => a.Id);
        var ordered = enabled.Concat(disabled).ToList();

        Alarms.Clear();
        for (var i = 0; i < ordered.Count; i++)
        {
            var a = ordered[i];
            var isTomorrow = IsTomorrow(a, _agendaDay);
            var isNext = i == 0 && a.IsEnabled;   // a disabled alarm is never "next"
            Alarms.Add(new AlarmItemViewModel(a, isTomorrow, isNext, _scheduler.SkippedCount(a)));
        }
        OnPropertyChanged(nameof(IsDayEmpty));
        Timetable.Rebuild();
    }
}
