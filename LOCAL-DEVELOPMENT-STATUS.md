# 0.8.0 published — template-based Word export — 2026-12-11

Published https://github.com/goatonastik/tommys-time-tracking-tables/releases/tag/v0.8.0-preview from e08a6590b3e15236ec7cb1af9235ca875fdf6cc5. Export Word produces editable DOCX using the supplied Time Listings template by default: centered daily title, daily hours rounded to 0.1, name and description, original TNR fonts/column widths/Letter margins. Filters match spreadsheet summary. Per-workspace font/size overrides and Reset Word to default are implemented; no-op export/reset avoids scratch-workspace saves. Original template is untouched; embedded metadata is sanitized. Other exports are unchanged.

All 90 checks pass, including DOCX schema validation, Unicode/filters/rounding, reset, white export text and locked destination cleanup. Native Word renders inspected: 12 timers across two days (2 pages), 90-line description across two days (10 pages), custom font and reset. A 21-row page-boundary reproduction produced blank pages; invisible 1pt trailing spacers corrected four pages to two, with normal two-page PNG hashes unchanged. Read-only Claude reviews found no confirmed blockers; a theoretical 2pt spill window with arbitrary custom sizing remains unverified. Bundled LibreOffice absent; clean Windows 11 testing still pending.

Self-contained 0.8.0.0 launched/responded/closed normally against isolated data, preserving timers/assets; all 437 manifest hashes verified. Installer compiled. All six GitHub asset digests/sizes match. Windows CI passed: https://github.com/goatonastik/tommys-time-tracking-tables/actions/runs/48886035951. Verified OneDrive copy: C:\Users\Laptop\OneDrive\Codex Releases\Tommy's Time Tracking Tables\0.8.0 (installer, ZIP, checksums, examples, runnable Portable). Source Start command selects this local publish. Signing remains paused. See docs/WORD-EXPORT.md and docs/evidence/0.8.0-release.json. Older entries below are historical.

---
# 0.7.2 published — update confirmation — 2026-12-07

Published https://github.com/goatonastik/tommys-time-tracking-tables/releases/tag/v0.7.2-preview. A successful check with no newer compatible release shows a themed white-text "You are up to date" popup with OK; Enter/Escape also dismiss. Failed checks/timeouts do not claim success. A live GitHub WPF harness verified popup text/color/OK/checking-dialog closure, and a forced HTTP timeout verified the error outcome. Keyboard dismissal is implemented and reviewed but not separately exercised. All87 automated checks and Windows CI47974125087 passed. Read-only Claude final review20261207-194916-830 found no confirmed correctness defect in the changed path. Packaged0.7.2.0 opened/responded/closed normally with isolated data; all437 manifest files verified. All5 GitHub asset sizes/digests match local files. Verified local copies: C:\Users\Laptop\OneDrive\Codex Releases\Tommy's Time Tracking Tables\0.7.2. Signing remains paused; existing two-click GitHub-only install flow is otherwise unchanged. The new no-update confirmation rule is saved in the global C:\Users\Laptop\.codex\AGENTS.md and project AGENTS.md for future programs. Release/source/hash evidence: docs/evidence/0.7.2-release.json. Earlier entries below are historical.

---
# 0.7.1 published — second Excel sheet

2026-12-01: User requested the removed spreadsheet columns on a second sheet. Implemented Segment details, preserving the first four-column sheet unchanged. Both use the same date/timer/running filters; second-sheet metadata comes from recorded segments, with original start/stop timestamps, status, short/full IDs, exact allocation and calendar day. CSV remains summary only. All 87 checks pass. Read-only Claude review artifacts/claude-reviews/20261201-021028-584/review.md found no confirmed arithmetic, data-loss or filter-consistency defect. Packaged app 0.7.1.0 launched/responded/closed normally with isolated data and all 437 manifest hashes verified. Installer compilation passed. Published https://github.com/goatonastik/tommys-time-tracking-tables/releases/tag/v0.7.1-preview from source 838b694f5fadae466efb7d69796fda23e15a9259. Windows CI46614388391 passed. All five uploaded asset hashes/sizes match; a public download through actual updater code matched the tested ZIP. Verified local copy: C:\Users\Laptop\OneDrive\Codex Releases\Tommy's Time Tracking Tables\0.7.1 (installer, ZIP, checksums, example workbook and runnable Portable folder). See docs/evidence/0.7.1-release.json. The 0.7.0 publication below is historical. Native Excel visual validation and large-history performance remain unverified.

---
# Development and release status — 0.7.0

Updated 2026-11-30. Read this before continuing from START-HERE. The source repository is now **public**; the user confirmed visibility and the app's unauthenticated GitHub release-feed/download test succeeded. **v0.7.0-preview is published** at https://github.com/goatonastik/tommys-time-tracking-tables/releases/tag/v0.7.0-preview. Source commit 09551d4f3fbddaaad99140cb5f8c2d53855afca4 preserves both Git histories.

## Publication authorized

