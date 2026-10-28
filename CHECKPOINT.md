# Current checkpoint — notes4 stopping point / review follow-up remains

Updated 2026-10-27. User requested a stopping point, then asked to verify the interrupted run and resume to that stopping point. All six Notes4 feature areas have an implementation, but review follow-up and release verification remain. Do not publish or describe 0.5.0 as finished yet. Preserve notes4.txt and the user's data/installation.

Last verified completed steps:
- build.ps1 completed: 60 checks passed, 0 failed, zero warnings/errors. Log: artifacts/notes4-build.log. Tests include whole-card 65/64/50/25% proportional bounds, list descriptions, toolbar alignment/narrow wrap, joint pop-out time/play scale, native move-hook messages, settled moves outside drag, independent memory policies, Settings Apply, old-window close and pre-save flush.
- build-installer.ps1 completed successfully. Portable folder/ZIP under artifacts/release; DLL version 0.5.0.0. Candidate installer: artifacts/installer/Tommys-Time-Tracking-Tables-Setup-0.5.0.exe, 49,407,720 bytes. SHA256 DFBCD866F7EE81D9082DF4D9444568AD8A84D10410C5C7CA787FD8D28FF5A1C9; adjacent checksum verified against the file. Package log: artifacts/notes4-package.log. No final portable launch/close or install/uninstall smoke test yet.
- Claude read-only code reviews completed: artifacts/claude-reviews/20261027-193236-735/review.md and artifacts/claude-reviews/20261027-193922-192/review.md. Planning review: 20261027-191726-559. No Claude actions/editing enabled.
- First review's capture-outside-native-drag gap was addressed with settled bounds events, suppression for automatic correction, and shared event ordering. Non-fit pop-out font size, shared-memory wording, measured toolbar wrap and partial separator handling were addressed. Subsequent checks and package build passed.
- Renders inspected: artifacts/tests/notes4-main.png, notes4-popout-large.png, notes4-popout-wide.png, notes4-list-description.png, notes4-grid-25.png. Additional threshold/narrow renders in the same directory.

Next work, in order:
1. Investigate second review's medium hypothesis: PopoutSession.Suppress cancels pending Background capture and rebaselines observed bounds. A user resize crossing wide/tall or compact thresholds could be discarded when TimerCard updates native minimums. Add a meaningful threshold-crossing native-hook resize regression (e.g. 900x180 then 300x180, verify saved final normal bounds). If reproduced, flush pending user geometry before suppression and ensure genuine changes during suppression are retained. Recheck shared per-component ordering and suppression of automatic bounds corrections. Do not claim this finding is already fixed.
2. Replace exact live-window DIP equality assertions in Feedback4Checks with tolerances for fractional DPI. Keep pure policy assertions exact. Confirm saved first-open behavior in help/README: agreed plan intentionally initializes a previously empty memory from the first stable opening, so reopening retains that size even if the default slider later changes. No new user decision is required; document the agreed behavior.
3. Run relevant checks after any fix, get a narrow Claude read-only review, and rebuild the candidate package if source changes. Do not reuse this installer's hash after rebuilding. Complete isolated portable launch/respond/clean-close smoke; decide whether isolated install/uninstall is safe without touching an existing installation. Physical pointer/snap, mixed DPI/multi-monitor, physical audio and clean Windows11 remain manual limitations; host is Windows10 22H2. Injected native messages are not real pointer testing.
4. Only after review/validation: sync source to GitHub without force-push, verify Windows CI, publish v0.5.0-preview installer/checksum, verify uploaded digests and capture release proof. None of these GitHub mutations happened in this pass. Existing published release remains v0.4.0-preview. README/version updates are prepared for the unpublished candidate.

Implementation references: FEEDBACK4-IMPLEMENTATION-PLAN.md; TimerCardPresenter/TimerSizing for logical vs display scaling, TimerCard for readout/metadata/return actions, PopoutPlacementPolicy/PopoutSession for geometry, MainWindow toolbar/Settings/save paths. Cross-version compatibility work remains excluded. Whole list width shrinks below65% intentionally per the agreed Notes4 plan; hidden status/controls retain minimal style behavior with context-menu access. These two first-review suggestions were intentional non-changes.

