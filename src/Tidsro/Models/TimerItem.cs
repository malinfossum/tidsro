namespace Tidsro.Models;

public sealed class TimerItem
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string? Label { get; set; }
    public TriggerType TriggerType { get; init; } = TriggerType.Countdown;
    public SoundChoice Sound { get; set; } = SoundChoice.None;

    // Recurring runtime (Slice 3): the weekday set this alarm repeats on. Null for countdowns and one-shots.
    public Weekdays? RecurringDays { get; set; }

    // Alarms: the wall-clock time the alarm is set to, in minutes from midnight. Read this, not
    // EndsAt's hour. On the night clocks spring forward, 02:30 does not exist, and once EndsAt has
    // been through local time (a save and a relaunch) it reads 03:30. Null for countdowns and for a
    // one-time alarm with no set time: a +5, one loaded from an older file, or one whose saved set
    // time no longer matched its fire time (a time zone change or a hand edit).
    public int? StartMinute { get; set; }

    // The set time every reader uses: StartMinute, or for an item without one the hour and minute
    // of its next time. Null only when it has neither.
    public int? SetMinute => StartMinute ?? (EndsAt is { } e ? e.Hour * 60 + e.Minute : null);

    // Timetable block (schema 5): minutes from midnight when this ends, or null for an instant.
    // Display only — the scheduler never reads it, and it is the Week tab that draws the difference.
    public int? EndMinute { get; set; }

    // Countdown runtime (Slice 1)
    public TimeSpan OriginalDuration { get; set; }
    public TimeSpan? Duration { get; set; }
    public DateTimeOffset? EndsAt { get; set; }
    public TimeSpan? PausedRemaining { get; set; }
    public TimerState State { get; set; } = TimerState.Idle;

    // Pre-alarm warning (heads-up): the persisted per-alarm opt-in, plus a transient per-occurrence guard
    // (managed inside SchedulerService; never persisted).
    public bool WarnBefore { get; set; }
    public bool WarningSent { get; set; }

    // Per-alarm on/off. A disabled alarm stays armed and persisted but never fires or warns.
    public bool IsEnabled { get; set; } = true;
}
