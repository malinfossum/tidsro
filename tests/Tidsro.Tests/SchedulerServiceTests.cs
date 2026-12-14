using Tidsro.Models;
using Tidsro.Services;
using Xunit;

namespace Tidsro.Tests;

public class SchedulerServiceTests
{
    private static (SchedulerService s, FakeClock c) New()
    {
        var c = new FakeClock();
        return (new SchedulerService(c), c);
    }

    [Fact]
    public void StartCountdown_adds_a_running_item()
    {
        var (s, c) = New();
        var item = s.StartCountdown(TimeSpan.FromMinutes(25), "focus", SoundChoice.None);
        Assert.Single(s.Running);
        Assert.Equal(TimerState.Running, item.State);
        Assert.Equal(c.Now + TimeSpan.FromMinutes(25), item.EndsAt);
    }

    [Fact]
    public void RestoreCountdown_leaves_a_countdown_that_already_rang_out()
    {
        var (s, c) = New();
        var item = s.StartCountdown(TimeSpan.FromMinutes(1), null, SoundChoice.None);
        c.Advance(TimeSpan.FromMinutes(1));
        s.Tick();
        s.Cancel(item);

        s.RestoreCountdown(item, TimeSpan.Zero);

        Assert.Empty(s.Running);
    }

    [Fact]
    public void Tick_before_end_does_not_fire_and_remaining_counts_down()
    {
        var (s, c) = New();
        var item = s.StartCountdown(TimeSpan.FromMinutes(1), null, SoundChoice.None);
        var fired = 0; s.Fired += (_, _) => fired++;
        c.Advance(TimeSpan.FromSeconds(40)); s.Tick();
        Assert.Equal(0, fired);
        Assert.Equal(TimeSpan.FromSeconds(20), s.Remaining(item));
    }

    [Fact]
    public void Tick_at_or_after_end_fires_exactly_once()
    {
        var (s, c) = New();
        var item = s.StartCountdown(TimeSpan.FromMinutes(1), null, SoundChoice.None);
        var fired = 0; s.Fired += (_, _) => fired++;
        c.Advance(TimeSpan.FromSeconds(61));
        s.Tick(); s.Tick();              // tick twice past zero
        Assert.Equal(1, fired);          // single-fire guard
        Assert.Equal(TimerState.Fired, item.State);
        Assert.Equal(TimeSpan.Zero, s.Remaining(item));
    }

    [Fact]
    public void Pause_then_Resume_preserves_remaining()
    {
        var (s, c) = New();
        var item = s.StartCountdown(TimeSpan.FromMinutes(10), null, SoundChoice.None);
        c.Advance(TimeSpan.FromMinutes(4)); s.Pause(item);
        Assert.Equal(TimeSpan.FromMinutes(6), s.Remaining(item));
        c.Advance(TimeSpan.FromMinutes(3)); s.Resume(item);   // time passes while paused
        Assert.Equal(TimeSpan.FromMinutes(6), s.Remaining(item));
    }

    [Fact]
    public void Snooze_rearms_fresh_five_minutes_and_Restart_uses_original()
    {
        var (s, c) = New();
        var item = s.StartCountdown(TimeSpan.FromMinutes(25), "pom", SoundChoice.Bell);
        c.Advance(TimeSpan.FromMinutes(26)); s.Tick();        // fires
        var snoozed = s.Snooze(item, TimeSpan.FromMinutes(5));
        Assert.Equal(TimeSpan.FromMinutes(5), s.Remaining(snoozed));
        Assert.Equal("pom", snoozed.Label);
        var restarted = s.Restart(snoozed);
        Assert.Equal(TimeSpan.FromMinutes(5), restarted.OriginalDuration); // restart re-runs the snooze's 5m
    }