Remote main was read as 768765d342a02e1372417d5bd46f8f10e58c1315 during this pass; fetch fresh before any later update. Local and remote histories differ; preserve both. No release/browser form was submitted. Test/review processes have completed. Changes are saved in a local checkpoint commit; use git log/status to identify it. Do not restart the implementation from scratch.

---
# Historical checkpoint — notes3 complete / 0.4.0 preview published

Updated 2026-10-27. All notes3 work and the user's zero-margin refinement are implemented, tested, reviewed and published. Await user feedback; no required work remains.

- Release: https://github.com/goatonastik/tommys-time-tracking-tables/releases/tag/v0.4.0-preview (ID 426141210, published prerelease). Tag points to remote source c80d25a525a6f87a06eb16fd43ecf9947d21b9b1. Local implementation commit 50949f052d4e588c87f48668a6bf1b312ae7a3f4; preserve both histories, never force-push.
- Installer: artifacts/installer/Tommys-Time-Tracking-Tables-Setup-0.4.0.exe, 49,404,920 bytes. SHA256 B20E921D6DF61F6334DA2AE72EC7DA06B02A01490A373E82B6B9A8704A918C49. GitHub uploaded digest matches local. Adjacent checksum uploaded. Proof: artifacts/installer/github-release-0.4.0.png. Portable folder/ZIP under artifacts/release.
- 59 local checks pass, zero warnings/errors (artifacts/notes3-build.log). GitHub Windows workflow 40610165937 completed successfully, including verification, packaging and artifacts. Final portable package version0.4.0.0 passed isolated launch/respond/clean-close in artifacts/notes3-portable-smoke-final/result.json.
- Three Claude read-only code reviews: 20261027-172607-204, 20261027-173126-794 and 20261027-173618-887. Confirmed findings were fixed/tested. Final narrow audit found no confirmed blocking/medium issues; its small startup-warning cleanup was applied and verified. Planning review 20261027-171424-679.
- Implemented compact measured timer layout, complete drawing bounds at small scales, zero default decorative padding/radius, content-fitted grid height, one horizontal action row, aligned toolbar, square size/layout buttons, size overlay, responsive two-column Settings, mint checkbox/slider controls and optional app-wide startup WAV/MP3 sound disabled by default.
- Saved workspace styles retain explicit padding; Settings > Use compact default timer style > Apply removes default timer/pop-out padding/radius while retaining fonts/colors/backgrounds and custom presets. Manual heights/individual sizes remain available. Startup global settings survive workspace Discard; launch preferences keep prior agreed session semantics.
- User-installed app PID29416 was running and remained untouched, as did normal data. No installer install/uninstall test this pass to avoid affecting that installation. All test app processes closed. Remaining manual QA: physical sound, pointer interaction, mixed DPI/multi-monitor, clean Windows11 and long-history responsiveness; host is Windows10 22H2.
- Full implementation and review details are at the top of PROGRESS.md. notes3.txt is preserved; FEEDBACK3-IMPLEMENTATION-PLAN.md retains the planning decisions. Do not continue changing source for optional review suggestions.
---
# Current checkpoint — notes2 complete / 0.3.0 preview published

Updated 2026-10-27. All requested notes2 work is implemented, tested, reviewed and published. Await user testing/feedback; do not keep changing source solely for optional review suggestions.

