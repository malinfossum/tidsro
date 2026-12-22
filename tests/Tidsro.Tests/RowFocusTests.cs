using Tidsro.Models;
using Tidsro.Services;
using Tidsro.ViewModels;
using Xunit;

namespace Tidsro.Tests;

// #81: a row action rebuilds the agenda, which destroys the focused button. These check where the
// view model asks the view to put focus afterwards. The view itself is driven on a rig.
// The fake clock starts Thursday 01.01.2026 09:00 UTC.
public class RowFocusTests
{
    private static MainViewModel New(out FakeClock clock, out SchedulerService sched)
    {
        clock = new FakeClock();
        sched = new SchedulerService(clock);
        return new MainViewModel(sched, new FakeSoundService(), SoundChoice.None, hasCustomSound: () => false);
    }

    private static MainViewModel WithAlarmsAt(params string[] times)
    {
        var vm = New(out _, out _);
        foreach (var t in times) { vm.AlarmTimeInput = t; vm.AddAlarmCommand.Execute(null); }
        return vm;
    }

    private static List<AlarmRowFocus> Record(MainViewModel vm)
    {
        var asked = new List<AlarmRowFocus>();
        vm.AlarmRowFocusRequested += (_, f) => asked.Add(f);
        return asked;
    }

    [Fact]
    public void Delete_moves_focus_to_the_next_rows_Edit()
    {
        var vm = WithAlarmsAt("10:00", "11:00", "12:00");
        var next = vm.Alarms[2].Item.Id;
        var asked = Record(vm);

        vm.DeleteAlarmCommand.Execute(vm.Alarms[1]);

        Assert.Equal([new AlarmRowFocus(next, AlarmRowAction.Edit)], asked);
    }

    [Fact]
    public void Delete_of_the_last_row_moves_focus_to_the_row_before()
    {
        var vm = WithAlarmsAt("10:00", "11:00");
        var before = vm.Alarms[0].Item.Id;
        var asked = Record(vm);

        vm.DeleteAlarmCommand.Execute(vm.Alarms[1]);

        Assert.Equal([new AlarmRowFocus(before, AlarmRowAction.Edit)], asked);
    }

    [Fact]
    public void Delete_of_the_only_row_moves_focus_to_Undo()
    {
        var vm = WithAlarmsAt("10:00");
        var asked = Record(vm);

        vm.DeleteAlarmCommand.Execute(vm.Alarms[0]);

        Assert.Equal([new AlarmRowFocus(Guid.Empty, AlarmRowAction.UndoDelete)], asked);
    }

    [Fact]
    public void Undo_delete_moves_focus_to_the_restored_row()
    {
        var vm = WithAlarmsAt("10:00");
        var id = vm.Alarms[0].Item.Id;
        vm.DeleteAlarmCommand.Execute(vm.Alarms[0]);
        var asked = Record(vm);

        vm.UndoDeleteCommand.Execute(null);

        Assert.Equal([new AlarmRowFocus(id, AlarmRowAction.Edit)], asked);
    }

    [Fact]
    public void Undo_of_a_canceled_countdown_asks_for_no_row()
    {
        var vm = New(out _, out _);
        vm.StartPresetCommand.Execute(5);
        vm.CancelTimerCommand.Execute(vm.Running[0]);
        var asked = Record(vm);

        vm.UndoDeleteCommand.Execute(null);

        Assert.Empty(asked);
        Assert.Single(vm.Running);
    }

    [Fact]
    public void Saving_an_edit_puts_focus_back_on_the_edited_rows_Edit()
    {
        var vm = WithAlarmsAt("10:00", "11:00");
        var id = vm.Alarms[0].Item.Id;
        var asked = Record(vm);

        vm.ApplyAlarmEdit(id, 11, 30, Weekdays.None, "Moved", SoundChoice.None, warnBefore: false);

        Assert.Equal([new AlarmRowFocus(id, AlarmRowAction.Edit)], asked);
    }

    // The view remembers the focused row control when the clock rebuilds the rows, and puts focus
    // back on it after. Row actions ask for their own target, so they don't raise this.
    [Fact]
    public void Only_a_rebuild_by_the_clock_says_the_rows_are_about_to_go()
    {
        var vm = New(out var clock, out var sched);
        clock.Now = new DateTimeOffset(2026, 1, 1, 23, 0, 0, TimeSpan.Zero);
        vm.AlarmTimeInput = "08:00"; vm.AddAlarmCommand.Execute(null);   // tomorrow
        var rowsAtRaise = new List<int>();
        vm.RowsRebuildingOnTick += (_, _) => rowsAtRaise.Add(vm.Alarms.Count);

        vm.ToggleAlarmCommand.Execute(vm.Alarms[0]);   // a row action: off
        vm.ToggleAlarmCommand.Execute(vm.Alarms[0]);   // and on again
        vm.RefreshAll();                               // nothing changed: no rebuild
        Assert.Empty(rowsAtRaise);

        clock.Now = new DateTimeOffset(2026, 1, 2, 0, 0, 1, TimeSpan.Zero);   // the tag goes at midnight
        sched.Tick();
        vm.RefreshAll();

        Assert.Equal([1], rowsAtRaise);   // raised once, while the old row was still there
        Assert.False(Assert.Single(vm.Alarms).IsTomorrow);
    }

    // Cancel and Undo on a countdown: focus goes to a timer's Pause/Resume, or Undo, never to Cancel.

