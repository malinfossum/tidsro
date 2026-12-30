# Development

How to build, test and check Tidsro from source. What it does and how to install it is in the [README](../README.md).

## Requirements

- Windows and the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- PowerShell 7 for `publish.ps1`
- [Inno Setup](https://jrsoftware.org/isinfo.php), only for building the installer: `winget install --id JRSoftware.InnoSetup -e`

## Run it

```powershell
dotnet run --project src/Tidsro
```

Only one Tidsro runs at a time, so quit the installed one first. This build reads and writes the same `%AppData%\Tidsro` as the installed app. To work without touching your own schedule, use a [rig](../tools/rigs/README.md).

## Test

```powershell
dotnet test
```

The suite proves the logic, but it cannot see the rendering. The Week tab has shipped three defects that a green test run said nothing about, so check a change there with one of these:

- [`tools/rigs/`](../tools/rigs/README.md) drives the real app against a throwaway copy that cannot touch your own schedule.
- [`tools/screenshots/`](../tools/screenshots/README.md) re-shoots the screenshots from a fictional week.

## Drive the app

Five journeys through the real UI, to run after a change the suite cannot see. They use a rig, a copy with its own data that can run beside the installed Tidsro.

**Start** (PowerShell 7):

```powershell
$root = "$env:TEMP\tidsro-drive"
./tools/rigs/Build-Rig.ps1 -Root $root -Mutex Tidsro.SingleInstance.RigDrive
$rig = ./tools/rigs/Seed-Fixture.ps1 -Root $root -Tab 0 | Select-Object -Last 1
```

**Ready when** `Seed-Fixture.ps1` returns. It waits for the main window, about 3 seconds, and throws if none appears.

**Seed data:** a fictional week with four recurring alarms (07:30 Morning walk, 09:00 to 11:00 Lecture, 13:00 to 14:30 Lab, 16:15 Reading group) and a one-time alarm at 20:00 tomorrow. The file is `$root\appdata\Tidsro\data.json`.

| # | Do this | Expected |
|---|---------|----------|
| 1 | Quick timers: duration `0:05`, label "Tea", **Start**. Wait for the card, then press **+5 min** | The card says "Tea complete" and the window you were in keeps the focus. A new countdown starts at 05:00 |
| 2 | Schedule: time `6`, label "Water plants", Repeat **Weekdays**, **Add** | The alarm is listed as 06:00. `data.json` has five recurring alarms, the new one with `Days` 31 |
| 3 | Edit the 16:15 alarm, set the end time to `17:00`, **Save**. Open Week | `EndMinute` is 1020. Week shows Reading group on Thursday from 16:15 to 17:00 |
| 4 | Skip the 13:00 alarm, then **Undo skip**. Delete it, then **Undo** | `NextFireAt` moves one week ahead and back. The alarm is still there after the second undo |
| 5 | Close the window, then start the same `.exe` again. End the rig with `Stop-Process -Id $rig.Id` and start it once more | Closing leaves the process running in the tray. The second start exits on its own. After the restart all five recurring alarms are still there |

**Traps:**

- `data.json` still holds a deleted alarm while the **Undo** bar is up. The deletion is written when the bar goes away.
- The card's buttons are hidden until you hover over the card or give it keyboard focus. A screenshot of a card at rest shows none.
- A finished countdown stays in the list, and in the strip as "Running 00:00", until its card is closed.
- The buttons on an alarm row are named by time ("Skip the next alarm at 13:00"), not by label.
- **Edit** opens a modal dialog, so a script that presses it through UI Automation waits until the dialog closes. Press it from a separate process.
- Only stop the process id the rig returned. Stopping every `Tidsro` process takes the installed one with it.
- More traps are listed in [`tools/rigs/README.md`](../tools/rigs/README.md).

When you are done, stop the rig and delete `$root`.

## Build the downloads

```powershell
./publish.ps1
```

It publishes a self-contained, single-file `Tidsro.exe` (portable) into `dist/` and wraps it in `Tidsro-Setup.exe` (a per-user installer) with Inno Setup. It stops a running Tidsro first, because a running copy locks the build output. The version number comes from `<Version>` in `src/Tidsro/Tidsro.csproj`.

Attach both `.exe` files to a [GitHub Release](https://github.com/malinfossum/tidsro/releases).

## Folder layout

| Folder | What is in it |
|--------|---------------|
| `src/Tidsro/` | The app: `Models/`, `Services/`, `ViewModels/` and `Views/` (MVVM), with `Resources/` and `Assets/` |
| `tests/Tidsro.Tests/` | xUnit tests |
| `installer/` | The Inno Setup script |
| `tools/` | Verification rigs and the screenshot rig |
| `docs/` | The user guide, glossary, decision records, screenshots and brand files |

## Before a larger change

Read the [glossary](glossary.md) for the words Tidsro uses for its parts (countdown, card, heads-up, block), and the [decision records](adr/) for the reasons behind the design and the alternatives already turned down.