    [Fact]
    public void Snooze_on_an_alarm_returns_it_to_the_schedule_not_quick_timers()
    {
        var (s, c) = New();
        var alarm = s.ArmClockAlarm(c.Now + TimeSpan.FromMinutes(1), "Lunch", SoundChoice.Bell);
        c.Advance(TimeSpan.FromMinutes(2)); s.Tick();        // fires + leaves the armed set (one-shot)

        var snoozed = s.Snooze(alarm, TimeSpan.FromMinutes(5));

        Assert.Equal(TriggerType.ClockTime, snoozed.TriggerType);   // re-armed as an alarm, not a countdown
        Assert.Contains(snoozed, s.Alarms);                          // shows in the Schedule
        Assert.Empty(s.Running);                                     // not parked in Quick timers
        Assert.Equal("Lunch", snoozed.Label);
        Assert.Equal(SoundChoice.Bell, snoozed.Sound);
        Assert.Equal(c.Now + TimeSpan.FromMinutes(5), snoozed.EndsAt);
    }

    [Fact]
    public void Cancel_removes_the_item()
    {
        var (s, _) = New();
        var item = s.StartCountdown(TimeSpan.FromMinutes(1), null, SoundChoice.None);
        s.Cancel(item);
        Assert.Empty(s.Running);
    }

    [Fact]
    public void Reset_rearms_the_same_item_to_its_original_duration()
    {
        var (s, c) = New();
        var item = s.StartCountdown(TimeSpan.FromMinutes(25), "focus", SoundChoice.None);
        c.Advance(TimeSpan.FromMinutes(10));                 // 15 left
        s.Reset(item);
        Assert.Same(item, Assert.Single(s.Running));         // same item re-armed, not a new one
        Assert.Equal(TimerState.Running, item.State);
        Assert.Equal(TimeSpan.FromMinutes(25), s.Remaining(item));
        Assert.Equal(TimeSpan.FromMinutes(25), item.OriginalDuration);
    }

    [Fact]
    public void Reset_on_a_paused_item_stays_paused_at_full_duration()
    {
        var (s, c) = New();
        var item = s.StartCountdown(TimeSpan.FromMinutes(25), null, SoundChoice.None);
        c.Advance(TimeSpan.FromMinutes(10)); s.Pause(item);
        s.Reset(item);
        Assert.Equal(TimerState.Paused, item.State);         // stays stopped at the start
        Assert.Equal(TimeSpan.FromMinutes(25), s.Remaining(item));
    }

    [Fact]
    public void ArmClockAlarm_adds_to_alarms_not_running()
    {
        var (s, c) = New();
        var fire = c.Now + TimeSpan.FromHours(2);
        var alarm = s.ArmClockAlarm(fire, "lunch", SoundChoice.Bell);
        Assert.Empty(s.Running);
        Assert.Same(alarm, Assert.Single(s.Alarms));
        Assert.Equal(TriggerType.ClockTime, alarm.TriggerType);
        Assert.Equal(fire, alarm.EndsAt);
        Assert.Equal(TimerState.Running, alarm.State);
    }

    [Fact]
    public void ArmClockAlarm_preserves_a_supplied_id()
    {
        var (s, c) = New();
        var id = Guid.NewGuid();
        var alarm = s.ArmClockAlarm(c.Now + TimeSpan.FromHours(1), null, SoundChoice.None, id);
        Assert.Equal(id, alarm.Id);
    }

    [Fact]
    public void RemoveAlarm_disarms_the_alarm()
    {
        var (s, c) = New();
        var alarm = s.ArmClockAlarm(c.Now + TimeSpan.FromHours(1), null, SoundChoice.None);
        s.RemoveAlarm(alarm);
        Assert.Empty(s.Alarms);
    }

    [Fact]
    public void Cancel_removes_an_item_from_either_list()
    {
        var (s, c) = New();
        var alarm = s.ArmClockAlarm(c.Now + TimeSpan.FromHours(1), null, SoundChoice.None);
        s.Cancel(alarm);                                   // alarm lives in _alarms, not _running
        Assert.Empty(s.Alarms);
    }

    [Fact]
    public void Now_reflects_the_clock()
    {
        var (s, c) = New();
        Assert.Equal(c.Now, s.Now);
        c.Advance(TimeSpan.FromMinutes(5));
        Assert.Equal(c.Now, s.Now);
    }

    [Fact]
    public void Tick_fires_an_alarm_at_or_after_its_time_within_grace()
    {
        var (s, c) = New();
        var alarm = s.ArmClockAlarm(c.Now + TimeSpan.FromMinutes(10), "lunch", SoundChoice.Bell);
        TimerItem? fired = null; s.Fired += (_, i) => fired = i;

        c.Advance(TimeSpan.FromMinutes(10));               // exactly at FireAt
        s.Tick();

        Assert.Same(alarm, fired);
        Assert.Equal(TimerState.Fired, alarm.State);
        Assert.Empty(s.Alarms);                            // one-shot removed after firing
    }