- Source: local implementation 29e7355, final title fix 1a975d1; remote final code 3f6aebcc55bbff0e208fa0832dbe9710133caa11. Local and remote histories differ; preserve both, no force-push.
- Published release: https://github.com/goatonastik/tommys-time-tracking-tables/releases/tag/v0.3.0-preview (ID 425601924, prerelease, not draft). Tag points to the final code commit. Installer and checksum uploaded; GitHub digest matches local.
- Installer: artifacts/installer/Tommys-Time-Tracking-Tables-Setup-0.3.0.exe. SHA256 509F137511D10B768065A0568714309660AF4A4DA15824B9CCF6B6B08AA207EC. Proof: artifacts/installer/github-release-0.3.0.png. Portable folder/ZIP in artifacts/release.
- 57 local checks pass, zero warnings/errors: artifacts/notes2-build.log. Final GitHub Windows workflow 40525668158 succeeded, including packaging. Earlier implementation workflow 40525157497 also succeeded.
- Three read-only Claude reviews in artifacts/claude-reviews: 20261027-072607-530, 20261027-073746-552 and 20261027-074902-694. Final audit found no confirmed blocking/medium issues. Its small title-clipping suggestion and post-narrowing height assertion were applied and verified with render/shown-window checks.
- Exact final installer passed isolated install, application/audio/license file hashes, bundled-runtime launch, clean shutdown, uninstall and saved-data retention. Logs: artifacts/installer-verified-0.3.0. No test installation or app process remains; normal user data was never touched.
- Completed UI/layout/sizing, daily rounded export, bundled WAV/MP3 audio, Windows sound catalog and icon changes are summarized at the top of PROGRESS.md. The user excluded cross-version compatibility work.
- Remaining manual QA: click-through (Windows blocks simulated pointer input), physical audible playback/device removal, mixed DPI/multi-monitor, clean Windows 11 and long-history UI performance. Actual machine is Windows 10 22H2. Shown WPF geometry tests passed; do not equate them with live mouse testing. Local MP3 decoding used an ignored public silence fixture and is not a CI dependency.

---
# Current checkpoint — notes2 planning / ready for Sol

Updated 2026-10-27. The user requested a plan for notes2.txt before switching from Astra to Sol. Planning is complete in FEEDBACK2-IMPLEMENTATION-PLAN.md; no application source, database, package or release has changed. notes2.txt remains untouched.

- Reviewed current header, timer card/grid, scale/pop-out lifecycle, settings persistence, report/export, audio and icon generator against every notes2 item.
- Structural direction: explicit grid/list/pop-out presentation modes; dimension-based sizing and readable minimums; initial-only pop-out sizing; simplified export selection/table; NAudio + managed NLayer MP3 playback; local Windows sound choices and built-in fallback.
- User explicitly excluded compatibility with other versions. Do not build cross-version migration/downgrade support. Preserve current data and take a backup before stored-data changes.
- Claude reviewed the source and proposed plan read-only. Completed review: artifacts/claude-reviews/20261027-041054-268/review.md. Confirmed refinements and intentional decisions are recorded at the end of the plan. First review attempt failed ECONNREFUSED; retry succeeded.
- User confirmed: round each timer's daily total. The plan retains segment/day detail and places rounded daily hours once on the first row of each timer/day group; other rounded cells are blank. No subtotal rows or tabs. Exact times and original timestamps remain; overnight portions are labeled with allocation dates. No planning questions remain.
- Baseline remains published v0.2.0-preview, prior 51 checks passed. No new implementation/tests run during this planning pass. Target next preview 0.3.0 after implementation and validation.
- Next: after the user switches to Sol, read AGENTS.md, notes2.txt and FEEDBACK2-IMPLEMENTATION-PLAN.md and follow the implementation order. Use Claude for read-only code review and isolated data for tests.

---
# Current checkpoint — notes1 feedback / 0.2.0 preview

Updated 2026-10-27. The notes1 implementation is complete in the working tree, with final read-only review and local installer smoke verification completed. Read AGENTS.md for the Claude read-only requirement and GitHub history rules. The original feedback and architectural plan are retained in notes1.txt and FEEDBACK-IMPLEMENTATION-PLAN.md.

## Implemented

- Named workspace SQLite catalog with transactional transitions, consistent pre-migration backup, stable IDs, recoverable deletions, import/replace choices, and full-catalog database recovery. Only the selected workspace runs. Save/discard/cancel and entry baselines are handled on switches; deliberately stopped segments and alert counters remain correct.
- Global automatic-backup policy: default 32, disable switch, delete-all action; distinct from autosave, portable exports and recovery slots. Preserve newer launch preferences during migration.
- Responsive grouped toolbar beside T4, named-workspace selector/actions, vector icons, editable scale percentages with 25% steps, independent/linkable pop-out scale, Saved overlay and optional compact status bar.
- Larger resize grip, shorter timer controls, width/height-aware pop-out arrangements, tighter readout bounds, stable digit measurement and reuse of clipping/background work. Improved multi-size icon plus generate-icon.ps1.
- Two-column responsive style editor, live preview, numeric font samples, top preset actions, dimension sliders, label visibility and validated custom layouts. H:M:S.MS produces hours:minutes:seconds.milliseconds.
- Workspace layout sliders and draft Reset defaults; suggestion Remove all and disable-new-name collection. Explicit preset and suggestion operations disclose immediate persistence.

