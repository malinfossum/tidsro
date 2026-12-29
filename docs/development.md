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