On 2026-11-30 the user supplied the requested spreadsheet layout and explicitly resumed normal GitHub updates. Each timer/day row shows overall timer time as HH:MM:SS, daily total in minutes to one decimal, timer name and description. Overall includes days outside the chosen range (confirmed by user); disabling running snapshots excludes running segments from both totals. The two time columns fit their data, with the remaining page width split 1:3 between name and description. Month/day headings retain calendar grouping without extra columns. Exact segment timestamps remain in Excel comments, capped with an explicit omitted-count notice on exceptionally busy days; full history remains in the app. Signing and Store work remain paused.

For finished releases: consistent versions, ZIP root contents (no enclosing folder), verified copies under `C:\Users\Laptop\OneDrive\Codex Releases\Tommy's Time Tracking Tables\`, plus GitHub assets. Preserve divergent Git histories and never force-push.
## Implemented requests

- Display decimal hours (90 minutes = 1.5 h), ON with one decimal by default, optionally two; old interval-rounding controls removed. The old quarter-hour spreadsheet column is replaced by the confirmed four-column report.
- Pure-white application text defaults and dark theme control backgrounds, including radio labels, dropdowns, access-key labels, tables, menus and export screens. Explicit user-selected timer style colors remain configurable.
- Editable slider values, Enter/blur commit and Escape revert, preserving underlying precision.
- Windows native color-picker buttons, application color editor, theme/image background modes and larger square Add timer button.
- PDF and PNG buttons in Export. Frozen timer-appearance snapshots, refresh, automatic/manual grid, scaling, Letter/A4, portrait/landscape and pagination. PDF writes all pages; PNG saves the displayed page at 300 DPI. Captures are images, not searchable text.
- GitHub Update button and external helper mode. Version is now 0.7.0. Users will need the first updater-capable installer/portable release once; older installed versions do not gain a button remotely.

## Updater implementation

`GitHubUpdates.cs` checks public `goatonastik/tommys-time-tracking-tables` releases, including previews before 1.0. Every release must increment numeric major/minor/patch; same-version preview.N changes are not an update channel. It selects `Tommys-Time-Tracking-Tables-win-x64.zip`, requires GitHub's SHA-256 digest, pins the download URL to this repository and bounds downloads. A body inactivity timeout resets on each received chunk.

`MainWindow.Update.cs` prepares an external copy of the installed runtime, confirms `helper-ready`, then uses a special save/close path. Remembered Discard does not discard work during update. A baseline slot and mandatory pre-update SQLite copy are saved before `saved-for-update` acknowledgement. These DB copies are separate from automatic backup rotation and appear in both backup browsers. Delete-all confirmation explicitly includes them.

`UpdateWorker.cs` runs from that external copy before ordinary App startup/mutex/DB initialization. It waits for the original PID plus start time, requires the save acknowledgement, holds the same data-folder mutex during download/replacement, and uses a separate job mutex. It verifies, stages, replaces and relaunches with the original data folder. A temporary HKCU RunOnce recovery entry is installed only for replacement and removed on completion/rollback. Registration failure aborts and restores the prior app rather than updating without recovery protection.

`UpdatePackage.cs` rejects unsafe Windows ZIP paths, duplicates, links, unlisted/invalid hashes and oversized packages. Manifest-owned files only are replaced; data and uninstaller files are preserved. Changed files are backed up before a durable journal; unchanged runtime files are skipped. Main binaries and manifest are replaced last. Failed replacement rolls back; restore attempts every file and reports incomplete recovery.

Per-installation recovery pointers redirect interrupted replacements to the old external helper. Missing/corrupt/foreign jobs do not block ordinary startup; unreadable journals for a validated matching job are routed to recovery. Ready is acknowledged only after MainWindow Loaded and successful state save. The restarted app can complete readiness itself after a slow startup, preventing stale pointers from bypassing future crash-recovery choices. Rollback requires reacquiring the data mutex; it cannot overwrite files under another live instance. Once the new app has accessed the DB, automatic binary rollback is refused to avoid schema incompatibility.

Job rewrites use flushed temporary files and atomic replacement. Unknown/null matching journals also enter recovery. If journal recovery is unreadable, an explicit default-No prompt can quarantine the matching recovery pointer without deleting data or recovery files. The app only launches through that escape after manifest hashes and executable/assembly versions verify; otherwise it opens the data folder and asks the user to reinstall. The escape UI itself still needs manual validation. Prepared failures reopen the unchanged app; Replacing/Installed or unreadable states do not automatically relaunch. A failed final Ready write or locked completed pointer does not block a known-completed startup.

Completed/abandoned job folders are eligible for cleanup after a day when target/data match and no helper holds the work mutex; incomplete replacement is retained. Pre-update DB copies remain until explicitly deleted. Protected or linked install/data paths can refuse automatic updates safely. Large or minimized/offscreen pop-outs, high-contrast, mixed DPI and clean Windows 11 behavior still need manual validation.

## Packaging and tests

`publish.ps1` now requires PowerShell 7, removes symbols from the generated publish folder, runs `write-update-manifest.ps1`, creates a root-level ZIP via ZipFile and emits its adjacent SHA-256 file. Generate the manifest after any future app-binary signing. `update-files.json` must be included byte-for-byte in installer and ZIP; the source Inno recipe already includes it. Per-user installed DisplayVersion is refreshed only when its InstallLocation matches the updated folder. Official portable and installer packages were rebuilt, tested and published for this release.

Current test/evidence entry points (ignored locally):

- `artifacts/updater-delivery-build.log` — latest full suite: **82 passed, 0 failed**, including export/color and updater checks. NuGet advisory-feed warnings mean this is not a successful vulnerability audit.
- `artifacts/updater-smoke/final-result.json` — isolated .7.0 to .7.1 process handoff, installed hashes, retained uninstaller/data, normal new-app close and removed recovery registration.
- `artifacts/updater-smoke/final-prepare-result.json` — repeated process handoff using the actual Prepare implementation and helper-ready acknowledgement: both parent and updated app closed normally, all 417 installed hashes verified, exact timer total/user asset preserved, recovery registrations cleared. Closing required the same runner permissions used to launch the process; the restricted runner could not control it.
- `artifacts/updater-smoke/github-download-result.json` — real public GitHub ZIP download and digest verification; this downloaded an older release without installing it.
- `artifacts/updater-claude*.log` and their referenced review folders — read-only reviews, findings checked against tests/source.
- Final read-only Claude review: `artifacts/claude-reviews/20261130-152417-508/review.md` reports no confirmed critical or medium correctness defects in the final recovery corrections. Previous confirmed recovery findings were fixed and regression-tested. The review is static analysis, not a certification.
- `artifacts/PENDING-PNG-TEXT-AUDIT-2026-11-30.md` and earlier pending reports — appearance/export history.

Tests use isolated folders. Fault subprocesses exit after every replacement step and then verify restoration; locked files, unsafe archives, stale/foreign/late-ready/locked-journal recovery, atomic job rewrites, null/unknown journals, backup retention and job cleanup are covered. Real binaries test recovery validation against hash tampering, missing files and version mismatch. The process smoke used a predownloaded local test ZIP; actual GitHub download was tested separately. Earlier hidden-parent runs needed termination; the last actual-Prepare run closed both processes normally. Actual save/close/backup acknowledgement and no-downtime resume were tested separately in WPF. The process fixtures predate the final journal/escape refinements, which have regression tests. Do not describe this as a full live GitHub release deployment or a safety certification.

Known limits: the recovery escape dialog branches and injected failure through the actual helper UI have not been manually exercised. Missing/unreadable job metadata is treated as stale rather than blocking ordinary startup; manual repair may be needed if temporary recovery files are removed during replacement. Recovery validation intentionally rejects even edited manifest-owned documentation. New files were exposed to Claude using the alternate Git index `artifacts/updater-review.index`; the review used an alternate index before publication was authorized. Source was committed with both histories preserved.

## Release verification

Final spreadsheet build: `artifacts/excel-release-build-verified.log`, 86 passed and 0 failed. Read-only Claude review `artifacts/claude-reviews/20261130-164006-130/review.md` found no confirmed arithmetic, data-loss or medium-severity defect in the final export corrections. Generated example `artifacts/Tommys-Time-Tracking-Tables-Export-Example.xlsx` verified 12 timers/24 rows/two months/four columns, round-trip widths and print settings. New test timestamps were subsequently set to local noon to avoid a UTC+12 calendar-boundary dependency noted in review.

Final portable and installer packaging passed. `artifacts/release-0.7.0-smoke-final.json` records exact packaged executable 0.7.0.0 launch/respond/normal close with exit 0, timer data/asset preservation and all 437 manifest hashes verified. Network-enabled NuGet direct/transitive advisory query reported no listed vulnerable packages (`artifacts/release-0.7.0-audit.json`). Clean Windows 11 installation/upgrade, native Excel rendering, recovery escape UI and signing remain unverified/paused as described above. GitHub source and release publication completed. Windows CI passed: https://github.com/goatonastik/tommys-time-tracking-tables/actions/runs/46539206140. All five uploaded asset sizes/digests match local output. A fresh public ZIP download through the actual updater also matched SHA-256 `901CAB98247F15EA08903FD0CBE75DACF8713ECDD2324B0D49D65BA92A03F169` (`artifacts/release-0.7.0-public-download.json`). Installer SHA-256 `51982013A3EB4A26BD47A96ADB111ADB5A716CC6DCA8DB944229B0339C3EF6B4`.

Verified local publication: `C:\Users\Laptop\OneDrive\Codex Releases\Tommy's Time Tracking Tables\0.7.0\`, including installer, portable ZIP, checksums, example workbook and the runnable `Portable` directory (437 manifest files verified). The source-root Start command now selects the newly published 0.7.0 folder. Signing remains paused and no installation over the user's normal app was performed.







