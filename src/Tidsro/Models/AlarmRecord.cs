namespace Tidsro.Models;

/// <summary>Persisted shape of one clock-time alarm. Plain data; the runtime form reuses <see cref="TimerItem"/>.</summary>
public sealed class AlarmRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTime FireAt { get; set; }   // local; absolute date + time
    public string? Label { get; set; }
    public SoundChoice Sound { get; set; } = SoundChoice.None;
    public bool WarnBefore { get; set; }
    public bool Enabled { get; set; } = true;

    /// <summary>Minutes from midnight the alarm is set to. FireAt alone loses it on the night clocks
    /// spring forward, when 02:30 is saved as 03:30. Null in files from before it existed, which
    /// use FireAt's own time.</summary>
    public int? StartMinute { get; set; }
}