    private static MainViewModel WithTimers(params int[] minutes)
    {
        var vm = New(out _, out _);
        foreach (var m in minutes) vm.StartPresetCommand.Execute(m);   // listed soonest first
        return vm;
    }

    private static List<TimerRowFocus> RecordTimers(MainViewModel vm)
    {
        var asked = new List<TimerRowFocus>();
        vm.TimerRowFocusRequested += (_, f) => asked.Add(f);
        return asked;
    }

    [Fact]
    public void Cancel_moves_focus_to_the_next_timers_Pause()
    {
        var vm = WithTimers(10, 20, 30);
        var next = vm.Running[2].Item.Id;
        var asked = RecordTimers(vm);

        vm.CancelTimerCommand.Execute(vm.Running[1]);

        Assert.Equal([TimerRowFocus.PauseResumeOf(next)], asked);
    }

    [Fact]
    public void Cancel_of_the_last_timer_moves_focus_to_the_timer_before()
    {
        var vm = WithTimers(10, 20);
        var before = vm.Running[0].Item.Id;
        var asked = RecordTimers(vm);

        vm.CancelTimerCommand.Execute(vm.Running[1]);

        Assert.Equal([TimerRowFocus.PauseResumeOf(before)], asked);
    }

    [Fact]
    public void Cancel_of_the_only_timer_moves_focus_to_Undo()
    {
        var vm = WithTimers(10);
        var asked = RecordTimers(vm);

        vm.CancelTimerCommand.Execute(vm.Running[0]);

        Assert.Equal([TimerRowFocus.Undo], asked);
        Assert.True(vm.HasPendingDelete);
    }

    [Fact]
    public void Cancel_of_the_only_timer_after_it_fired_leaves_nothing_to_focus()
    {
        var vm = New(out var clock, out var sched);
        vm.StartPresetCommand.Execute(1);
        clock.Advance(TimeSpan.FromMinutes(2));
        sched.Tick();                                 // it rang: its card is open, its row still here
        Assert.Equal(TimerState.Fired, vm.Running[0].Item.State);
        var asked = RecordTimers(vm);

        vm.CancelTimerCommand.Execute(vm.Running[0]);

        Assert.Equal([TimerRowFocus.None], asked);    // no Undo bar for a timer that already rang
        Assert.False(vm.HasPendingDelete);
    }

    [Fact]
    public void Cancel_passes_over_a_timer_that_already_rang()
    {
        var vm = New(out var clock, out var sched);
        vm.StartPresetCommand.Execute(1);
        vm.StartPresetCommand.Execute(10);
        vm.StartPresetCommand.Execute(20);
        clock.Advance(TimeSpan.FromMinutes(2));
        sched.Tick();                                 // the 1-minute timer rang; its row stays until its card closes
        vm.RefreshAll();
        var fired = vm.Running.Single(r => r.Item.State == TimerState.Fired);
        var running = vm.Running.Where(r => r.Item.State != TimerState.Fired).ToList();
        Assert.Same(fired, vm.Running[^1]);           // paused and fired rows sort below the running ones
        var asked = RecordTimers(vm);

        vm.CancelTimerCommand.Execute(running[^1]);   // the last running timer: its neighbors are the other running one and the fired one

        Assert.Equal([TimerRowFocus.PauseResumeOf(running[0].Item.Id)], asked);
        Assert.Contains(fired, vm.Running);
    }

    [Fact]
    public void Cancel_prefers_the_timer_above_to_one_below_a_timer_that_rang()
    {
        var vm = New(out var clock, out var sched);
        foreach (var m in new[] { 1, 10, 20, 30 }) vm.StartPresetCommand.Execute(m);
        clock.Advance(TimeSpan.FromMinutes(2));
        sched.Tick();                                 // the 1-minute timer rang
        vm.Running.Single(r => r.Item.OriginalDuration == TimeSpan.FromMinutes(30)).PauseResumeCommand.Execute(null);
        vm.RefreshAll();                              // running 10 and 20, then the fired one, then the paused 30
        var above = vm.Running[0].Item.Id;
        Assert.Equal(TimerState.Fired, vm.Running[2].Item.State);
        Assert.True(vm.Running[3].IsPaused);
        var asked = RecordTimers(vm);

        vm.CancelTimerCommand.Execute(vm.Running[1]);

        Assert.Equal([TimerRowFocus.PauseResumeOf(above)], asked);
    }

    [Fact]
    public void Undo_of_a_canceled_timer_focuses_the_restored_timers_Pause()
    {
        var vm = WithTimers(10, 20);
        var canceled = vm.Running[0].Item.Id;
        vm.CancelTimerCommand.Execute(vm.Running[0]);
        var asked = RecordTimers(vm);
        var alarmAsks = Record(vm);

        vm.UndoDeleteCommand.Execute(null);

        Assert.Equal([TimerRowFocus.PauseResumeOf(canceled)], asked);
        Assert.Empty(alarmAsks);
    }

    [Fact]
    public void Undo_of_a_deleted_alarm_asks_nothing_of_the_timers()
    {
        var vm = WithAlarmsAt("10:00");
        vm.StartPresetCommand.Execute(10);
        vm.DeleteAlarmCommand.Execute(vm.Alarms[0]);
        var asked = RecordTimers(vm);

        vm.UndoDeleteCommand.Execute(null);

        Assert.Empty(asked);
    }
}
