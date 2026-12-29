# Using Tidsro

The full guide. What Tidsro is and how to install it is in the [README](../README.md).

- [The window and the tray](#the-window-and-the-tray)
- [Quick timers](#quick-timers)
- [Cards](#cards)
- [Schedule](#schedule)
- [Week](#week)
- [Settings](#settings)
- [My sound](#my-sound)
- [Backup and restore](#backup-and-restore)

## The window and the tray

Launching Tidsro opens its window. It remembers where you last placed it and how big it was. Closing the window tucks Tidsro back into the system tray, where it keeps running until you choose **Quit** from the tray menu. Left-click the tray icon any time to reopen it.

When Tidsro is started automatically with Windows, it stays quietly in the tray.

A compact strip below the tab content shows whatever is counting down, whichever tab you're on.

## Quick timers

- **Duration:** pick a preset (5, 30 or 60 minutes) or type your own: `25` (minutes), `5:00` (mm:ss), or `1:30:00` (h:mm:ss). Invalid input shows a calm inline message.
- **Label:** optional, to tell timers apart.
- **Sound:** choose one for the next timer from the dropdown. **▶** previews it. It starts from your default sound and applies to both presets and custom timers. **My sound** appears in the list once you have chosen your own .wav or .mp3 in [Settings](#my-sound).

Several countdowns can run at once, stacked soonest-first, each with a live mm:ss (or h:mm:ss) countdown.

- **Pause** and **resume:** paused timers dim and drop below the active ones.
- **Reset** goes back to the full duration. Resetting while paused keeps the timer stopped at the start.
- **Cancel** removes the timer and drops a brief **Undo** bar at the bottom.

## Cards

When a timer or an alarm is done, a calm card appears in the bottom-right corner. It does not steal focus. Several cards stack upward and dismiss independently.

<p align="center">
  <img src="screenshots/completion-card.png" alt="A finished timer shown as a small dark card reading complete, Laundry done, with +5 min, Restart, and Dismiss buttons." width="320"><br>
  <em>A finished timer surfaces as a calm corner card. It never steals focus.</em>
</p>

- **+5 min** arms a new 5-minute countdown. On an alarm's card it rings again 5 minutes later, and shows in the Schedule until then.
- **Restart** runs a finished countdown again at its original duration.
- **Dismiss** closes the card.

Press **Ctrl+Alt+T** to bring the latest card into keyboard focus. **Tab** reaches the buttons and **Enter** activates one. Focus returns to your previous app when you dismiss the card.

## Schedule

Type a time (`14:30`, or 24-hour shorthand like `9`, `930`, or `1430`), an optional label, choose a sound, set **Repeat** (Once, Daily, Weekdays, Weekends, or days you pick), and click **Add** (or press **Enter**). The alarm is saved immediately. Turn on **Warn me 5 minutes before** for a quiet heads-up ahead of the alarm.

<p align="center">
  <img src="screenshots/schedule.png" alt="The Schedule tab: a form for adding an alarm (time, label, sound, repeat, and a pre-alarm warning toggle), three alarms below (10:30 on Thursday, 08:00 to 08:45 on Monday, Wednesday and Friday, 11:30 on weekdays), each with a gold on/off toggle, its sound, and icon buttons to skip the next occurrence, edit and delete. The 11:30 alarm has its next occurrence skipped and says when it rings next. A slim strip along the bottom shows a timer still counting down on the other tab (Running 05:00, Laundry done)." width="560"><br>
  <em>The Schedule, and the strip along the bottom keeping a running timer in view.</em>
</p>

A one-time alarm fires once. A recurring alarm repeats on its days. The list is sorted by what rings next, and each row shows the alarm's time, repeat days, label and sound.

- **Edit** (pencil) opens the alarm in a dialog. **Save** commits, **Cancel** discards.
- **Delete** removes the alarm. Click **Undo** in the bar at the bottom to restore it while the bar is up.
- **Switch an alarm off** with the toggle on its row to keep it without it firing or warning, handy for pausing recurring alarms over a holiday. Off alarms dim, drop to the bottom of the Schedule, and stay off across restarts.
- **Skip** on a recurring alarm that is on passes over its next time without switching it off. Each press skips one more, and **Undo skip** takes back the latest. The row shows how many are skipped and when the alarm rings next, until the skipped time has passed.

If the PC was asleep or Tidsro wasn't running when an alarm's time passed, the alarm still fires within a 5-minute grace window.

<p align="center">
  <img src="screenshots/alarm-dialog.png" alt="The Edit alarm dialog: an 08:00 alarm labeled Morning walk that ends at 08:45, with a sound picker on Piano jingle, repeat set to Custom with Monday, Wednesday and Friday picked from a row of day buttons, the 5-minute pre-alarm warning switched on with a gold toggle, and Save and Cancel buttons." width="344"><br>
  <em>Editing an alarm: an end time, per-alarm sound, custom repeat days, and the optional 5-minute warning.</em>
</p>

## Week

The **Week** tab lays your repeating alarms out as a timetable. It is read-only: alarms are added and edited on the Schedule.

<p align="center">
  <img src="screenshots/week.png" alt="The Week tab: five columns from Monday to Friday with Thursday marked as today by a gold dot and gold heading, rows of repeating alarms from 07:30 Morning walk downwards with their times in a left-hand gutter. A Lecture block on Monday, Wednesday and Friday and a Focus block on Tuesday and Thursday each run as a vertical stripe down the rows they cover; on Tuesday a Lab sits beside the Focus block in its own lane, and Thursday's block is marked in gold as the one happening now." width="560"><br>
  <em>The Week tab: blocks drawn at their length, and no columns spent on a free weekend.</em>
</p>

- **Agenda or grid:** a narrow window shows a day-by-day agenda, and a wide one shows a grid. When a wider window would fit the grid, the agenda offers to widen it in one click.
- **Only the times you use:** a free afternoon costs no space. Each row states its own time, so an alarm at 12:15 says 12:15 rather than the half hour it falls in.
- **Weekends:** Saturday and Sunday get columns only when something falls on them, or when today is one of them. Otherwise the week stays five columns wide and says so beneath.
- **Today** is marked in both views.

Give an alarm an optional **end time** and it becomes a block, drawn down every half hour it covers, so a two-hour lecture looks like one. Two blocks that overlap share the column side by side, and an alarm falling inside a block keeps its own place beside it. Whichever block is happening now is marked. An end time changes nothing about when Tidsro chimes: it still sounds at the start only.

## Settings

Open **Settings** at the bottom left of the main window to toggle launch-at-startup and choose a default sound. Changes apply when you click **Save**. **Cancel**, **Esc**, or closing the window discards them.

<p align="center">
  <img src="screenshots/settings.png" alt="The Settings window: launch at startup switched off, the default sound for new timers on Soft chime, the My sound section holding Doorbell.wav with Choose file, preview and Remove buttons, a Data section with Export data, Import data, Clear all alarms and Reset all settings, the typeface credit with a View font license button, and Save and Cancel at the bottom." width="344"><br>
  <em>Settings: the default sound, your own sound, and your data.</em>
</p>

## My sound

**My sound** in Settings is where you use your own audio. **Choose file…** picks a .wav or .mp3, which then shows up as **My sound** in every sound dropdown. There is one at a time: choosing another replaces it, and **Remove** clears it. Choosing and removing happen straight away rather than waiting for **Save**.

- **The file is copied** into Tidsro's own folder. Moving, renaming or deleting the original, or picking it off a memory stick, does not leave your alarms silent.
- **Limits:** a **.wav** or **.mp3** under 5 MB that Windows can play, and an .mp3 can be at most 5 minutes long. Tidsro reads the file itself rather than its name, so a file with the wrong extension is still used for what it is. Anything else is refused with a message rather than accepted and silent.
- **An .mp3 is turned into a .wav** as it is copied in, with the MP3 decoder built into Windows. Every sound then plays the same way, and the copy is larger than the original file.
- **A backup carries the sound's name**, without the audio. Restore one on another machine and the slot reads *No sound chosen* until you pick the file again. Alarms set to it stay quiet in the meantime rather than falling back to a chime you did not choose.

## Backup and restore

**Settings → Data → Export data…** writes everything (your alarms *and* your settings) to a JSON file wherever you choose. **Import data…** reads one back, and asks first whether to restore only the alarms or everything, so a file from another machine can't move your window or change your launch-at-startup setting unless you say so.

Before an import replaces anything, Tidsro copies your current data to `%AppData%\Tidsro\data-before-import.json`. If an import turns out to be the wrong file, import *that* file to get back where you were.

There is only ever one such copy, and **every import replaces it**. So if an import wasn't what you wanted, restore it before importing anything else. Two imports in a row and the copy describes the first import, not your original data. If you want a backup that stays put, export one.

An export is an ordinary, unencrypted JSON file. Your alarm labels are readable by anything on the machine. Windows also redirects **Documents** into OneDrive on many installs, so saving there uploads a copy; pick a local folder if you would rather it stayed on the machine.
