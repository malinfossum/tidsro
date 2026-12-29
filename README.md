<p align="center">
  <img src="docs/brand/tidsro-lockup.png" alt="Tidsro" width="480">
</p>

# Tidsro

A calm, dark-mode-first desktop timer for Windows: **countdown timers** and **clock-time alarms** that nudge you with a **quiet corner card** instead of a flashy notification.

> **Tidsro** is Norwegian: *tid* (time) + *ro* (calm / peace), roughly *"calm time."* The name is the whole idea: a timer that's visible when you need it and invisible when you don't.

**[Download the latest release](https://github.com/malinfossum/tidsro/releases/latest)**: free, open source and no account.

<p align="center">
  <img src="docs/screenshots/main-window.png" alt="Tidsro on the Quick timers tab, one of three tabs (Quick timers, Schedule, Week): the running countdown shown large in its own card (29:43, done 01:53, Reading), preset buttons for 5, 30, and 60 minutes, fields for a custom duration and label with a sound picker, and the three running timers listed below (Reading, Laundry done, Water the plants). The surfaces are near-black with a single gold accent." width="560">
</p>

---

## Features

- **Countdown timers:** start one from a preset (5, 30 or 60 minutes) or type your own duration. Run several at once, each with its own label and sound, and pause, resume or reset any of them.
- **Alarms:** ring once at a clock time, or repeat daily, on weekdays, on weekends or on the days you pick. A heads-up 5 minutes before is optional.
- **Skip or switch off:** pass over the next time a repeating alarm rings, or switch any alarm off and keep it for later.
- **Week tab:** see your repeating alarms as a timetable. An alarm with an end time is drawn as a block at its real length.
- **Sounds:** six built-in chimes, your own .wav or .mp3, or silence.
- **Sleep and restarts:** an alarm that passes while the PC sleeps or Tidsro is closed still rings if you are back within 5 minutes.

<p align="center">
  <img src="docs/screenshots/completion-card.png" alt="A finished timer shown as a small dark card reading complete, Laundry done, with +5 min, Restart, and Dismiss buttons." width="320"><br>
  <em>A finished timer surfaces as a calm corner card. It never steals focus.</em>
</p>

<p align="center">
  <img src="docs/screenshots/week.png" alt="The Week tab: five columns from Monday to Friday with Thursday marked as today by a gold dot and gold heading, rows of repeating alarms from 07:30 Morning walk downwards with their times in a left-hand gutter. A Lecture block on Monday, Wednesday and Friday and a Focus block on Tuesday and Thursday each run as a vertical stripe down the rows they cover; on Tuesday a Lab sits beside the Focus block in its own lane, and Thursday's block is marked in gold as the one happening now." width="560"><br>
  <em>The Week tab: blocks drawn at their length, and no columns spent on a free weekend.</em>
</p>

---

## Install

**Most people should install it:**

1. Download **`Tidsro-Setup.exe`** from the [latest release](https://github.com/malinfossum/tidsro/releases/latest).
2. Run it. Windows may warn *"Windows protected your PC"* because the app isn't code-signed ([why](docs/adr/0005-releases-stay-unsigned.md)). Click **More info → Run anyway**.
3. Click through the short wizard. Tidsro installs just for you (no admin), adds a Start Menu shortcut, and starts in the system tray.

**Prefer not to install?** Download **`Tidsro.exe`**, the portable build, from the same release and double-click it. The same warning can appear.

Both builds run on any 64-bit Windows PC, with no .NET required.

Uninstall any time from **Settings → Apps → Installed apps → Tidsro**. The uninstaller asks whether to also delete your alarms, settings and log. A silent uninstall (a script or a package manager) never asks and keeps them.

---

## Usage

| To | Do this |
|----|---------|
| Set a custom timer | Type `25` (minutes), `5:00` or `1:30:00` |
| Set an alarm | Type `14:30`, or shorthand like `9`, `930` or `1430` |
| Reach the latest card from the keyboard | Press **Ctrl+Alt+T** |
| Reopen the window | Left-click the tray icon |
| Quit | Choose **Quit** in the tray menu. Closing the window keeps Tidsro running |

Everything else, from skipping an alarm to adding your own sound: [Using Tidsro](docs/using-tidsro.md)

---

## Your data

Local-first: no accounts, no network. Your alarms, settings and log stay on your machine in `%AppData%\Tidsro`.

**Export data…** in Settings saves your alarms and settings to a file, and **Import data…** brings them back. The file is not encrypted, so your alarm labels are readable in it. Read [Backup and restore](docs/using-tidsro.md#backup-and-restore) before you import: Tidsro keeps one safety copy, and every import replaces it.

---

## Who it's for

Anyone who works or studies at a computer and wants to hold their focus through the day without reaching for a phone or juggling several apps. Set your day (or your whole week) once, then forget it: Tidsro runs quietly in the background, so your phone can stay on Do Not Disturb or in another room. It's built to *hold* your attention, not grab it.

**Why I built it.** I went looking for a focus tool while studying and couldn't find one that did both timers *and* recurring alarms while staying clean and minimal. So I built the one I wish I'd had before I started school. It turns out to be just as useful in a workday as a study day.

---

## Roadmap

Everything on the original list has shipped. I add to Tidsro when something turns out to be missing in daily use, and the [changelog](CHANGELOG.md) has what's new in each release.

One absence is deliberate: an alarm with an end time chimes at its start only. A second chime would mean Tidsro had to remember which occurrences have already ended, and the scheduler is [built to do without that](docs/adr/0002-fire-once-without-a-ledger.md).

---

## Stack

C#, .NET 10, WPF, MVVM (CommunityToolkit.Mvvm), H.NotifyIcon · xUnit · Inno Setup · CI via Ward

---

## Development

Pull requests are welcome. Before a larger change, read the [glossary](docs/glossary.md) for the words Tidsro uses and the [decision records](docs/adr/) for the reasons behind the design and the alternatives already turned down.

Build from source, tests, verification rigs and folder layout: [docs/development.md](docs/development.md)

---

## Links

- [Releases](https://github.com/malinfossum/tidsro/releases)
- [Changelog](CHANGELOG.md)
- [Report an issue](https://github.com/malinfossum/tidsro/issues)

## License

Apache License 2.0. See [LICENSE](LICENSE). © 2026 Malin Fossum.

Tidsro bundles IBM Plex Sans and IBM Plex Mono, licensed under the SIL Open Font License 1.1.
See [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
