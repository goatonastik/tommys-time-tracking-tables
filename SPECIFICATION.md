# Tommy’s Time Tracking Tables — agreed product specification

Windows 11 desktop application, C# / WPF / .NET 10. No account or server required.

## Timer behavior
- Independently add/remove/name/describe count-up timers. Simultaneous running is allowed by default; an optional workspace setting limits running to one timer and automatically stops the previous timer when another starts.
- Default total includes only running segments. Each start/resume opens a segment; stop closes it.
- History button shows exact system start/stop timestamps and exact duration for each segment.
- Reset archives the previous run; removing a timer retains exportable history by default.
- Preserve exact durations separately from rounded presentation. Default nearest 15 minutes; alternatives 1 minute / 1 hour. Exact, rounded, or both displays.
- Default HH:mm:ss. Configurable units years/days/hours/minutes/seconds/milliseconds, never elapsed months. Duration years use an explicitly labeled 365-day conversion; calendar reports use real calendar boundaries.

## Workspace and appearance
- Grid or list; manual columns, rows/automatic rows, cell width/height, spacing, list height, overflow scrolling.
- Main toolbar Timer size and Default pop-out size sliders/percentages, link off by default. Application scale is in Settings. Timer size changes logical dimensions down to 65%; below that, the entire card and its gap scale uniformly to the requested size.
- Individual workspace card resizing disabled by default, enabled in Settings. Pop-out windows remain independently resizable. Text and seven-segment displays; installed font selection.
- App and timer backgrounds independently support colors/images; fit, fill/crop, original, stretch, tile; corner/center/custom anchor with numeric positioning and visual zoom/pan/crop editor.
- Copy imported assets into application data storage.
- Named reusable style presets, import/export, inheritance from app defaults through preset and individual overrides.
- Name history with suggestions and clear/remove operations.

## Pop-outs
- Same timer state, no duplicate timing instance. Close returns timer to workspace.
- Main entry remains with a Popped out badge, status, live total, focus and return controls.
- Optional always on top; independent size/location memory enabled by default, each with a per-timer option enabled by default. Turning off per timer shares the latest value within the workspace. Saved values apply on every reopen; default size is fallback when memory is off or absent. Disabling memory retains previous values. Recover offscreen windows. Changing the default never resizes an open window.
- Separate pop-out style disabled by default. Time-only mode; independent title/description/total/control visibility.
- Every size supports right-click access to timer controls, history, information, presets/custom style, visibility, always-on-top and return.

## Alerts
- Disabled by default. Per-timer one-shot/repeating elapsed interval; color, flashing and/or sound; WAV/MP3 decoding and output bundled without WMP, local Windows sound choices, built-in fallback, volume and repetition.
- Dismiss restores normal appearance; snooze temporarily restores appearance and silences sound then alerts later.
- Consolidate missed alerts after interruption.

## Persistence and exit
- Separate data file under %LocalAppData%/TimersApp; SQLite with transactions, backups, schema versions.
- Automatic save and restore on launch separately configurable, both on by default. Manual save/load.
- Exit dialog Save and exit / Discard changes and exit / Cancel; Remember this decision initially unchecked. Choice resettable in settings.
- Discard restores session-start saved workspace, even with autosave. Does not erase prior history.
- Distinguish deliberate exit, sleep, crash. Never silently count closed-app time. Recovery offers include interruption or resume from last saved elapsed value.
- Save settings, styles, windows, history and assets; disable autosave without deleting prior saved data.

