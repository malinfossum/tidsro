namespace Tidsro.Models;

/// <summary>Root persistence document: app settings plus the saved alarms. Current version is <see cref="CurrentSchema"/>.</summary>
public sealed class TidsroData
{
    // 6: a one-time alarm's StartMinute. Null in older files, so they load unchanged.
    public const int CurrentSchema = 6;
    public const int MaxLabel = 200;

    public int SchemaVersion { get; set; } = CurrentSchema;

    // Null after loading a v1.0 file (a bare AppSettings with no "Settings" key); that is the legacy signal.
    public AppSettings? Settings { get; set; }

    public List<AlarmRecord> Alarms { get; set; } = new();

    public List<RecurringAlarmRecord> RecurringAlarms { get; set; } = new();

    public static TidsroData Defaults() => new() { Settings = AppSettings.Defaults() };

    /// <summary>Harden untrusted input loaded from disk: sanitize settings, drop unusable alarms, normalize labels.</summary>
    public TidsroData Sanitized()
    {
        var seen = new HashSet<Guid>();
        var alarms = new List<AlarmRecord>();
        foreach (var a in Alarms ?? new List<AlarmRecord>())
        {
            if (a is null) continue;
            if (!Enum.IsDefined(a.Sound)) continue;            // unknown enum
            if (a.FireAt == default) continue;                 // never set
            if (!IsRepresentable(a.FireAt)) continue;          // extreme value would throw when armed
            if (!seen.Add(a.Id)) continue;                     // duplicate id -> keep the first only
            alarms.Add(new AlarmRecord
            {
                Id = a.Id,
                FireAt = a.FireAt,
                Label = NormalizeLabel(a.Label),
                Sound = a.Sound,
                WarnBefore = a.WarnBefore,
                Enabled = a.Enabled,
                StartMinute = StartMinuteFor(a, TimeZoneInfo.Local),
            });
        }

        var recSeen = new HashSet<Guid>();
        var recurring = new List<RecurringAlarmRecord>();
        foreach (var r in RecurringAlarms ?? new List<RecurringAlarmRecord>())
        {
            if (r is null) continue;
            var days = r.Days & RecurrenceRules.AllDays;       // strip any unknown bits
            if (days == Weekdays.None) continue;               // a recurring alarm needs at least one day
            if (r.Hour is < 0 or > 23) continue;
            if (r.Minute is < 0 or > 59) continue;
            if (!Enum.IsDefined(r.Sound)) continue;            // unknown enum
            if (r.NextFireAt == default || !IsRepresentable(r.NextFireAt)) continue;
            if (!recSeen.Add(r.Id)) continue;                  // duplicate id -> keep the first only

            // A bad end nulls the end; it never drops the alarm. Nothing about an unusable end
            // justifies losing an alarm out of the schedule — the same posture as
            // TimetableLayout.Build, which skips what it cannot place and renders the rest.
            var end = r.EndMinute;
            if (end is { } e && (e < 0 || e > 1439 || e <= r.Hour * 60 + r.Minute)) end = null;

            recurring.Add(new RecurringAlarmRecord
            {
                Id = r.Id,
                Hour = r.Hour,
                Minute = r.Minute,
                Days = days,
                Label = NormalizeLabel(r.Label),
                Sound = r.Sound,
                NextFireAt = r.NextFireAt,
                WarnBefore = r.WarnBefore,
                Enabled = r.Enabled,
                EndMinute = end,
            });
        }

        return new TidsroData
        {
            SchemaVersion = CurrentSchema,
            Settings = (Settings ?? AppSettings.Defaults()).Sanitized(),
            Alarms = alarms,
            RecurringAlarms = recurring,
        };
    }

    // A one-time alarm's set time is kept only when it names the same moment as FireAt on FireAt's
    // day: the same time, or the spring-gap time FireAt was moved to. Anything else is a hand edit,
    // and FireAt, which is what actually rings, wins.
    internal static int? StartMinuteFor(AlarmRecord a, TimeZoneInfo zone)
    {
        if (a.StartMinute is not { } m || m is < 0 or > 1439) return null;
        var set = a.FireAt.Date.AddMinutes(m);
        return set - zone.GetUtcOffset(set) == a.FireAt - zone.GetUtcOffset(a.FireAt) ? m : null;
    }

    // Values near DateTime.Min/MaxValue throw when converted to DateTimeOffset (the local offset
    // pushes them out of range), which would crash the launch arm pass. Reject them here instead.
    // The margin is over a week because arming a recurring alarm walks up to seven days back from it.
    private static bool IsRepresentable(DateTime t) =>
        t > DateTime.MinValue.AddDays(8) && t < DateTime.MaxValue.AddDays(-8);

    /// <summary>The one label rule, used on load and on every add and edit, so what shows is what gets
    /// saved: trimmed, capped at <see cref="MaxLabel"/> without splitting an emoji, and trimmed again so
    /// a cut just after a space leaves none behind for the next load to remove. Blank becomes null.</summary>
    public static string? NormalizeLabel(string? label)
    {
        if (string.IsNullOrWhiteSpace(label)) return null;
        return TextRules.Cap(label.Trim(), MaxLabel).TrimEnd();
    }
}