    [Fact]
    public void Tick_fires_within_the_five_minute_grace_after_a_gap()
    {
        var (s, c) = New();
        var alarm = s.ArmClockAlarm(c.Now + TimeSpan.FromMinutes(1), null, SoundChoice.None);
        var fired = 0; s.Fired += (_, _) => fired++;

        c.Advance(TimeSpan.FromMinutes(1) + TimeSpan.FromMinutes(5));   // 5 min late == on the boundary
        s.Tick();

        Assert.Equal(1, fired);                            // boundary is inclusive
        Assert.Empty(s.Alarms);
    }

    [Fact]
    public void Tick_expires_an_alarm_past_the_grace_without_firing()
    {
        var (s, c) = New();
        var alarm = s.ArmClockAlarm(c.Now + TimeSpan.FromMinutes(1), "missed", SoundChoice.Bell);
        var fired = 0; s.Fired += (_, _) => fired++;
        TimerItem? expired = null; s.Expired += (_, i) => expired = i;

        c.Advance(TimeSpan.FromMinutes(1) + TimeSpan.FromMinutes(6));   // 6 min late, past grace
        s.Tick();

        Assert.Equal(0, fired);                            // no sound, no card
        Assert.Same(alarm, expired);                       // reported for the missed-while-away note
        Assert.Empty(s.Alarms);
    }

    [Fact]
    public void Tick_fires_an_alarm_at_most_once_even_across_repeated_ticks()
    {
        var (s, c) = New();
        s.ArmClockAlarm(c.Now + TimeSpan.FromMinutes(1), null, SoundChoice.None);
        var fired = 0; s.Fired += (_, _) => fired++;

        c.Advance(TimeSpan.FromMinutes(2));
        s.Tick(); s.Tick();                                // a sleep-induced double tick

        Assert.Equal(1, fired);                            // removed after the first fire -> durable dedup
    }

    [Fact]
    public void Tick_keeps_alarms_and_countdowns_independent()
    {
        var (s, c) = New();
        var countdown = s.StartCountdown(TimeSpan.FromMinutes(1), "cd", SoundChoice.None);
        var alarm = s.ArmClockAlarm(c.Now + TimeSpan.FromMinutes(10), "al", SoundChoice.None);

        c.Advance(TimeSpan.FromMinutes(2));                // countdown due, alarm not
        s.Tick();

        Assert.Equal(TimerState.Fired, countdown.State);
        Assert.Contains(countdown, s.Running);             // a fired countdown stays until dismissed
        Assert.Single(s.Alarms);                           // alarm untouched
        Assert.Equal(TimerState.Running, alarm.State);
    }

    [Fact]
    public void ArmRecurringAlarm_adds_a_recurring_alarm_with_its_next_occurrence()
    {
        var (s, c) = New();   // Thu 01.01.2026 09:00
        var alarm = s.ArmRecurringAlarm(10, 0, RecurrenceRules.AllDays, "Stand-up", SoundChoice.Bell);
        Assert.Same(alarm, Assert.Single(s.Alarms));
        Assert.Equal(TriggerType.Recurring, alarm.TriggerType);
        Assert.Equal(RecurrenceRules.AllDays, alarm.RecurringDays);
        Assert.Equal(new DateTimeOffset(2026, 1, 1, 10, 0, 0, TimeSpan.Zero), alarm.EndsAt);
    }

    [Fact]
    public void ArmRecurringAlarm_preserves_a_supplied_id()
    {
        var (s, c) = New();
        var id = Guid.NewGuid();
        var alarm = s.ArmRecurringAlarm(10, 0, RecurrenceRules.AllDays, null, SoundChoice.None, id);
        Assert.Equal(id, alarm.Id);
    }