## Exports (0.7.0 revision, confirmed 2026-11-30)
- XLSX contains a four-column summary followed by a Segment details sheet (0.7.1 revision, 2026-12-01); CSV contains the four-column summary only. Both workbook sheets represent the current workspace. Export all, Only today, Date range or Custom selected timers; include archived timers and optional running snapshots.
- Exactly four ordered columns: Total time (HH:MM:SS), Daily total (min, one decimal), Timer name, Timer description. One row per timer/calendar-day. Current timer names/descriptions are shown.
- Overall total includes all retained recorded runs (including before Reset) and days outside a selected date range; the user confirmed overall rather than date-filtered totals. It repeats for each day and should not be summed. IncludeRunning false removes active segments from both totals.
- Daily totals allocate exact measured ticks to the selected local calendar day, sum all segments before rounding once to tenths of a minute (midpoints up), and store the rounded numeric value consistently in XLSX/CSV. Overall displayed seconds truncate consistently with the timer. Exact totals/timestamps remain in workbook comments; exceptionally busy day comments disclose when some segment details exceed Excel limits, with full history retained in the app.
- Calendar month/day headings preserve grouping without adding columns. CSV uses day separator rows. Grouped merged headings intentionally preclude ordinary whole-sheet sorting/filtering.
- First two columns have a consistent width sized narrowly for their data. Split remaining printable page width 1:3 between timer name and description. Wrap text, measure rows, repeat headers, print one page wide across as many pages tall as needed.
- Atomic output replacement; CSV quotes fields and neutralizes formula prefixes. Reporting uses the current system time zone; date strings remain Gregorian regardless of Windows culture.
- PDF and PNG capture current timer appearances into a previewable grid with automatic/manual rows and columns, scaling, Letter/A4 and portrait/landscape. PDF writes all pages; PNG writes the displayed page at 300 DPI.
## Implementation milestones
1. Core timer engine, segment history, persistence/recovery, functional WPF workspace.
2. Date-aware XLSX/CSV reports and rounding verification.
3. Styling, layout, scale sliders, asset editor and presets.
4. Pop-outs and interval alerts.
5. Windows accessibility, sleep/clock/multi-monitor checks, installer and release QA.

Model preference: Astra Medium for architecture and difficult correctness review; Sol Medium for routine UI implementation and polish. Tell user when a switch is worthwhile. No automatic model switching.

## Feedback revision: notes1.txt (0.2.0 preview)

- Named saved workspaces, default name `default`, with selector and New/Save/Rename/Duplicate/Delete icon actions. Only the selected workspace runs; switching offers save/discard/cancel when needed and deliberately stops departing timers. Deletions remain recoverable; duplication preserves history with stopped totals and new workspace identity.
- Responsive grouped toolbar beside T⁴, with long in-window heading/tagline removed. Percent inputs replace main scale sliders; +/- selects the next/previous 25% step. Independent pop-out scale defaults to 100%, with linking to timer scale off by default.
- Saved overlay replaces successful-save dialogs. Compact status bar is optional and off by default; failures remain visible independently. Consistent grid/list icons, smaller timer button height, resize grip at least twice the original size, larger icon artwork and responsive short/wide pop-outs.
- Two-column style settings beside a live preview, top preset actions, font entries with numeric samples, grouped font-size/padding/radius sliders, optional hidden unit labels (off), and validated custom formats using Y/D/H/M/S/MS. `H:M:S.MS` means hours:minutes:seconds.milliseconds; no calendar-month duration token.
- Workspace settings use layout sliders and draft-only Reset to defaults. Name-suggestion manager supports Remove all and stops collecting when Do not save name suggestions is selected; old suggestions remain until removed.
- Database-wide automatic backups default to 32, may be disabled independently of timer autosave, and may be deleted explicitly. Portable exports and recovery copies remain separate. Migration preserves a consistent database copy before assigning persistent workspace identity.
- Explicit preset save/delete and suggestion-management actions apply immediately, with explanatory text; cancelling a surrounding editor discards its draft only. Session Discard continues to restore entry-time settings and history, as originally agreed. Remembered exit decisions retain their existing semantics.

## Feedback revision: notes3.txt (0.4.0 preview)

