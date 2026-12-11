using ClosedXML.Excel;
using TimersApp.Core;
using TimersApp.Desktop;
using System.IO;

if(args.Length==5&&args[0]=="--prepare-updater-smoke")
{
    foreach(string path in args.Skip(1))if(!Path.GetFullPath(path).StartsWith(Path.GetFullPath("artifacts")+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new Exception("Smoke paths must stay in artifacts");
    string zip=Path.GetFullPath(args[4]);var release=new GitHubRelease("0.7.1","v0.7.1-preview",$"https://github.com/{GitHubUpdates.Repository}/releases/download/v0.7.1-preview/{GitHubUpdates.ZipName}",UpdatePackage.Hash(zip),new FileInfo(zip).Length);
    Console.WriteLine(UpdateWorker.Prepare(args[1],args[2],release,args[3]));return 0;
}

if(args.Length==1&&args[0]=="--download-updater-smoke")
{
    var release=GitHubUpdates.Check(new Version(0,0,0)).GetAwaiter().GetResult()??throw new Exception("No public Windows release to test");
    string folder=Path.GetFullPath("artifacts/updater-smoke");Directory.CreateDirectory(folder);string path=Path.Combine(folder,"github-download-"+Guid.NewGuid().ToString("N")+".zip");
    GitHubUpdates.Download(release,path,new Progress<string>(),CancellationToken.None).GetAwaiter().GetResult();
    string digest=UpdatePackage.Hash(path);if(!digest.Equals(release.Sha256,StringComparison.OrdinalIgnoreCase))throw new Exception("Live GitHub download failed checksum");
    File.WriteAllText(Path.Combine(folder,"github-download-result.json"),System.Text.Json.JsonSerializer.Serialize(new{release.Version,release.Tag,Bytes=new FileInfo(path).Length,SHA256=digest,Path=path}));
    Console.WriteLine("Public GitHub ZIP downloaded and SHA-256 verified: "+release.Version);return 0;
}

if(args.Length==1&&args[0]=="--check-github-updates")
{
    var available=GitHubUpdates.Check(typeof(MainWindow).Assembly.GetName().Version!).GetAwaiter().GetResult();
    Console.WriteLine(available is null?"Public GitHub release feed is reachable; no newer compatible version is published.":"Public GitHub update available: "+available.Version);return 0;
}

if(args.Length==2&&args[0]=="--crash-update-apply")
{
    var spec=System.Text.Json.JsonSerializer.Deserialize<string[]>(File.ReadAllText(args[1]))!;
    foreach(string path in spec.Take(3))if(!Path.GetFullPath(path).StartsWith(Path.GetFullPath("artifacts")+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new Exception("Fault test must stay inside artifacts");
    UpdatePackage.Apply(spec[0],spec[1],spec[2],afterReplace:count=>{if(count==int.Parse(spec[3]))Environment.Exit(77);});return 1;
}

if(args.Length==2&&args[0]=="--verify-updater-smoke")
{
    string data=Path.GetFullPath(args[1]);if(!data.StartsWith(Path.GetFullPath("artifacts")+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new Exception("Smoke data must stay in artifacts.");
    var saved=new WorkspaceStore(data).Load()??throw new Exception("Missing smoke workspace");
    var record=saved.Timers.Single();if(record.Name!="Retain this timer"||record.Segments.Sum(s=>s.ElapsedTicks)!=TimeSpan.FromMinutes(10).Ticks||File.ReadAllText(Path.Combine(data,"user-asset.txt"))!="preserve-me")throw new Exception("Updater lost timer data or assets");
    Console.WriteLine("Verified timer, exact elapsed time, and user asset after process update.");return 0;
}

var failures = new List<string>();
int passed = 0;
void Test(string name, Action action)
{
    try { action(); passed++; Console.WriteLine("PASS " + name); }
    catch (Exception ex) { failures.Add(name + ": " + ex.Message); Console.WriteLine("FAIL " + name + ": " + ex); }
}
void Equal<T>(T expected, T actual) { if (!EqualityComparer<T>.Default.Equals(expected, actual)) throw new Exception($"Expected {expected}, got {actual}"); }
var clock = new ManualClock(); var workspace = new Workspace(); var engine = new TimerEngine(workspace, clock);
var timer = engine.Add("Design", "First task"); var other = engine.Add("Review");
Test("Independent timers, stopped periods excluded", () =>
{
    engine.Start(timer); clock.Advance(60); engine.Start(other); clock.Advance(30); engine.Stop(timer); clock.Advance(300);
    Equal(90d, engine.Total(timer).TotalSeconds); Equal(330d, engine.Total(other).TotalSeconds);
    engine.Start(timer); clock.Advance(10); engine.Stop(timer); engine.Stop(other);
    Equal(100d, engine.Total(timer).TotalSeconds); Equal(2, timer.Segments.Count);
});
Test("Double start cannot create duplicate running segments", () => { engine.Start(timer); engine.Start(timer); Equal(1, timer.Segments.Count(s => s.End is null)); engine.Stop(timer); });
Test("Clock adjustment cannot inflate elapsed time", () =>
{
    engine.Reset(timer); engine.Start(timer); clock.Advance(20); clock.ShiftWallClock(3600); clock.Advance(10); engine.Stop(timer); Equal(30d, engine.Total(timer).TotalSeconds);
});
Test("Reset preserves old segments but clears displayed total", () => { int count = timer.Segments.Count; engine.Reset(timer); Equal(TimeSpan.Zero, engine.Total(timer)); Equal(count, timer.Segments.Count); });
Test("Renaming keeps historical name snapshot", () => { engine.Start(timer); engine.Rename(timer, "New name", "New description"); engine.Stop(timer); Equal("Design", timer.Segments.Last().Name); });
Test("Rounding boundaries and halfway upward", () =>
{
    Equal(TimeSpan.Zero, Duration.Round(TimeSpan.FromSeconds(449), 15));
    Equal(TimeSpan.FromMinutes(15), Duration.Round(TimeSpan.FromSeconds(450), 15));
    Equal(TimeSpan.FromMinutes(1), Duration.Round(TimeSpan.FromSeconds(30), 1));
    Equal(TimeSpan.FromHours(1), Duration.Round(TimeSpan.FromMinutes(30), 60));
});
Test("Recovery excludes downtime and creates separate resume segment", () =>
{
    engine.Start(timer); clock.Advance(42); engine.Checkpoint();
    var copy = WorkspaceStore.Copy(workspace); clock.Advance(600); var recovered = new TimerEngine(copy, clock); recovered.Recover(false, true);
    var restored = copy.Timers.Single(t => t.Id == timer.Id); Equal(42d, recovered.Total(restored).TotalSeconds); Equal(true, restored.IsRunning);
    clock.Advance(5); recovered.Stop(restored); Equal(47d, recovered.Total(restored).TotalSeconds);
});
Test("Recovery can explicitly include interruption", () =>
{
    var copy = WorkspaceStore.Copy(workspace); var recovered = new TimerEngine(copy, clock); recovered.Recover(true, false);
    Equal(647d, recovered.Total(copy.Timers.Single(t => t.Id == timer.Id)).TotalSeconds);
});
var reportWorkspace = new Workspace(); var reportTimer = new TimerRecord { Name = "Calendar test" }; reportWorkspace.Timers.Add(reportTimer);
reportTimer.Segments.Add(new Segment { RunId = reportTimer.RunId, Name = reportTimer.Name, Start = new DateTimeOffset(2024, 2, 29, 23, 50, 0, TimeSpan.Zero), End = new DateTimeOffset(2024, 3, 1, 0, 10, 0, TimeSpan.Zero), MeasuredThrough = new DateTimeOffset(2024, 3, 1, 0, 10, 0, TimeSpan.Zero), ElapsedTicks = TimeSpan.FromMinutes(20).Ticks });
Test("Leap day and month boundary split without losing duration", () =>
{
    var rows = Reports.Build(reportWorkspace, new(null, null), TimeZoneInfo.Utc); Equal(2, rows.Count); Equal(new DateOnly(2024, 2, 29), rows[0].Day); Equal(TimeSpan.FromMinutes(20).Ticks, rows.Sum(x => x.Ticks));
});
Test("Inclusive date range clips overlapping session", () =>
{
    var rows = Reports.Build(reportWorkspace, new(new DateOnly(2024, 3, 1), new DateOnly(2024, 3, 1)), TimeZoneInfo.Utc); Equal(1, rows.Count); Equal(TimeSpan.FromMinutes(10).Ticks, rows[0].Ticks); Equal(reportTimer.Segments[0].Start, rows[0].ActualStart);
});
Test("DST calendar day can contain 23 elapsed hours", () =>
{
    var w = new Workspace(); var t = new TimerRecord(); w.Timers.Add(t);
    t.Segments.Add(new Segment { Start = new DateTimeOffset(2024, 3, 10, 0, 0, 0, TimeSpan.FromHours(-5)), End = new DateTimeOffset(2024, 3, 11, 0, 0, 0, TimeSpan.FromHours(-4)), ElapsedTicks = TimeSpan.FromHours(23).Ticks });
    var rows = Reports.Build(w, new(null, null), TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time")); Equal(1, rows.Count); Equal(TimeSpan.FromHours(23).Ticks, rows[0].Ticks);
});
Test("Active snapshots retain blank stop time", () =>
{
    var w = new Workspace(); var t = new TimerRecord(); w.Timers.Add(t); t.Segments.Add(new Segment { Start = clock.GetUtcNow().AddMinutes(-1), MeasuredThrough = clock.GetUtcNow(), ElapsedTicks = TimeSpan.FromMinutes(1).Ticks });
    var rows = Reports.Build(w, new(null, null), TimeZoneInfo.Utc); Equal<DateTimeOffset?>(null, rows[0].ActualStop); Equal(0, Reports.Build(w, new(null, null, IncludeRunning: false), TimeZoneInfo.Utc).Count);
});
string artifacts = Path.GetFullPath("artifacts/tests"); Directory.CreateDirectory(artifacts);
Test("One-timer setting defaults off and hands running time to the next timer", () =>
{
    var time = new ManualClock(); var w = new Workspace(); var e = new TimerEngine(w, time);
    Equal(false, w.Settings.OnlyOneTimerAtATime);
    var first = e.Add("First"); var second = e.Add("Second");
    e.Start(first); time.Advance(10); e.Start(second); Equal(true, first.IsRunning); Equal(true, second.IsRunning);
    e.Stop(first); e.Stop(second); w.Settings.OnlyOneTimerAtATime = true;
    e.Start(first); time.Advance(15); time.ShiftWallClock(-3600); e.Start(second);
    Equal(false, first.IsRunning); Equal(true, second.IsRunning);
    Equal(first.Segments.Last().End, second.Segments.Last().Start);
    Equal(TimeSpan.FromSeconds(15).Ticks, first.Segments.Last().ElapsedTicks);
    Equal(true, first.Segments.Last().ClockAdjusted);
    Equal(25d, e.Total(first).TotalSeconds);
    time.Advance(8); e.Start(first); Equal(false, second.IsRunning); Equal(true, first.IsRunning);
    Equal(8d, e.Total(second).TotalSeconds);
    e.Start(first); Equal(3, first.Segments.Count);
});
Test("Enabling one-timer mode keeps the most recently started timer and persists", () =>
{
    var time = new ManualClock(); var w = new Workspace(); var e = new TimerEngine(w, time);
    var first = e.Add("First"); var second = e.Add("Second"); var third = e.Add("Third");
    e.Start(first); time.Advance(3); e.Start(second); time.Advance(3); time.ShiftWallClock(-3600); e.Start(third); time.Advance(4);
    Equal(true, third.Segments.Last().Start < first.Segments.Last().Start);
    Equal(true, third.Segments.Last().StartSequence > second.Segments.Last().StartSequence);
    w.Settings.OnlyOneTimerAtATime = true;
    var stopped = e.EnforceSingleRunning(); Equal(2, stopped.Count); Equal(true, stopped.Contains(first)); Equal(true, stopped.Contains(second));
    Equal(false, first.IsRunning); Equal(false, second.IsRunning); Equal(true, third.IsRunning);
    Equal(10d, e.Total(first).TotalSeconds); Equal(7d, e.Total(second).TotalSeconds);
    var store = new WorkspaceStore(Path.Combine(artifacts, "one-timer-" + Guid.NewGuid().ToString("N")));
    e.Checkpoint(); store.Save(w); var loaded = store.Load()!;
    Equal(true, loaded.Settings.OnlyOneTimerAtATime);
    Equal(third.Segments.Last().StartSequence, loaded.Timers[2].Segments.Last().StartSequence);
    loaded.Settings.OnlyOneTimerAtATime = false;
    var restarted = new TimerEngine(loaded, time); var fourth = restarted.Add("Fourth"); restarted.Start(fourth);
    Equal(true, fourth.Segments.Last().StartSequence > third.Segments.Last().StartSequence);
    restarted.Stop(fourth);
});
Test("One-timer mode resumes only the latest timer after sleep or recovery", () =>
{
    var time = new ManualClock(); var w = new Workspace(); var e = new TimerEngine(w, time);
    var first = e.Add("First"); var second = e.Add("Second");
    e.Start(first); time.Advance(5); time.ShiftWallClock(-3600); e.Start(second); time.Advance(5);
    first.AlertState.Active = true; first.AlertState.SnoozedUntil = time.GetUtcNow().AddMinutes(1);
    e.SuspendForSleep();
    w.Settings.OnlyOneTimerAtATime = true; time.Advance(100); e.ResumeFromSleep();
    Equal(false, first.IsRunning); Equal(true, second.IsRunning); Equal(1, first.Segments.Count); Equal(2, second.Segments.Count);
    Equal(false, first.AlertState.Active); Equal<DateTimeOffset?>(null, first.AlertState.SnoozedUntil);
    e.Stop(second); w.Settings.OnlyOneTimerAtATime = false;
    e.Start(first); time.Advance(2); time.ShiftWallClock(-3600); e.Start(second); time.Advance(3); e.Checkpoint();
    Equal(true, second.Segments.Last().Start < first.Segments.Last().Start);
    var copy = WorkspaceStore.Copy(w); copy.Settings.OnlyOneTimerAtATime = true;
    copy.Timers[0].AlertState.Active = true; copy.Timers[0].AlertState.SnoozedUntil = time.GetUtcNow().AddMinutes(1);
    time.Advance(100); var restored = new TimerEngine(copy, time); restored.Recover(false, true);
    var a = copy.Timers[0]; var b = copy.Timers[1];
    Equal(false, a.IsRunning); Equal(true, b.IsRunning);
    Equal(false, a.AlertState.Active); Equal<DateTimeOffset?>(null, a.AlertState.SnoozedUntil);
    Equal(2, a.Segments.Count); Equal(4, b.Segments.Count);
    Equal(a.Segments.Last().MeasuredThrough, a.Segments.Last().End!.Value);
});
Test("Concurrent sleep and crash recovery preserve the order of starts", () =>
{
    var time = new ManualClock(); var w = new Workspace(); var e = new TimerEngine(w, time);
    var a = e.Add("A"); var b = e.Add("B");
    e.Start(b); time.Advance(2); time.ShiftWallClock(-3600); e.Start(a);
    e.SuspendForSleep(); e.ResumeFromSleep();
    Equal(true, a.Segments.Last().StartSequence > b.Segments.Last().StartSequence);
    w.Settings.OnlyOneTimerAtATime = true; e.EnforceSingleRunning();
    Equal(true, a.IsRunning); Equal(false, b.IsRunning);

    var secondTime = new ManualClock(); var second = new Workspace(); var running = new TimerEngine(second, secondTime);
    var secondA = running.Add("A"); var secondB = running.Add("B");
    running.Start(secondB); secondTime.Advance(2); secondTime.ShiftWallClock(-3600); running.Start(secondA);
    running.Checkpoint(); var restoredWorkspace = WorkspaceStore.Copy(second);
    var restored = new TimerEngine(restoredWorkspace, secondTime); restored.Recover(false, true);
    restoredWorkspace.Settings.OnlyOneTimerAtATime = true; restored.EnforceSingleRunning();
    Equal(true, restoredWorkspace.Timers[0].IsRunning); Equal(false, restoredWorkspace.Timers[1].IsRunning);
});
Test("A malformed maximum start order cannot block starting a timer", () =>
{
    var time = new ManualClock(); var w = new Workspace(); var existing = new TimerRecord { Name = "Existing" };
    existing.Segments.Add(new Segment { Start = time.GetUtcNow(), End = time.GetUtcNow(), StartSequence = long.MaxValue });
    w.Timers.Add(existing); var e = new TimerEngine(w, time); var next = e.Add("Next");
    e.Start(next); Equal(true, next.Segments.Last().StartSequence > existing.Segments.Last().StartSequence);
});
Test("SQLite roundtrip, baseline isolation, and backup", () =>
{
    var store = new WorkspaceStore(Path.Combine(artifacts, "store-" + Guid.NewGuid().ToString("N"))); store.Save(workspace); var loaded = store.Load()!;
    Equal(workspace.Timers.Count, loaded.Timers.Count); var original = WorkspaceStore.Copy(loaded); loaded.Timers.Clear(); store.Save(loaded); Equal(0, store.Load()!.Timers.Count); store.Save(original); Equal(workspace.Timers.Count, store.Load()!.Timers.Count); store.Backup(); Equal(1, Directory.GetFiles(store.Folder, "backup-*.db").Length);
});
Test("Workbook contains one table and numeric exact durations", () =>
{
    var path=Path.Combine(artifacts,"calendar.xlsx");ExcelExport.Write(path,reportWorkspace,new(null,null));using var book=new XLWorkbook(path);var sheet=book.Worksheet("Recorded time");
    Equal(2,book.Worksheets.Count);Equal(TimeSpan.FromMinutes(20).Ticks,sheet.RowsUsed().Where(row=>row.Cell(2).DataType==XLDataType.Number).Sum(row=>(long)Math.Round(row.Cell(2).GetDouble()*TimeSpan.TicksPerMinute)));Equal("[hh]:mm:ss",sheet.Cell(4,1).Style.NumberFormat.Format);Equal(sheet.Column(3).Width*3,sheet.Column(4).Width);
});
Test("Elapsed units roll up hidden units and never introduce months", () =>
{
    var duration = TimeSpan.FromDays(366) + TimeSpan.FromHours(2) + TimeSpan.FromMinutes(3) + TimeSpan.FromSeconds(4.005);
    Equal("1y 1d 02h 03min 04s 005ms", Appearance.Format(duration, TimeUnits.Years | TimeUnits.Days | TimeUnits.Hours | TimeUnits.Minutes | TimeUnits.Seconds | TimeUnits.Milliseconds));
    Equal("61min 005ms", Appearance.Format(TimeSpan.FromMinutes(61) + TimeSpan.FromMilliseconds(5), TimeUnits.Minutes | TimeUnits.Milliseconds));
    Equal("25:00:00", Appearance.Format(TimeSpan.FromHours(25), TimeUnits.Hours | TimeUnits.Minutes | TimeUnits.Seconds));
});
Test("Style inheritance and pop-out overrides are independent", () =>
{
    var w = new Workspace(); var t = new TimerRecord(); var preset = w.Presets[1]; t.PresetId = preset.Id;
    Equal(preset.Style, Appearance.Resolve(w, t, false)); Equal(preset.Style, Appearance.Resolve(w, t, true));
    w.Settings.SeparatePopoutStyle = true; Equal(w.Settings.PopoutStyle, Appearance.Resolve(w, t, true));
    t.SeparatePopoutStyle = false; Equal(preset.Style, Appearance.Resolve(w, t, true));
    t.Style = new TimerStyle { TextColor = "Orange" }; Equal("Orange", Appearance.Resolve(w, t, false).TextColor);
    t.SeparatePopoutStyle = true; t.PopoutStyle = new TimerStyle { TextColor = "Pink" }; Equal("Pink", Appearance.Resolve(w, t, true).TextColor); Equal("Orange", Appearance.Resolve(w, t, false).TextColor);
});
Test("Styling, alert settings and window placement survive database save", () =>
{
    var w = new Workspace(); var t = new TimerRecord { Style = new TimerStyle { Digits = DigitStyle.SevenSegment }, SeparatePopoutStyle = true, PopoutStyle = TimerStyle.Minimal(), Width = 420, Height = 130, Alert = new AlertSettings { Enabled = true, Flash = true, SnoozeMinutes = 12 } }; t.Popout.Left = 123; t.Popout.Top = 87; w.Timers.Add(t);
    var store = new WorkspaceStore(Path.Combine(artifacts, "appearance-" + Guid.NewGuid().ToString("N"))); store.Save(w); var saved = store.Load()!.Timers[0];
    Equal(DigitStyle.SevenSegment, saved.Style!.Digits); Equal(false, saved.PopoutStyle!.ShowControls); Equal(123d, saved.Popout.Left); Equal(420d, saved.Width); Equal(12, saved.Alert.SnoozeMinutes);
    var copy = Appearance.Copy(saved.Style); copy.Background.Color = "Red"; Equal("#182338", saved.Style.Background.Color);
});
Test("Interval alerts fire once and consolidate missed intervals", () =>
{
    var a = new AlertSettings { Enabled = true, IntervalSeconds = 60 }; var s = new AlertState(); var now = DateTimeOffset.UtcNow;
    Equal(false, Alerts.Evaluate(a, s, TimeSpan.FromSeconds(59), now, true)); Equal(true, Alerts.Evaluate(a, s, TimeSpan.FromSeconds(60), now, true));
    Equal(false, Alerts.Evaluate(a, s, TimeSpan.FromSeconds(60), now, true)); Alerts.Dismiss(s);
    Equal(true, Alerts.Evaluate(a, s, TimeSpan.FromSeconds(600), now, true)); Equal(10L, s.LastInterval); Equal(false, Alerts.Evaluate(a, s, TimeSpan.FromSeconds(600), now, true));
    Alerts.Dismiss(s); Equal(false, Alerts.Evaluate(a, s, TimeSpan.FromSeconds(700), now, false));
});
Test("Snooze restores alert only at deadline and disabling silences it", () =>
{
    var a = new AlertSettings { Enabled = true, IntervalSeconds = 10 }; var s = new AlertState { Active = true, LastInterval = 1 }; var now = DateTimeOffset.UtcNow;
    Alerts.Snooze(s, now, 5); Equal(false, s.Active); Equal(false, Alerts.Evaluate(a, s, TimeSpan.FromMinutes(3), now.AddMinutes(4), true));
    Equal(true, Alerts.Evaluate(a, s, TimeSpan.FromMinutes(4), now.AddMinutes(5), true)); a.Enabled = false;
    Equal(false, Alerts.Evaluate(a, s, TimeSpan.FromMinutes(6), now.AddMinutes(6), true)); Equal(false, s.Active);
});
Test("A stopped timer does not reactivate an expired snoozed alert", () =>
{
    var a = new AlertSettings { Enabled = true, IntervalSeconds = 10 };
    var s = new AlertState { Active = true, LastInterval = 1 }; var now = DateTimeOffset.UtcNow;
    Alerts.Snooze(s, now, 5);
    Equal(false, Alerts.Evaluate(a, s, TimeSpan.FromSeconds(30), now.AddMinutes(6), false));
    Equal(false, s.Active); Equal<DateTimeOffset?>(null, s.SnoozedUntil);
});
Test("One-shot alerts do not rearm after dismiss", () =>
{
    var a = new AlertSettings { Enabled = true, Repeat = false, IntervalSeconds = 10 }; var s = new AlertState { LastInterval = 3 }; var now = DateTimeOffset.UtcNow;
    Equal(true, Alerts.Evaluate(a, s, TimeSpan.FromSeconds(40), now, true)); Alerts.Dismiss(s); Equal(false, Alerts.Evaluate(a, s, TimeSpan.FromSeconds(90), now, true));
});
UpdaterChecks.Run(Test, artifacts);ReliabilityChecks.Run(Test, artifacts);
FeedbackChecks.Run(Test, artifacts);
Feedback2Checks.Run(Test, artifacts);ExcelLayoutChecks.Run(Test, artifacts);WordExportChecks.Run(Test, artifacts);
Feedback3Checks.Run(Test, artifacts);
Feedback4Checks.Run(Test, artifacts);
Test("Render workspace with three independent timer cards", () =>
{
    Exception? error = null;
    var thread = new Thread(() =>
    {
        try
        {
            string folder = Path.Combine(artifacts, "render-" + Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("TIMERSAPP_DATA_DIR", folder);
            var data = new Workspace(); var e = new TimerEngine(data);
            foreach (var pair in new[] { ("Design exploration", "Sketching the next idea", 4120), ("Client review", "Notes and follow-up", 1860), ("Deep work", "One thing at a time", 905) })
            {
                var t = e.Add(pair.Item1, pair.Item2); t.Segments.Add(new Segment { RunId = t.RunId, Name = t.Name, Start = DateTimeOffset.Now.AddSeconds(-pair.Item3), End = DateTimeOffset.Now, ElapsedTicks = TimeSpan.FromSeconds(pair.Item3).Ticks });
            }
            new WorkspaceStore(folder).Save(data);
            var app = new App(); app.InitializeComponent();
            app.ShutdownMode=System.Windows.ShutdownMode.OnExplicitShutdown;
            string freshFolder=Path.Combine(artifacts,"first-session-"+Guid.NewGuid().ToString("N"));Environment.SetEnvironmentVariable("TIMERSAPP_DATA_DIR",freshFolder);
            var freshWindow=new MainWindow();var firstId=freshWindow.Engine.Workspace.Id;freshWindow.Engine.Workspace.Settings.ExitChoice=ExitChoice.Discard;freshWindow.Close();var freshStore=new WorkspaceStore(freshFolder);Equal(firstId,freshStore.Load()!.Id);
            var off=freshStore.Load()!;off.Settings.RestoreOnLaunch=false;freshStore.Save(off);for(int restart=0;restart<2;restart++){var scratch=new MainWindow();Equal(false,scratch.Engine.Workspace.Name=="default");scratch.Engine.Workspace.Settings.ExitChoice=ExitChoice.Discard;scratch.Close();}Equal(1,freshStore.SavedWorkspaces().Count);Equal(firstId,freshStore.Load()!.Id);
            var editedScratch=new MainWindow();editedScratch.Engine.Workspace.Settings.ShowStatusBar=true;editedScratch.AppearanceChanged(false);Equal(2,freshStore.SavedWorkspaces().Count);Equal(true,freshStore.Load()!.Settings.ShowStatusBar);editedScratch.Engine.Workspace.Settings.ExitChoice=ExitChoice.Save;editedScratch.Close();
            string transitionFolder=Path.Combine(artifacts,"session-switch-"+Guid.NewGuid().ToString("N"));Environment.SetEnvironmentVariable("TIMERSAPP_DATA_DIR",transitionFolder);var switchWindow=new MainWindow();var target=new Workspace{Name="Another workspace"};
            var transition=typeof(MainWindow).GetMethod("Transition",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!;Equal(true,(bool)transition.Invoke(switchWindow,new object[]{target,false})!);switchWindow.Engine.Add("Discard this edit");switchWindow.Engine.Workspace.Settings.ExitChoice=ExitChoice.Discard;switchWindow.Close();var switched=new WorkspaceStore(transitionFolder).Load()!;Equal(target.Id,switched.Id);Equal(0,switched.Timers.Count);
            Environment.SetEnvironmentVariable("TIMERSAPP_DATA_DIR",folder);
            var window = new MainWindow(); window.RefreshWorkspaceView();
            var preservingTimer=window.Engine.Add("Preservation check");window.Engine.Start(preservingTimer);typeof(MainWindow).GetMethod("PreserveBeforeRestore",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(window,null);var preserved=new WorkspaceStore(folder).Load("before-restore")!;Equal(false,preserved.Timers.Last().IsRunning);Equal(false,preserved.Timers.Last().Segments[0].Recovered);window.Engine.Stop(preservingTimer);window.Engine.Workspace.Timers.Remove(preservingTimer);
            var accessibleTimer = window.Engine.Workspace.Timers[0];
            var accessibleCard = new TimerCard(window, accessibleTimer, popout: true) { Width = 180, Height = 100 };
            var popoutHost = new System.Windows.Window { Content = accessibleCard };
            accessibleCard.SetPreview(TimerStyle.Minimal());
            Equal(true, accessibleCard.Focusable);
            var peer = System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(accessibleCard)!;
            Equal(System.Windows.Automation.Peers.AutomationControlType.Group, peer.GetAutomationControlType());
            Equal(true, peer.GetName().Contains("Design exploration"));
            window.Engine.Rename(accessibleTimer, "Accessible renamed timer", "");
            accessibleCard.Refresh(); Equal("Accessible renamed timer — T⁴", popoutHost.Title);
            Equal(true, peer.GetName().Contains("Accessible renamed timer"));
            window.Engine.Rename(accessibleTimer, "Design exploration", "Sketching the next idea");
            popoutHost.Content = null;
            var wideCard=new TimerCard(window,accessibleTimer,popout:true){Width=720,Height=160};
            wideCard.Measure(new System.Windows.Size(720,160));wideCard.Arrange(new System.Windows.Rect(0,0,720,160));wideCard.Refresh();wideCard.UpdateLayout();
            Equal(true,wideCard.HorizontalPresentation);Equal(true,wideCard.ControlsVisible);
            window.Engine.Workspace.Settings.PopoutScale=.75;window.Engine.Workspace.Settings.TimerScale=1.5;wideCard.Refresh();Equal(System.Windows.Media.Transform.Identity,wideCard.LayoutTransform);
            var initial=TimerSizing.InitialPopout(window.Engine.Workspace.Settings);Equal(292.5,initial.Width);
            window.Engine.Workspace.Settings.LinkPopoutScale=true;Equal(585d,TimerSizing.InitialPopout(window.Engine.Workspace.Settings).Width);
            window.Engine.Workspace.Settings.LinkPopoutScale=false;window.Engine.Workspace.Settings.TimerScale=1;window.Engine.Workspace.Settings.PopoutScale=1;
            var compactCard=new TimerCard(window,accessibleTimer,popout:true){Width=220,Height=90};compactCard.SetPreview(TimerStyle.Minimal());compactCard.Measure(new System.Windows.Size(220,90));compactCard.Arrange(new System.Windows.Rect(0,0,220,90));compactCard.Refresh();compactCard.UpdateLayout();Equal(false,compactCard.ControlsVisible);
            Feedback3Checks.Layout(window);
            Feedback2Checks.Layout(window,artifacts);Feedback4Checks.Layout(window,artifacts);
            LayoutStressChecks.Run(artifacts);
            var scaleControl=new ScaleInput{Value=1.1};int scaleEvents=0;scaleControl.ValueChanged+=(_,_)=>scaleEvents++;var plus=scaleControl.Children.OfType<System.Windows.Controls.Button>().Last();plus.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));Equal(1.25,scaleControl.Value);Equal(1,scaleEvents);
            var mainCard = new TimerCard(window, accessibleTimer);
            Equal(true, mainCard.ContextMenu.Items.OfType<System.Windows.Controls.MenuItem>().Any(item => Equals(item.Header, "Return to workspace")));
            var readout = new TimeReadout(); readout.Update("12:34:56", new TimerStyle { Digits = DigitStyle.SevenSegment });
            var digitPeer = System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(readout)!;
            Equal("12:34:56", digitPeer.GetName());
            readout.Update("12:34:57", new TimerStyle()); Equal("12:34:57", digitPeer.GetName());
            readout.Measure(new System.Windows.Size(double.PositiveInfinity,double.PositiveInfinity));readout.Arrange(new System.Windows.Rect(new System.Windows.Point(),readout.DesiredSize));Equal(true,readout.IsMeasureValid);readout.Update("12:34:58",new TimerStyle());Equal(true,readout.IsMeasureValid);
            var cachedClip=compactCard.Clip;compactCard.Refresh();Equal(true,ReferenceEquals(cachedClip,compactCard.Clip));
            var form = new FormDialog(null, "Accessible fields"); form.Label("Timer description"); var field = form.Text("");
            Equal("Timer description", ((System.Windows.Controls.TextBlock)System.Windows.Automation.AutomationProperties.GetLabeledBy(field)).Text);
            var content = (System.Windows.FrameworkElement)window.Content;
            content.Measure(new System.Windows.Size(1200, 740)); content.Arrange(new System.Windows.Rect(0, 0, 1200, 740)); content.UpdateLayout();
            var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(1200, 740, 96, 96, System.Windows.Media.PixelFormats.Pbgra32); bitmap.Render(content);
            var png = new System.Windows.Media.Imaging.PngBitmapEncoder(); png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
            using var output = File.Create(Path.Combine(artifacts, "workspace-preview.png")); png.Save(output);
            var gallery = new System.Windows.Controls.Grid { Width = 1000, Height = 620, Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(14, 21, 37)) };
            gallery.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition()); gallery.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition());
            gallery.RowDefinitions.Add(new System.Windows.Controls.RowDefinition()); gallery.RowDefinitions.Add(new System.Windows.Controls.RowDefinition());
            TimerCard AddCard(TimerStyle style, string name, int column, int row, double width, double height)
            {
                var card = new TimerCard(window, new TimerRecord { Name = name, Description = "Customizable and independently sized" }, preview: true) { Width = width, Height = height, Margin = new System.Windows.Thickness(18) };
                card.SetPreview(style); System.Windows.Controls.Grid.SetColumn(card, column); System.Windows.Controls.Grid.SetRow(card, row); gallery.Children.Add(card); return card;
            }
            AddCard(data.Presets[1].Style, "Seven-segment display", 0, 0, 460, 270);
            AddCard(new TimerStyle { FontFamily = "Georgia", TextColor = "#FFDFA6", AccentColor = "#FFDFA6", Background = new() { Color = "#322A25" } }, "Selectable fonts", 1, 0, 460, 270);
            var tiny = AddCard(TimerStyle.Minimal(), "Time-only pop-out", 0, 1, 300, 80);
            Equal(true, tiny.ContextMenu.Items.Count > 10);
            AddCard(new TimerStyle { Digits = DigitStyle.SevenSegment, Units = TimeUnits.Hours | TimeUnits.Minutes | TimeUnits.Seconds | TimeUnits.Milliseconds, TextColor = "#B9BCFF", AccentColor = "#B9BCFF", Background = new() { Color = "#24243D" } }, "Milliseconds", 1, 1, 460, 230);
            gallery.Measure(new System.Windows.Size(1000, 620)); gallery.Arrange(new System.Windows.Rect(0, 0, 1000, 620)); gallery.UpdateLayout();
            var galleryImage = new System.Windows.Media.Imaging.RenderTargetBitmap(1000, 620, 96, 96, System.Windows.Media.PixelFormats.Pbgra32); galleryImage.Render(gallery);
            var galleryPng = new System.Windows.Media.Imaging.PngBitmapEncoder(); galleryPng.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(galleryImage));
            string imagePath = Path.Combine(artifacts, "appearance-preview.png"); using (var imageFile = File.Create(imagePath)) galleryPng.Save(imageFile);
            var assets = new AssetLibrary(folder); string managed = assets.Import(imagePath, true);
            var editor=StyleEditor.Create(window,accessibleTimer,new TimerStyle(),"Style editor render");
            var editorContent=(System.Windows.FrameworkElement)editor.Dialog.Content;editorContent.Margin=new System.Windows.Thickness();editorContent.Width=1150;editorContent.Height=690;editorContent.Measure(new System.Windows.Size(1150,690));editorContent.Arrange(new System.Windows.Rect(0,0,1150,690));editorContent.UpdateLayout();
            var editorBitmap=new System.Windows.Media.Imaging.RenderTargetBitmap(1150,690,96,96,System.Windows.Media.PixelFormats.Pbgra32);editorBitmap.Render(editorContent);var editorPng=new System.Windows.Media.Imaging.PngBitmapEncoder();editorPng.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(editorBitmap));using(var editorFile=File.Create(Path.Combine(artifacts,"style-editor-preview.png")))editorPng.Save(editorFile);
            var exportPreset = new StylePreset { Name = "With image", Style = new TimerStyle { Background = new() { ImagePath = managed, CropX = .1, CropWidth = .8, Fit = ImageFit.Fill, AnchorX = .25 } } };
            string presetPath = Path.Combine(artifacts, "portable.t4style"); assets.ExportPreset(presetPath, exportPreset);
            var imported = assets.ImportPreset(presetPath); Equal("With image", imported.Name); Equal(true, File.Exists(imported.Style.Background.ImagePath)); Equal(.1, imported.Style.Background.CropX); Equal(false, imported.Id == exportPreset.Id);
            data.Timers[0].Style = imported.Style;
            string archivePath = Path.Combine(artifacts, "portable.t4backup"); WorkspaceArchive.Export(archivePath, data);
            var portable = WorkspaceArchive.Import(archivePath, Path.Combine(folder, "restored")); Equal(3, portable.Timers.Count); Equal(true, File.Exists(portable.Timers[0].Style!.Background.ImagePath)); Equal(.1, portable.Timers[0].Style!.Background.CropX);
            var bg = new ImageBackdrop { Width = 500, Height = 250 }; bg.Update(imported.Style.Background); bg.Measure(new System.Windows.Size(500, 250)); bg.Arrange(new System.Windows.Rect(0, 0, 500, 250)); Equal<string?>(null, bg.ImageError);
            window.Show();window.UpdateLayout();
            var settingDialog=window.CreateSettingsDialog();
            var settingColumns=(System.Windows.Controls.Grid)settingDialog.Fields.Children[0];
            var oneTimerCheck=settingColumns.Children.OfType<System.Windows.Controls.StackPanel>()
                .SelectMany(p=>p.Children.OfType<System.Windows.Controls.CheckBox>())
                .Single(c=>Equals(c.Content,"Only allow one timer to run at once"));
            Equal(false,oneTimerCheck.IsChecked);
            var uiFirst=window.Engine.Add("Settings first");var uiSecond=window.Engine.Add("Settings second");
            window.Engine.Start(uiFirst);window.Engine.Start(uiSecond);uiFirst.AlertState.Active=true;oneTimerCheck.IsChecked=true;
            Exception? applyError=null;
            settingDialog.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,new Action(()=>
            {
                try{var actions=((System.Windows.Controls.DockPanel)settingDialog.Content).Children.OfType<System.Windows.Controls.WrapPanel>().Single();
                    actions.Children.OfType<System.Windows.Controls.Button>().Single(b=>Equals(b.Content,"Apply"))
                        .RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));}
                catch(Exception ex){applyError=ex;settingDialog.Close();}
            }));
            Equal(true,settingDialog.ShowDialog()==true);if(applyError is not null)throw applyError;
            Equal(true,window.Engine.Workspace.Settings.OnlyOneTimerAtATime);
            Equal(false,uiFirst.IsRunning);Equal(true,uiSecond.IsRunning);Equal(false,uiFirst.AlertState.Active);
            uiSecond.AlertState.Active=true;uiSecond.AlertState.SnoozedUntil=DateTimeOffset.UtcNow.AddMinutes(5);
            window.Toggle(uiFirst);Equal(true,uiFirst.IsRunning);Equal(false,uiSecond.IsRunning);
            Equal(false,uiSecond.AlertState.Active);Equal<DateTimeOffset?>(null,uiSecond.AlertState.SnoozedUntil);
            window.Engine.Stop(uiFirst);window.Engine.Workspace.Timers.Remove(uiFirst);window.Engine.Workspace.Timers.Remove(uiSecond);
            window.Engine.Workspace.Settings.OnlyOneTimerAtATime=false;window.RefreshWorkspaceView();
            Feedback3Checks.Settings(window,artifacts);
            Test("Update close saves despite Discard and resumes without downtime",()=>UpdaterChecks.Windows(artifacts));AppearanceUpdateChecks.Run(window);Test("PDF captured timers, preview, scale and pagination",()=>PdfChecks.Run(window,artifacts));Feedback4Checks.Windows(window,artifacts);Feedback2Checks.LiveWindows(window);
        }
        catch (Exception ex) { error = ex; }
    });
    thread.SetApartmentState(ApartmentState.STA); thread.Start(); thread.Join();
    if (error is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error).Throw();
});
Console.WriteLine($"{passed} passed, {failures.Count} failed");
return failures.Count == 0 ? 0 : 1;

sealed class ManualClock : TimeProvider
{
    private DateTimeOffset utc = new(2025, 1, 1, 12, 0, 0, TimeSpan.Zero); private long timestamp;
    public override DateTimeOffset GetUtcNow() => utc;
    public override long GetTimestamp() => timestamp;
    public override long TimestampFrequency => TimeSpan.TicksPerSecond;
    public void Advance(int seconds) { utc = utc.AddSeconds(seconds); timestamp += TimeSpan.FromSeconds(seconds).Ticks; }
    public void ShiftWallClock(int seconds) => utc = utc.AddSeconds(seconds);
}