    [Fact]
    public void Tick_fires_a_recurring_alarm_and_advances_to_the_next_occurrence()
    {
        var (s, c) = New();
        var alarm = s.ArmRecurringAlarm(10, 0, RecurrenceRules.AllDays, null, SoundChoice.None);
        var fired = 0; s.Fired += (_, _) => fired++;

        c.Advance(TimeSpan.FromMinutes(61));   // 10:01 Thu
        s.Tick();

        Assert.Equal(1, fired);
        Assert.Same(alarm, Assert.Single(s.Alarms));            // stays armed (not removed)
        Assert.Equal(TimerState.Running, alarm.State);          // never permanently Fired
        Assert.Equal(new DateTimeOffset(2026, 1, 2, 10, 0, 0, TimeSpan.Zero), alarm.EndsAt);   // advanced to Fri
    }

    [Fact]
    public void Tick_does_not_refire_a_recurring_alarm_after_it_advances()
    {
        var (s, c) = New();
        s.ArmRecurringAlarm(10, 0, RecurrenceRules.AllDays, null, SoundChoice.None);
        var fired = 0; s.Fired += (_, _) => fired++;

        c.Advance(TimeSpan.FromMinutes(61));
        s.Tick(); s.Tick();                 // a sleep-induced double tick

        Assert.Equal(1, fired);             // advancing EndsAt is the dedup
    }

    [Fact]
    public void Tick_fires_a_recurring_alarm_within_grace()
    {
        var (s, c) = New();
        var alarm = s.ArmRecurringAlarm(10, 0, RecurrenceRules.AllDays, null, SoundChoice.None);
        TimerItem? fired = null; s.Fired += (_, i) => fired = i;

        c.Advance(TimeSpan.FromMinutes(63));   // 10:03, 3 min late -> within grace
        s.Tick();

        Assert.NotNull(fired);
        Assert.Equal(new DateTimeOffset(2026, 1, 1, 10, 0, 0, TimeSpan.Zero), fired!.EndsAt);  // the occurrence
        Assert.Equal(new DateTimeOffset(2026, 1, 2, 10, 0, 0, TimeSpan.Zero), alarm.EndsAt);   // live alarm advanced to Fri
    }

    [Fact]
    public void Tick_expires_a_recurring_alarm_past_grace_without_firing_and_advances()
    {
        var (s, c) = New();
        var alarm = s.ArmRecurringAlarm(10, 0, RecurrenceRules.AllDays, "Stand-up", SoundChoice.Bell);
        var fired = 0; s.Fired += (_, _) => fired++;
        TimerItem? expired = null; s.Expired += (_, i) => expired = i;

        c.Advance(TimeSpan.FromMinutes(66));   // 10:06, 6 min late -> past grace
        s.Tick();

        Assert.Equal(0, fired);
        Assert.NotNull(expired);
        Assert.Same(alarm, Assert.Single(s.Alarms));            // still armed
        Assert.Equal(new DateTimeOffset(2026, 1, 2, 10, 0, 0, TimeSpan.Zero), alarm.EndsAt);   // advanced to Fri
    }

    [Fact]
    public void A_fired_recurring_occurrence_is_a_transient_copy_so_dismiss_cannot_delete_the_alarm()
    {
        var (s, c) = New();
        var alarm = s.ArmRecurringAlarm(10, 0, RecurrenceRules.AllDays, "Stand-up", SoundChoice.Bell);
        TimerItem? fired = null; s.Fired += (_, i) => fired = i;

        c.Advance(TimeSpan.FromMinutes(61));
        s.Tick();

        Assert.NotSame(alarm, fired);                              // the card gets a copy...
        Assert.Equal(TriggerType.ClockTime, fired!.TriggerType);   // ...typed so the card shows Snooze/Dismiss
        s.Cancel(fired);                                           // Dismiss cancels the snapshot
        Assert.Same(alarm, Assert.Single(s.Alarms));              // the live recurring alarm survives
    }