- Fully visible timer drawing at small scales: measure actual glyph bounds, play control and composed rows. Default timer/pop-out styles have zero decorative padding and radius. Custom padding remains selectable; rounded clips require only geometrically necessary clearance.
- Content-fitted grid height defaults on; manual workspace height and explicit per-timer sizes remain selectable. Compact footer places title above a horizontal action row. Exact time remains readable, with context menu access at all sizes.
- Responsive two-column Settings, shorter selection fields and mint checkbox/slider accents. Settings changes remain a draft until Apply; application scale previews revert on Cancel.
- Top command rows share widths; square grid/list and growing-clock buttons. Size overlay contains timer/pop-out sliders and linking; live debounced updates preserve open pop-out geometry. Escape/outside click closes the panel.
- App-wide optional custom WAV/MP3 startup sound defaults disabled. One playback after launch/recovery, no replay on workspace switch or resume, separate from timer alerts. Preview, volume, managed import on Apply, missing-sound notification without fallback. Global startup preference and launch preferences commit atomically; workspace Discard does not undo an applied global preference. Portable workspace archives exclude it.

## Feedback revision: notes4.txt (0.5.0 preview)

- Equal Export/Settings/Appearance/Backups row aligns with Delete; labeled layout and size squares span both rows, with scrolling/reflow at narrow widths.
- Uniform whole-card shrinking below 65%, including controls/background and inter-card gaps. Lists show partial descriptions with ellipsis instead of hiding them.
- Pop-out time and play/stop fit together. Click the popped-out badge or teal inward arrow to return; focus remains available in the context menu.
- Independent per-timer/shared size/location memory reused on reopen, with normal geometry captured from user window movement and flushed before saving.


## Compact list follow-up (0.5.1 preview)
- List height fits measured content by default, independently of grid content-fit. Preserve font, time/totals, metadata and action buttons; expand for alerts/status as needed.
- List gap defaults to 4 DIPs independently of grid spacing. Settings provides a content-fit toggle, manual list row height (24–300 DIPs, constrained by actual content) and separate gap control. Existing saved manual heights remain selectable by turning content fit off.

## 0.7.0 appearance and update revision
- Decimal hours display defaults ON with one decimal, optionally two. This supersedes earlier nearest-minute display controls and the historical quarter-hour spreadsheet requirement.
- Default app text is white on dark theme backgrounds, including dropdowns and export. Application colors can be edited; user-selected timer style colors remain configurable. Native Windows color picker buttons, editable slider values, theme/image background modes and a square Add timer control are available.
- GitHub Update checks public goatonastik/tommys-time-tracking-tables releases and downloads only the pinned Windows ZIP with GitHub SHA-256. It saves/backs up current state regardless of remembered Discard, closes, verifies/stages, replaces managed files and restarts without counting downtime. Durable recovery metadata and temporary RunOnce handle interrupted replacement. First updater-capable version requires manual installation; signing/Store work remains paused.

## 0.7.1 segment detail sheet
The first sheet remains the four-column calendar-grouped report. The second, Segment details, has segment time, daily minutes (once per timer/day), recorded timer name/description, date started, actual start/stop, status, short segment ID and allocated day. It preserves every segment/day portion under the same timer/date/running filters, including archived and pre-Reset history. Original system timestamps retain offsets and full IDs in comments; running snapshots have a blank stop. Partial/recovered/clock-adjusted portions and short-ID collisions are labeled. This replaces the earlier limitation of relying on capped summary comments for segment details. The detail sheet supports filtering, frozen headers and landscape printing; the first-sheet 1:3 width rule is unchanged.

## Word export (0.8.0)
Export includes a Word (.docx) action and format option. The default derives from the user-supplied Time Listings table: centered bold daily heading with italic day/date, Letter portrait / one-inch margins, Times New Roman 12 pt, original 11 pt unit label, three bordered columns (2155/2070/5125 twips) for daily running hours rounded once to 0.1 (midpoints away from zero), current timer name and description. Preserve seven minimum body rows. Each calendar day starts a new titled page; descriptions wrap and rows can continue across pages, repeating column headers. Date/timer/running-snapshot filters match spreadsheet summary filters. No extra overall-total column is added to Word. A no-data report states that no recorded time matched the filters.
Optional font family and size overrides are per workspace; blank/default values preserve the source template. Reset Word to default immediately clears those preferences and their UI values; it does not affect spreadsheet/PDF/PNG or timer styles. Native editable DOCX output requires no Office installation. The embedded template's creator metadata is sanitized for redistribution; the original supplied file is untouched.