## Verified

- Full build and 51 checks pass with zero warnings/errors (artifacts/feedback-build.log). Dependency advisories refreshed successfully using network access.
- Added migration/preference, transaction rollback, catalog recovery/deletion, backup policy, format and alert-state tests. WPF tests also cover fresh Discard identity, restore-off scratch sessions, scratch edits, post-switch baselines, stopped recovery slots, compact/wide pop-outs, scale linking, percentage stepping and layout reuse.
- Rendered workspace, appearance and style-editor images under artifacts/tests were inspected.
- Isolated native app launched and exposed controls through accessibility. Windows blocked simulated mouse input (GetCursorPos Access denied), so do not claim full live interaction, DPI/multi-monitor, real sleep/audio or long-history performance verification.
- An earlier 0.2.0 installer build passed isolated install/file hashes/bundled-runtime launch/uninstall/data retention. Rebuild and recheck the final installer after the last source fixes before distribution.

## Claude reviews (all read-only, tools disabled)

- artifacts/claude-reviews/20261027-021632-675/review.md: fixed restore-off collision, recovery identity, launch preference carry-over, deliberate classification, deleted snapshot selection.
- artifacts/claude-reviews/20261027-022508-574/review.md: fixed spent alert counter resets, raw running recovery slots, scratch handling, picker display/selection and font preservation. Kept intentional Discard-to-entry settings semantics. Disclosed immediate preset/suggestion actions.
- artifacts/claude-reviews/20261027-023444-006/review.md: no blocking/data-loss defects; fixed its two follow-ups (pre-recovery baseline classification and newer explicit migration preferences), with regression tests.
- Final narrow follow-up completed: artifacts/claude-reviews/20261027-024122-176/review.md. No new blocking or medium findings. Optional low-priority hardening is recorded in PROGRESS.md.

## Completed finalization

- All 51 local checks passed with zero warnings/errors. Final Claude follow-up found no blocking/medium findings; optional hardening and manual QA remain in PROGRESS.md.
- Final reviewed installer passed isolated install, file hashes, bundled-runtime launch, uninstall and data retention. SHA256: 71FFF426BD6A33BD67EC642896C74D307D042EEB440695CA612F76CAF887764C.
- Implementation committed locally as 601c26f. Source synced to GitHub commit 87b8f8486b9b9e2384da526f9d76aa156fcf9890 without force-pushing. GitHub Windows workflow 40483209578 completed successfully.
- Published https://github.com/goatonastik/tommys-time-tracking-tables/releases/tag/v0.2.0-preview (release ID 425266077). Installer and checksum uploaded; GitHub digest verified against local file. 0.1.0 remains available separately. Release proof: artifacts/installer/github-release-0.2.0.png.
- No required implementation/release steps remain for notes1. Await user testing/feedback. Actual pointer/dialog flows, high-DPI/multi-monitor, real sleep/audio and long-history performance remain manual QA; do not claim they passed. Source code should not be changed merely to clear optional review suggestions without a concrete need.
## Paths and constraints

- App/installer version is 0.2.0. Installer expected at artifacts/installer/Tommys-Time-Tracking-Tables-Setup-0.2.0.exe; checksum adjacent.
- Source at C:/TimersApp. sdk.ps1 selects .tools/dotnet/dotnet.exe; Inno Setup at .tools/inno/ISCC.exe.
- Actual test machine is Windows 10 22H2; Windows 11 target still needs clean-machine/live validation. Installer accepts both and remains unsigned. Close the app before installing/upgrading.
- Test installations use HKCU uninstall key {17AA17B2-C8E2-4A45-A338-C24D60DAED75}_is1. Guard against an existing user install before testing; only uninstall the exact verified test path. Never test with normal LocalAppData/TimersApp data.
- Local and remote histories remain distinct. The implementation commit is recorded above; a subsequent documentation-only commit records publication. Use the GitHub integration and leases for source synchronization; never force-push.