    [Fact]
    public void Tick_collapses_many_missed_occurrences_into_one_expiry_and_advances_to_the_future()
    {
        var (s, c) = New();   // Thu 01.01.2026 09:00
        // Restore a next occurrence a week in the past, as if the app was closed for a week.
        var past = new DateTimeOffset(2025, 12, 25, 10, 0, 0, TimeSpan.Zero);
        var alarm = s.ArmRecurringAlarm(10, 0, RecurrenceRules.AllDays, "Stand-up", SoundChoice.None, nextFireAt: past);
        var fired = 0; s.Fired += (_, _) => fired++;
        var expired = 0; s.Expired += (_, _) => expired++;

        s.Tick();   // most recent 10:00 was yesterday (well past grace)

        Assert.Equal(0, fired);
        Assert.Equal(1, expired);                                  // one quiet note, not one per missed day
        Assert.Same(alarm, Assert.Single(s.Alarms));
        Assert.Equal(new DateTimeOffset(2026, 1, 1, 10, 0, 0, TimeSpan.Zero), alarm.EndsAt);   // advanced to today 10:00
    }

    // ── Pre-alarm warning (heads-up 5 minutes before) ──

    [Fact]
    public void Tick_raises_Warning_once_when_crossing_into_the_last_five_minutes()
    {
        var (s, c) = New();
        s.ArmClockAlarm(c.Now + TimeSpan.FromMinutes(10), "lunch", SoundChoice.Bell, warnBefore: true); // fires +10, warns +5
        var warned = 0; s.Warning += (_, _) => warned++;

        c.Advance(TimeSpan.FromMinutes(6));   // 6 min in -> inside [+5, +10)
        s.Tick(); s.Tick();                    // two ticks in the window

        Assert.Equal(1, warned);               // once per occurrence
    }

    [Fact]
    public void Tick_does_not_raise_Warning_when_warn_before_is_off()
    {
        var (s, c) = New();
        s.ArmClockAlarm(c.Now + TimeSpan.FromMinutes(10), null, SoundChoice.Bell); // warnBefore defaults false
        var warned = 0; s.Warning += (_, _) => warned++;

        c.Advance(TimeSpan.FromMinutes(6));
        s.Tick();

        Assert.Equal(0, warned);
    }

    [Fact]
    public void Tick_does_not_raise_Warning_at_or_after_the_fire_time()
    {
        var (s, c) = New();
        s.ArmClockAlarm(c.Now + TimeSpan.FromMinutes(10), null, SoundChoice.None, warnBefore: true);
        var warned = 0; s.Warning += (_, _) => warned++;

        c.Advance(TimeSpan.FromMinutes(10));   // exactly the fire time
        s.Tick();                               // fires; not a warning

        Assert.Equal(0, warned);
    }

    [Fact]
    public void An_alarm_armed_inside_the_last_five_minutes_does_not_warn()
    {
        var (s, c) = New();
        s.ArmClockAlarm(c.Now + TimeSpan.FromMinutes(3), null, SoundChoice.Bell, warnBefore: true); // already inside the window
        var warned = 0; s.Warning += (_, _) => warned++;

        c.Advance(TimeSpan.FromMinutes(1));    // 1 min in, still before fire
        s.Tick();

        Assert.Equal(0, warned);               // suppressed: WarningSent initialized true at arm
    }

    [Fact]
    public void Warning_carries_the_live_alarm_so_the_app_can_mirror_its_sound()
    {
        var (s, c) = New();
        var alarm = s.ArmClockAlarm(c.Now + TimeSpan.FromMinutes(10), "lunch", SoundChoice.Bell, warnBefore: true);
        TimerItem? warned = null; s.Warning += (_, i) => warned = i;

        c.Advance(TimeSpan.FromMinutes(6));
        s.Tick();

        Assert.Same(alarm, warned);
        Assert.Equal(SoundChoice.Bell, warned!.Sound);
    }

    [Fact]
    public void A_recurring_alarm_warns_before_each_occurrence()
    {
        var (s, c) = New();   // Thu 01.01.2026 09:00
        s.ArmRecurringAlarm(10, 0, RecurrenceRules.AllDays, null, SoundChoice.Bell, warnBefore: true); // today 10:00
        var warned = 0; s.Warning += (_, _) => warned++;

        c.Advance(TimeSpan.FromMinutes(56));   // 09:56 -> inside [09:55, 10:00)
        s.Tick();
        Assert.Equal(1, warned);

        c.Advance(TimeSpan.FromMinutes(5));    // 10:01 -> fires, advances to Fri 10:00, resets the heads-up
        s.Tick();

        c.Advance(TimeSpan.FromHours(23) + TimeSpan.FromMinutes(55));   // Fri 09:56
        s.Tick();
        Assert.Equal(2, warned);               // warned again for the next occurrence
    }

