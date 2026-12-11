# Tommy’s Time Tracking Tables

A Windows 11 desktop stopwatch workspace built with C#, WPF, and .NET 10.

## Run on Windows 11 (64-bit Intel/AMD)

Download the installer from [GitHub Releases](https://github.com/goatonastik/tommys-time-tracking-tables/releases/tag/v0.8.0-preview) and run **Tommys-Time-Tracking-Tables-Setup-0.8.0.exe** to install this preview for your Windows account. Local builds place it under `artifacts/installer`. Setup adds a Start menu shortcut and offers an optional desktop shortcut. The runtime is included, and administrator access is not required. Save and close the app before installing again. Uninstalling preserves saved data. This preview is unsigned, so Windows may show an unknown-publisher warning.

The same release also offers **Tommys-Time-Tracking-Tables-win-x64.zip** as a portable build. Extract it and run `TimersApp.exe`. It includes the runtime and uses the same local workspace data as the installer. Separate `.sha256` files are provided for both downloads.

The installer also accepts Windows 10 22H2, the current test machine. Windows 11 remains the intended target; clean Windows 11 testing is still pending.

Alternatively, use the portable package:

Extract **Tommys-Time-Tracking-Tables-win-x64.zip**, double-click **TimersApp.exe**. Keep the extracted files together. The .NET runtime is included; no SDK or Excel installation is needed. This portable build does not install shortcuts or register file associations.

From the source workspace, **Start Tommy's Time Tracking Tables.cmd** opens the standalone build when present, with a development-build fallback. This is a preview pending live interaction and clean-Windows validation. See `SPECIFICATION.md` for the agreed requirements and `PROGRESS.md` in the source workspace for verification status.

## Updates and appearance

The **Update** button checks this public GitHub repository. **Update and restart** saves current timers and a pre-update database backup, closes the app, downloads and verifies the ZIP, replaces application files and relaunches. Update downtime is excluded. The first updater-capable release must be installed manually; earlier versions cannot add the Update button themselves. Pre-update backups remain separately from automatic backup rotation. Interrupted replacements retain recovery files; follow any repair prompt before using a damaged installation.

Application colors, native Windows color pickers, theme/image backgrounds and editable slider values are available in Appearance and Settings. Default app text is white against the dark theme; custom timer styles remain configurable.

## Available now

- Named workspaces with a selector, New/Save/Rename/Duplicate/Delete actions and recovery of deleted workspaces. Switching stops timers in the workspace being left; only the selected workspace runs. Duplicate copies are stopped and retain recorded history.
- Independent named timers with optional descriptions and name suggestions.
- Optional **Only allow one timer to run at once** in Settings, off by default. Starting another timer ends the previous timer's segment and begins the new one at the same recorded system time. Turning the option on while several timers run keeps the most recently started timer running.
- Timer starts recorded in 0.5.3 or later keep their order across system clock changes and workspace recovery. Earlier saved segments lack an order number and use their recorded system start time as a fallback.
- Start/stop/resume; exact running totals and optional decimal hours, enabled with one decimal by default (two decimals optional).
- Segment history with full system timestamps; reset and archive retain historical records.
- The square growing-clock button opens Timer size and Default pop-out size sliders/percentages with optional linking. Application scale is in Settings; open pop-out windows keep their size.
- Pop-out windows with shared timer state, clickable return badge/inward teal arrow, proportional time/play controls, context menus and always-on-top.
- Two-column style editor with live preview, font samples, preset actions, dimension sliders, vector seven-segment digits and custom number layouts. Use `H:M:S.MS` for `00:00:00.000`; hide-unit-labels is off by default.
- Separate pop-out styles and independently remembered sizes/locations, per timer or shared within the workspace. The first opening initializes an empty memory; enabled memories then apply every reopening, even if the default slider changes. Turn size memory off to use the size slider instead. Hidden buttons remain available by right click.
- Image backgrounds with fit/fill/original/stretch/tile, anchors, zoom/pan/crop; portable preset import/export with embedded images.
- List rows fit their contents by default, with a 4-pixel list gap independent of grid spacing. Settings offers manual list height and separate list spacing. All controls and information remain available; alert rows expand as needed. If a saved workspace had a custom list height, turn off **Fit list row height to content** to use it; manual rows cannot be shorter than their visible content.
- Whole-card shrinking below 65%, partial list descriptions with ellipsis, compact grid cards and horizontal list rows, complete measured digits, zero decorative padding in default styles and content-fitted grid height. Manual height and individual resizing remain available in Settings; custom styles retain their padding. Use **Use compact default timer style** to update a saved workspace's default appearance without changing its custom presets.
- Two-column Settings that reflow on narrow screens; mint checkbox indicators and slider knobs match Add timer.
- Optional custom WAV/MP3 startup sound, disabled by default, with volume and Test/Stop. Plays once after opening/recovery, independently of timer alerts. Settings selection is copied into managed storage only on Apply. Missing startup audio is skipped with a notification.
- Interval color/flashing/audio alerts, WAV/MP3 playback with bundled open-source decoders, local Windows sound choices, custom sounds, dismiss and snooze (alerts disabled by default). No Windows Media Player installation is needed.
- SQLite autosave, a Saved overlay, an optional compact status bar (off by default), recovery choices and save/discard/cancel exit dialog with optional remembered decision.
- Sleep/resume handling with sleep time excluded by default; backup browser, damaged-database recovery and portable backups containing image/audio assets.
- Word (.docx) export matches the supplied Time Listings template: a centered daily title and three bordered columns for daily hours rounded to 0.1, current timer name and description. Letter paper, Times New Roman and original spacing/widths are retained. Each day starts a new page; long descriptions flow across pages with repeated column headers. Export filters apply. Optional Word font/size settings are saved per workspace; **Reset Word to default** immediately restores the original template formatting (even if the dialog is later cancelled). Neither Microsoft Word nor Excel is required to export.
- Four-column Excel/CSV export: overall timer time (HH:MM:SS), daily minutes to one decimal, timer name and description. Calendar month/day headings; narrow numeric columns and a 1:3 name/description width split. Excel cell comments retain exact segment timestamps. Export all, Today, Date range or Custom timer selection. PDF/PNG export captures timer appearances with a grid preview, scaling, rows/columns, paper size and pagination.

## Data

Default location: `%LocalAppData%/TimersApp/workspace.db`. Save/stop/start operations persist immediately when autosave is enabled. Running snapshots are saved every five seconds, so a crash can lose up to the latest checkpoint interval if interruption time is excluded. Timestamped backups are made hourly during autosave, on manual save and on clean exit; the latest 32 are normally retained (locked older files are retried on the next backup). **Backups** configures the database-wide backup limit, disables automatic snapshots, deletes snapshot files, recovers deleted workspaces, or exports/imports a portable `.t4backup` containing one workspace and its referenced images/sounds. Disabling snapshots does not disable timer autosave or explicit portable exports. Database snapshots contain all saved workspaces.

The first upgrade preserves a consistent pre-migration database as `before-workspaces-*.db` and migrates existing content to `default`. This schema is newer than v0.1.0 can read; retain that preserved database if you need to roll back. Newer saved work cannot be opened in the old preview.

Timer-name suggestions can be cleared together or individually. **Do not save name suggestions** stops collecting new names; existing suggestions remain until removed. Workspace settings edit a draft; Reset to defaults does not erase timers or history.

Startup sound is an app-wide preference saved on Apply; workspace Discard and workspace Reset to defaults do not undo it. Use its own Disable / reset control to clear it. Single-workspace portable backups do not include this global setting. Database snapshots retain its reference but do not embed managed asset files; retain the assets folder when moving the full database.

On exit, Save keeps current changes; Discard restores the workspace from when you entered this workspace. Remember this decision is initially unchecked. Reset or archive preserves recorded history. Overall exported totals include all retained runs (including before Reset) and recorded days for each timer, even outside a date filter. The overall value repeats on each day row and should not be summed. Daily minutes sum measured running segments before rounding once to a stored tenth of a minute. Date range, timer selection and running-snapshot filters apply to daily rows; disabling running snapshots also excludes them from overall totals. Excel preserves all segment/day details in a second sheet using the same filters. Summary comments remain limited on very busy days; the second sheet retains every row. Original recorded names/descriptions are kept there, while the summary uses current names. CSV contains the four fields with day separator rows. Merged calendar headings intentionally prevent ordinary whole-sheet sorting/filtering.

Development tests use `TIMERSAPP_DATA_DIR` to isolate their files under `artifacts/`. That environment variable is not required for normal use.

## Build and verification

Run `./build.ps1` in PowerShell to build and run the 90-check verification suite. Run `./publish.ps1` to produce the self-contained Windows x64 folder and ZIP under `artifacts/release`. Both prefer the project-local .NET 10 SDK and otherwise use an installed .NET 10 SDK. A fresh checkout needs Windows and the .NET 10 SDK; generated files stay under ignored .tools and artifacts folders. Network access is needed when restoring missing packages.

The suite covers independent timers, stopped/sleep gaps, duplicate starts, clock changes, reset/history preservation, name snapshots, rounding boundaries, crash recovery, date clipping, leap days, 23/25-hour daylight-saving days, active snapshots, atomic preferences, schema migration, damaged-database recovery, Excel totals/offsets, style inheritance/persistence, alerts/snooze, portable presets/backups, 50 active timers and offscreen WPF layout renders. The standalone app launches and exposes its controls through Windows accessibility. Accessible timer/readout names and dialog labels are checked offscreen; focus a timer and press Shift+F10 or the menu key to reach hidden controls. Live pointer interaction, audible playback, screen readers, mixed-DPI monitors and a clean Windows installation remain unverified.

## Structure

To build the installer, install Inno Setup 6 and run `./build-installer.ps1`. It publishes the app, compiles Setup, and writes a SHA-256 checksum under `artifacts/installer`. Use `-SkipPublish` only with an already verified current publish folder. The build looks for Inno Setup in `.tools/inno`, standard installation folders, and PATH.

- `src/TimersApp.Core`: serializable records, timing engine and calendar allocation; no WPF dependencies.
- `src/TimersApp.Desktop`: WPF views, dialogs, SQLite storage and workbook writer.
- `tests/TimersApp.Tests`: deterministic engine/integration checks and rendered preview.

The presentation layer uses event-driven views and isolated draft editors. Timer correctness, style resolution, duration formatting and alert scheduling remain in Core. Appearance and interval settings are stored alongside the workspace and obey the same save/discard behavior.


## Automated Windows builds

The GitHub Actions workflow builds and tests on Windows, then uploads the portable ZIP and rendered previews as workflow artifacts. It runs on pushes to main, pull requests and manual requests. The initial GitHub Windows build passed, including tests, packaging and artifact upload.

## Continuing development

Read [START-HERE.md](START-HERE.md) for an account-independent handoff, architecture, decisions, known issues and release instructions.




