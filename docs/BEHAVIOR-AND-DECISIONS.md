# Behavior and user decisions

This records intentional behavior at the 0.7.1 baseline (2026-12-01). Consult source, SPECIFICATION and original feedback if changing a contract.

- Multiple independently named count-up timers, optional descriptions and name suggestions. Only running segments contribute elapsed time; history exposes exact system timestamps and segment durations.
- Optional workspace setting **Only allow one timer to run at once**, off by default. Starting another stops the previous at the same captured time. Enabling it while several run retains the most recently started. Sleep/recovery must obey it too.
- Sleep time is excluded by default. Recovery offers choices; do not count interruption time unconditionally.
- Optional decimal hours display defaults ON with one decimal; two decimals are available. Exact elapsed readouts remain configurable. Elapsed months are excluded because their length is not fixed.
- Export has four columns: overall total (HH:MM:SS), daily minutes (one decimal), current timer name and description. One row per timer/day, with calendar month/day headings. Overall includes recorded days outside a selected date range; IncludeRunning controls both totals. Daily totals add all exact measured segments before display rounding. Same-name timers remain distinct. Names/descriptions use a 1:3 split of the page width remaining after narrow numeric columns. Excel comments retain timestamps and exact ticks; CSV has day separator rows.
- Overnight portions keep original timestamps while identifying the allocation day. Test leap days and 23/25-hour daylight-saving days before changing date allocation.
- Named workspace selector and New/Save/Rename/Duplicate/Delete actions. Switching stops departing timers; duplicates are stopped and preserve history. Deleted workspaces are recoverable.
- Autosave/crash recovery is enabled by default. Closing normally offers Save/Discard/Cancel; Remember this decision starts unchecked. Discard means restore the workspace-entry state.
- Name-history collection can be disabled; this does not erase suggestions already collected. Existing suggestions can be removed.
- User prioritizes efficient space: minimal margins, thin list rows, minimal whitespace, readable complete digits. Defaults use zero decorative padding; custom styles retain intentional padding. List gap is independent of grid gap, and content-fit height is default.
- App scale and timer scale are independent. Current timer/default-pop-out size controls are under the growing-clock button; app scale is in Settings. Whole-card scaling below 65% is intentional.
- Pop-outs share timer state, show a return indicator in the main entry, support context menus even in minimal views, and can use separate styles. Clicking the badge or inward teal arrow returns the timer.
- Remembered pop-out size and location are independent; each can be per timer or shared in the workspace. Reuse enabled saved values every reopening. Default-size sliders apply when size memory is absent/off. The first stable opening initializes empty memory.
- Styles support seven-segment or regular text/fonts, custom unit layouts, title/description/total visibility, backgrounds and presets. Background fitting/anchors/crop are user choices; do not impose a single fit mode.
- Interval color/flashing/audio alerts are disabled by default; custom audio and snooze/dismiss are available. Manual stop cancels snooze. Sleep/resume can preserve snooze for a resumed timer; stopped timers must not replay alerts.
- Startup audio is disabled by default and app-wide. Settings Apply commits it; workspace Discard does not undo it. Missing files produce notification rather than startup failure.

## Collaboration preferences

The user has preferred Astra for planning and Sol Medium for implementation. This is a preference, not a requirement to stop work or a guarantee that those models exist in a future account. Claude provides independent read-only review through the project script; it must not implement changes or receive action tools. Verify reviewer claims before acting.

Signing and Store submission remain paused. The user previously wanted trusted signing plus Store distribution, but identity/account setup and certificates remain unresolved. Do not resume paid setup or claim certification based on build/tests/Defender alone.


- Excel sheet2 Segment details preserves every filtered segment/day portion and its recorded name/description, original start/stop, status, short/full IDs, exact ticks/offsets and allocation day. Daily minutes appear once per timer/day; filtering detail rows can hide that carrier row. CSV remains the four-column summary. Summary comment caps no longer remove the only in-workbook copy of detail rows.


- Update confirmation (0.7.2): after a successful check finds no newer compatible release, show a themed popup saying exactly You are up to date with OK; close the checking dialog after dismissal. Enter/Escape dismiss it too. A failed/timed-out check displays its failure, never a success confirmation. Closing the check mid-request suppresses late UI. This rule is also a shared user preference for future programs. The existing install flow and GitHub-only source remain accepted for this app.