    [Fact]
    public void Armed_alarms_are_enabled_by_default()
    {
        var (s, c) = New();
        var clock = s.ArmClockAlarm(c.Now + TimeSpan.FromHours(1), null, SoundChoice.None);
        var rec = s.ArmRecurringAlarm(7, 0, RecurrenceRules.AllDays, null, SoundChoice.None);
        Assert.True(clock.IsEnabled);
        Assert.True(rec.IsEnabled);
    }

    [Fact]
    public void ArmClockAlarm_can_create_a_disabled_alarm()
    {
        var (s, c) = New();
        var alarm = s.ArmClockAlarm(c.Now + TimeSpan.FromHours(1), null, SoundChoice.None, enabled: false);
        Assert.False(alarm.IsEnabled);
    }

    [Fact]
    public void ArmRecurringAlarm_can_create_a_disabled_alarm()
    {
        var (s, _) = New();
        var alarm = s.ArmRecurringAlarm(7, 0, RecurrenceRules.AllDays, null, SoundChoice.None, enabled: false);
        Assert.False(alarm.IsEnabled);
    }

    [Fact]
    public void Tick_does_not_fire_a_disabled_clock_alarm_past_its_time()
    {
        var (s, c) = New();
        s.ArmClockAlarm(c.Now + TimeSpan.FromMinutes(1), null, SoundChoice.None, enabled: false);
        var fired = 0; s.Fired += (_, _) => fired++;

        c.Advance(TimeSpan.FromMinutes(2));   // well past its time
        s.Tick();

        Assert.Equal(0, fired);
        Assert.Single(s.Alarms);              // stays armed-but-off, not removed
    }

    [Fact]
    public void Tick_does_not_warn_for_a_disabled_alarm()
    {
        var (s, c) = New();
        s.ArmClockAlarm(c.Now + TimeSpan.FromMinutes(10), null, SoundChoice.Bell, warnBefore: true, enabled: false);
        var warned = 0; s.Warning += (_, _) => warned++;

        c.Advance(TimeSpan.FromMinutes(6));   // inside [+5, +10)
        s.Tick();

        Assert.Equal(0, warned);
    }

    [Fact]
    public void Tick_does_not_fire_or_advance_a_disabled_recurring_alarm()
    {
        var (s, c) = New();
        var alarm = s.ArmRecurringAlarm(10, 0, RecurrenceRules.AllDays, null, SoundChoice.None, enabled: false);
        var frozen = alarm.EndsAt;
        var fired = 0; s.Fired += (_, _) => fired++;

        c.Advance(TimeSpan.FromMinutes(61));   // past 10:00
        s.Tick();

        Assert.Equal(0, fired);
        Assert.Equal(frozen, alarm.EndsAt);    // not advanced while off
    }

    [Fact]
    public void SetEnabled_false_turns_an_alarm_off()
    {
        var (s, c) = New();
        var alarm = s.ArmClockAlarm(c.Now + TimeSpan.FromHours(1), null, SoundChoice.None);
        s.SetEnabled(alarm, false);
        Assert.False(alarm.IsEnabled);
    }

    [Fact]
    public void SetEnabled_true_rolls_a_past_recurring_alarm_forward_without_firing()
    {
        var (s, c) = New();   // Thu 01.01.2026 09:00
        var alarm = s.ArmRecurringAlarm(10, 0, RecurrenceRules.AllDays, null, SoundChoice.None, enabled: false);
        var fired = 0; s.Fired += (_, _) => fired++;

        c.Advance(TimeSpan.FromDays(1));   // Fri 09:00 — its frozen Thu-10:00 occurrence is now in the past
        s.SetEnabled(alarm, true);

        Assert.True(alarm.IsEnabled);
        Assert.Equal(0, fired);            // re-enabling never fires
        Assert.Equal(new DateTimeOffset(2026, 1, 2, 10, 0, 0, TimeSpan.Zero), alarm.EndsAt);   // rolled to Fri 10:00

        s.Tick();
        Assert.Equal(0, fired);            // and the next tick doesn't retro-fire
    }

