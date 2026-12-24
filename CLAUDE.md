# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project

OpenCiv1 is a clean-room C# rewrite of the 1991 DOS Civilization (logic based on version 475.05). It runs on .NET 8 with Avalonia UI. The code was translated from ~140k lines of assembly into C#. That rewrite is done; the current work is cleanup and bug fixing. The aim is to keep the original's rules and feel while fixing its bugs, so `Default` behavior must stay as close to the original game as possible.

**No original game files are in the repo, and none may be added.** That includes copyrighted code, graphics, music, text and trademarks. To run the game you need a legally owned copy of the original game data (`.pic`, `.pal`, `.txt` files).

## Commands

The solution is `OpenCiv1.sln`. It has a single project, `src/OpenCiv1.csproj`.

```bash
dotnet build -c Debug                      # from repo root
dotnet run --project src -c Debug          # needs original game data, see below
```

CI (`.forgejo/workflows/pr-checks.yml`) runs from `./src` on Windows, Linux and macOS. PRs must pass these:

```bash
dotnet build --configuration Release /p:EnableNETAnalyzers=true /p:AnalysisMode=AllEnabledByDefault
dotnet format style --verify-no-changes
dotnet format analyzers --verify-no-changes
```

CI also runs `dotnet test`, but there is no test project yet, so nothing exists to run for a single test. Nullable warnings are compiled as errors (`<WarningsAsErrors>nullable</WarningsAsErrors>`).

### Game data paths

These are set in the static constructor in `src/Game/OpenCivOneGame.cs`:
- **Debug builds** read original game resources from `C:\Dos\Civ1\` on Windows or `~/Dos/Civ1/` elsewhere. On Linux, mind the case of the file names.
- **Release builds** read resources from the executable's own directory. Release files are copied into an installed original game directory.
- Preferences, saves and `Exception.log` go to `~/Games/OpenCiv1/` (saves in `Saves/`).

## Architecture

**Threading model.** `UI/MainWindow.axaml.cs` creates `OpenCiv1Game` and runs the whole game on a dedicated "game thread". The game is written as blocking, DOS-style code: it polls `kbhit()`/`getch()` and `GetMouseEvent()` in loops. The Avalonia UI thread pushes key and mouse events into queues under `OpenCiv1Game.KeyboardAndMouseLock`. It also renders the game's screen buffers on a `DispatcherTimer`, and those buffers are guarded by `OpenCiv1Game.GraphicsLock`. Any Avalonia window or dialog opened from game code must be marshalled with `Dispatcher.UIThread.Invoke`.

**Central object graph.** `OpenCiv1Game` (`src/Game/OpenCivOneGame.cs`, a partial class with globals in `OpenCivOneGameGlobals.cs`) owns one instance of every "code object" in `src/Game/CodeObjects/`. Examples are `GameEngine`, `CityWorker`, `AIEngine`, `PlayerTurn`, `UnitManagement`, `MapManagement`, `Diplomacy` and `Replay`. Each code object takes the game in its constructor as `parent` and reaches the others through its properties (`this.parent.CityWorker.…`). These classes roughly match the original executable's code segments and overlays (see `Documentation/Overlay list.txt`). The large ones (`CityWorker`, `GameEngine`, `PlayerTurn`, `AIEngine`) hold most of the game rules.

**State.** All persistent game state lives in `GameData` (`src/Game/State/`), reached through `parent.GameData`. It holds players, cities, units, continents, the 320×200 map bitmap, settings and `RuleDebugFlags`. Static rule tables (units, improvements, techs, terrain, nations) are under `State/Definitions/`. `TerrainMap/` holds the newer map model, including A* pathfinding. `LoadAndSave` reads and writes the original `CIVIL<n>.SVE`/`.MAP` format, documented in `Documentation/Save Game Data format (SVE).ods`. The `Documentation/` folder also documents the original memory layout, structures and map layers.

**Graphics.** `Graphics/GDriver` emulates the original VGA driver. It works with 8-bit paletted screen buffers (screen IDs 0–3; Alt+1/2/3 shows them for debugging), bitmaps (`GBitmap`, which loads `.pic` files), palettes and bitmap fonts. `GBitmap` uses LZW/RLE decoders from `Game/Compression`. Sound is in `NSound`.

**Other.** `IRB/` contains generic helpers (`BDictionary`, trees, `MT19937` RNG). `GlobalPreferences` and `GlobalDebugPreferences` are saved as JSON. Alt+D toggles debug mode and Alt+F toggles fast mode.

### Legacy naming you'll encounter

- Methods named like `F0_VGA_0c3e_DrawBitmapToScreen` or `F6_0000_16cd` keep the original overlay, segment and offset of the routine they replaced. There are about 2,000 of them. Keep the prefix when editing, because it ties the code to the original binary. New code uses plain descriptive names.
- Commented-out `this.oCPU.Log.EnterBlock(...)` lines and `oCPU`/`VCPU` references come from the old Virtual CPU emulation layer, which has now been removed. They are dead traces.
- Hungarian-notation variables (`iTotal`, `bIsReady`, `sName`) are being renamed when touched.

## Code conventions (from CONTRIBUTING/CONTRIBUTING.md and src/.editorconfig)

- Use tabs for indentation, CRLF line endings, and Allman braces (`csharp_new_line_before_open_brace = all`).
- Globals and public fields use PascalCase. Locals use camelCase. Backing fields use `_camelCase`. Functions use PascalCase, and an underscore is allowed (`GenerateMap_Phase1`). Loop variables are `i, j, k` (or `ii, jj, kk`).
- Remove `goto` statements where possible.
- Default gameplay must keep the original behavior. Deliberate changes are limited to bug fixes and additions in the spirit of the original.

## AI policy (CONTRIBUTING/AI_policy.md): must follow

- **Do not add `Co-Authored-By` or any other AI attribution trailer to commits or PRs.** Each commit must have a responsible human author.
- Do not write PR descriptions, issue text or review comments meant to be posted as the user's own words. AI output may be posted only in a quote block alongside human commentary.
- Every change needs human review. Contributors must understand and be able to explain the code they submit, so keep changes focused and easy to explain.
- Contributors are expected to open an Issue before submitting a PR.
