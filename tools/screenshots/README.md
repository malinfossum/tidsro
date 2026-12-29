# Screenshot rig

Re-shoots the README screenshots against a fictional fixture schedule.

```powershell
./tools/screenshots/Shoot-Screenshots.ps1
```

The README screenshots must never be taken against my own data. A week grid publishes what I do, on
which days, at which hours, in a public repo, and the Schedule and Edit-alarm shots leak the same
thing more thinly. This is a release-checklist item, and it was breached once already: the v2.3.0
`week.png` was my real timetable.

## What it does

It builds a throwaway copy of the app under `%TEMP%\tidsro-shoot` and patches strings **in the
copy only**: the single-instance mutex name, and the `%AppData%\Tidsro` path in `PersistenceService`,
`LogService` and `CustomSoundStore`. That copy reads a fixture schedule from its own scratch folder,
so my installed Tidsro can stay running throughout and never has its data, its custom sound or its
launch-at-startup registry value touched. All three are hashed before and after, and the run fails
loudly if any of them moved. The `CustomSoundStore` patch also keeps the name of my own sound out of
the Settings shot; the fixture puts a short tone in the copy's slot under a made-up name instead.

The Schedule rows sort by when each alarm rings next, so their order depends on the day and hour the
rig runs. After a re-shoot, check that the `schedule.png` alt text in `docs/using-tidsro.md` still lists them
in the order the image shows.

`week.png` depends on the day and hour too. The rig skips it on a weekend, when the grid gets two more
columns and no longer fits. Shoot it outside 10:00–12:30, or the block that is running then is drawn in
gold and the alt text has to say so, in both the main README and `docs/using-tidsro.md`. The alt text names no weekday as today, so it holds on any weekday.

Shoots `week.png` (weekdays only), `schedule.png`, `alarm-dialog.png` and `settings.png`. `main-window.png` and
`completion-card.png` are still hand-shot. They need a live countdown and a fired card, which this
doesn't drive yet.

Needs Windows PowerShell for `UIAutomationClient`; started from pwsh 7 it re-launches itself there.

## Things that cost me time

- **Persisted enums are integers.** A string enum name in the fixture makes `Load` throw, quarantine
  the file and open an empty app. That reads as "the fixture was ignored", not as a parse error.
- **A WPF modal opened through a UIA `Invoke()` does not appear under `RootElement`'s children.** The
  invoke returns immediately and the dialog is genuinely there; enumerate top-level windows with
  `EnumWindows` instead. Looking in the wrong place stacked four invisible dialogs before I noticed.
- **Capture with `PrintWindow(h, hdc, 2)`, not `CopyFromScreen`.** `CopyFromScreen` photographs the
  desktop, so it captures whatever is on top; `SetForegroundWindow` from a background process loses
  to the foreground lock, so "just raise it first" doesn't hold. Synthetic clicks are unsafe for the
  same reason: one of mine landed in a different application.
- **`PrintWindow` renders from the window origin.** Crop to the client rect for the shots that carry
  no title bar, and to `DWMWA_EXTENDED_FRAME_BOUNDS` for the ones that do, or the invisible resize
  border ends up in the frame.
- **Matching a UIA element on name alone** also matches the `TextBlock` inside a button, which has no
  `InvokePattern`. Always AND in a control type.