    [Fact]
    public void SetEnabled_true_leaves_a_still_future_recurring_alarm_unchanged()
    {
        var (s, _) = New();   // Thu 09:00; EndsAt today 10:00 is still ahead
        var alarm = s.ArmRecurringAlarm(10, 0, RecurrenceRules.AllDays, null, SoundChoice.None, enabled: false);
        s.SetEnabled(alarm, true);
        Assert.Equal(new DateTimeOffset(2026, 1, 1, 10, 0, 0, TimeSpan.Zero), alarm.EndsAt);   // unchanged
    }

    [Fact]
    public void SetEnabled_true_leaves_a_still_future_one_shot_unchanged()
    {
        var (s, c) = New();
        var fireAt = c.Now + TimeSpan.FromHours(2);
        var alarm = s.ArmClockAlarm(fireAt, null, SoundChoice.None, enabled: false);
        s.SetEnabled(alarm, true);
        Assert.Equal(fireAt, alarm.EndsAt);   // its time is still ahead, so nothing moves
    }

    // #79: a one-time alarm switched back on after its time comes back at its clock time, on the
    // next day that time is still ahead, and is never deleted as missed.
    [Theory]
    [InlineData(8, 3)]    // Sat 03.01 08:00: 10:00 is still ahead today
    [InlineData(11, 4)]   // Sat 03.01 11:00: 10:00 has passed, so Sun 04.01
    public void SetEnabled_true_moves_a_past_one_shot_to_its_next_clock_time(int hourNow, int expectedDay)
    {
        var (s, c) = New();   // Thu 01.01.2026 09:00
        var alarm = s.ArmClockAlarm(new DateTimeOffset(2026, 1, 1, 10, 0, 0, TimeSpan.Zero), null,
            SoundChoice.None, enabled: false);
        var fired = 0; s.Fired += (_, _) => fired++;
        var expired = 0; s.Expired += (_, _) => expired++;

        c.Now = new DateTimeOffset(2026, 1, 3, hourNow, 0, 0, TimeSpan.Zero);
        s.SetEnabled(alarm, true);
        s.Tick();

        Assert.Equal(new DateTimeOffset(2026, 1, expectedDay, 10, 0, 0, TimeSpan.Zero), alarm.EndsAt);
        Assert.Contains(alarm, s.Alarms);   // still armed, not deleted as missed
        Assert.Equal(0, fired);
        Assert.Equal(0, expired);
    }

    [Fact]
    public void SetEnabled_true_moves_a_one_shot_just_inside_the_grace_to_tomorrow()
    {
        // Off at 09:58, on again at 10:02: the old 10:00 is within the 5-minute grace, but switching
        // an alarm on must never make it ring the instant it comes back.
        var (s, c) = New();
        var alarm = s.ArmClockAlarm(new DateTimeOffset(2026, 1, 1, 10, 0, 0, TimeSpan.Zero), null,
            SoundChoice.None, enabled: false);
        var fired = 0; s.Fired += (_, _) => fired++;

        c.Now = new DateTimeOffset(2026, 1, 1, 10, 2, 0, TimeSpan.Zero);
        s.SetEnabled(alarm, true);
        s.Tick();

        Assert.Equal(new DateTimeOffset(2026, 1, 2, 10, 0, 0, TimeSpan.Zero), alarm.EndsAt);
        Assert.Equal(0, fired);
    }

    // #78: Oslo springs forward at 02:00 on Sunday 29.03.2026, so 02:30 does not exist that night.
    private static readonly TimeZoneInfo Oslo = TimeZoneInfo.FindSystemTimeZoneById("Europe/Oslo");

    [Fact]
    public void A_recurring_alarm_in_the_spring_gap_keeps_its_time_after_a_save_and_a_relaunch()
    {
        var c = new FakeClock { Zone = Oslo, Now = new DateTimeOffset(2026, 3, 28, 12, 0, 0, TimeSpan.FromHours(1)) };
        var s = new SchedulerService(c);
        var alarm = s.ArmRecurringAlarm(2, 30, RecurrenceRules.AllDays, "Night", SoundChoice.None);

        // Save, then relaunch. The saved next time comes back as local wall-clock time, which on the
        // switch night is 03:30 summer time (the same instant as 02:30 winter time).
        var saved = App.ToRecurringRecord(alarm);
        Assert.Equal((2, 30), (saved.Hour, saved.Minute));
        var relaunched = new SchedulerService(c);
        var next = TimeZoneInfo.ConvertTime(alarm.EndsAt!.Value, Oslo);
        Assert.Equal(3, next.Hour);   // the shape the bug fed on
        var restored = relaunched.ArmRecurringAlarm(saved.Hour, saved.Minute, saved.Days, saved.Label,
            saved.Sound, saved.Id, next);

        Assert.Equal((2, 30), (App.ToRecurringRecord(restored).Hour, App.ToRecurringRecord(restored).Minute));

        // It rings on the switch night, then goes back to 02:30 every day after.
        var fired = 0; relaunched.Fired += (_, _) => fired++;
        c.Now = new DateTimeOffset(2026, 3, 29, 3, 30, 0, TimeSpan.FromHours(2));
        relaunched.Tick();
        Assert.Equal(1, fired);
        Assert.Equal(new DateTimeOffset(2026, 3, 30, 2, 30, 0, TimeSpan.FromHours(2)), restored.EndsAt);
    }

    [Fact]
    public void A_one_time_alarm_in_the_spring_gap_keeps_its_time_when_switched_on_after_a_relaunch()
    {
        var c = new FakeClock { Zone = Oslo, Now = new DateTimeOffset(2026, 3, 28, 22, 0, 0, TimeSpan.FromHours(1)) };
        var s = new SchedulerService(c);
        var fireAt = ClockTimeRules.ComputeFireAt(c.Now, Oslo, 2, 30);
        var alarm = s.ArmClockAlarm(fireAt, "Night", SoundChoice.None, enabled: false, startMinute: 150);

        // Save, then relaunch: the saved FireAt comes back as 03:30 summer time.
        var saved = App.ToRecord(alarm);
        Assert.Equal(150, saved.StartMinute);
        var relaunched = new SchedulerService(c);
        var restored = relaunched.ArmClockAlarm(TimeZoneInfo.ConvertTime(fireAt, Oslo), saved.Label, saved.Sound,
            saved.Id, saved.WarnBefore, saved.Enabled, saved.StartMinute);

        c.Now = new DateTimeOffset(2026, 3, 30, 12, 0, 0, TimeSpan.FromHours(2));
        relaunched.SetEnabled(restored, true);

        Assert.Equal(new DateTimeOffset(2026, 3, 31, 2, 30, 0, TimeSpan.FromHours(2)), restored.EndsAt);
    }

    [Fact]
    public void A_saved_next_time_off_the_alarms_clock_time_falls_back_to_its_next_occurrence()
    {
        // A daily 14:00 saved in another time zone comes back at 20:00 here. It is not a skip: the
        // alarm rings at 14:00 today and the row shows nothing skipped.
        var (s, c) = New();   // Thu 01.01.2026 09:00
        var alarm = s.ArmRecurringAlarm(14, 0, RecurrenceRules.AllDays, null, SoundChoice.None,
            nextFireAt: new DateTimeOffset(2026, 1, 1, 20, 0, 0, TimeSpan.Zero));

        Assert.Equal(new DateTimeOffset(2026, 1, 1, 14, 0, 0, TimeSpan.Zero), alarm.EndsAt);
        Assert.Equal(0, s.SkippedCount(alarm));
        var fired = 0; s.Fired += (_, _) => fired++;
        c.Now = new DateTimeOffset(2026, 1, 1, 14, 0, 0, TimeSpan.Zero);
        s.Tick();
        Assert.Equal(1, fired);
    }

    [Fact]
    public void A_saved_next_time_on_the_spring_gap_night_is_kept()
    {
        var c = new FakeClock { Zone = Oslo, Now = new DateTimeOffset(2026, 3, 28, 12, 0, 0, TimeSpan.FromHours(1)) };
        var s = new SchedulerService(c);
        var saved = new DateTimeOffset(2026, 3, 29, 3, 30, 0, TimeSpan.FromHours(2));   // 02:30 winter time
        var alarm = s.ArmRecurringAlarm(2, 30, Weekdays.Sun, null, SoundChoice.None, nextFireAt: saved);
        Assert.Equal(saved, alarm.EndsAt);
    }
}
