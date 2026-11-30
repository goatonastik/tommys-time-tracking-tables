using System.IO;
using System.IO.Compression;
using System.Text.Json;
using TimersApp.Core;
using TimersApp.Desktop;

internal static class UpdaterChecks
{
    internal static void Run(Action<string,Action> test,string artifacts)
    {
        void Require(bool condition,string message){if(!condition)throw new Exception(message);}
        string NewFolder(){string path=Path.Combine(artifacts,"updater-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(path);return path;}
        void Manifest(string folder,string version)
        {
            var files=Directory.GetFiles(folder,"*",SearchOption.AllDirectories).Where(p=>Path.GetFileName(p)!=UpdatePackage.ManifestName&&!Path.GetFileName(p).StartsWith("unins")&&!p.EndsWith(".db"))
                .ToDictionary(p=>Path.GetRelativePath(folder,p).Replace('\\','/'),UpdatePackage.Hash);
            File.WriteAllText(Path.Combine(folder,UpdatePackage.ManifestName),JsonSerializer.Serialize(new ReleaseFiles(version,files)));
        }
        void Fixture(string folder,string version,bool newer)
        {
            Directory.CreateDirectory(folder);foreach(var file in new[]{"TimersApp.exe","TimersApp.dll","TimersApp.deps.json","TimersApp.runtimeconfig.json",newer?"new.dll":"obsolete.dll"})File.WriteAllText(Path.Combine(folder,file),version+":"+file);
            Manifest(folder,version);
        }
        test("GitHub updater selects newer Windows previews and requires GitHub digest",()=>
        {
            string Feed(string digest)=>JsonSerializer.Serialize(new[]{new{draft=false,prerelease=true,tag_name="v0.8.0-preview",assets=new[]{new{name=GitHubUpdates.ZipName,browser_download_url=$"https://github.com/{GitHubUpdates.Repository}/releases/download/v0.8.0-preview/{GitHubUpdates.ZipName}",size=100,digest}}}});
            Require(GitHubUpdates.Parse(Feed("sha256:"+new string('a',64)),new Version(0,7,0))?.Version=="0.8.0","New preview detected");
            Require(GitHubUpdates.Parse(Feed("sha256:"+new string('a',64)),new Version(1,0,0)) is null,"Stable app excludes previews");
            bool rejected=false;try{GitHubUpdates.Parse(Feed(""),new Version(0,7,0));}catch(InvalidDataException){rejected=true;}Require(rejected,"Missing digest rejected");
            Require(GitHubUpdates.TagVersion("../../8.0.0") is null,"Invalid release tag");
        });
        test("Updater validates checksum, root ZIP, traversal and managed-file hashes",()=>
        {
            string root=NewFolder(),source=Path.Combine(root,"source"),zip=Path.Combine(root,"release.zip");Fixture(source,"0.8.0",true);ZipFile.CreateFromDirectory(source,zip);
            var extracted=UpdatePackage.Extract(zip,Path.Combine(root,"good"),UpdatePackage.Hash(zip),"0.8.0");Require(extracted.Files.ContainsKey("TimersApp.exe"),"Root executable retained");
            bool badHash=false;try{UpdatePackage.Extract(zip,Path.Combine(root,"bad-hash"),new string('0',64),"0.8.0");}catch(InvalidDataException){badHash=true;}Require(badHash,"Hash mismatch rejected before extraction");
            string attack=Path.Combine(root,"attack.zip");using(var archive=ZipFile.Open(attack,ZipArchiveMode.Create)){using var output=new StreamWriter(archive.CreateEntry("../escape.txt").Open());output.Write("outside");}
            bool traversal=false;try{UpdatePackage.Extract(attack,Path.Combine(root,"bad-path"),UpdatePackage.Hash(attack),"0.8.0");}catch(InvalidDataException){traversal=true;}Require(traversal&&!File.Exists(Path.Combine(root,"escape.txt")),"Traversal rejected");
            foreach(string name in new[]{"../x","C:/x","runtimes/x:ads","CON.txt","dir./x","x\\y"}){bool bad=false;try{UpdatePackage.PathIn(root,name);}catch(InvalidDataException){bad=true;}Require(bad,"Unsafe Windows path accepted: "+name);}
        });
        test("Updater applies managed files, preserves personal/uninstaller files and restores rollback",()=>
        {
            string root=NewFolder(),old=Path.Combine(root,"install"),stage=Path.Combine(root,"stage"),work=Path.Combine(root,"work");Directory.CreateDirectory(work);Fixture(old,"0.7.0",false);Fixture(stage,"0.8.0",true);
            File.WriteAllText(Path.Combine(old,"unins000.dat"),"installer");File.WriteAllText(Path.Combine(old,"workspace.db"),"personal");
            var journal=UpdatePackage.Apply(old,stage,work);Require(journal.Phase=="Installed","Install phase");Require(File.ReadAllText(Path.Combine(old,"TimersApp.dll")).StartsWith("0.8.0"),"New application copied");Require(!File.Exists(Path.Combine(old,"obsolete.dll"))&&File.Exists(Path.Combine(old,"new.dll")),"Obsolete managed files removed");
            Require(File.ReadAllText(Path.Combine(old,"unins000.dat"))=="installer"&&File.ReadAllText(Path.Combine(old,"workspace.db"))=="personal","Non-managed data preserved");
            UpdatePackage.Restore(old,work,journal);Require(File.ReadAllText(Path.Combine(old,"TimersApp.dll")).StartsWith("0.7.0")&&File.Exists(Path.Combine(old,"obsolete.dll"))&&!File.Exists(Path.Combine(old,"new.dll")),"Rollback restored exact old files");
        });
        test("Locked application file rolls update back without losing prior files",()=>
        {
            string root=NewFolder(),old=Path.Combine(root,"install"),stage=Path.Combine(root,"stage"),work=Path.Combine(root,"work");Directory.CreateDirectory(work);Fixture(old,"0.7.0",false);Fixture(stage,"0.8.0",true);
            using var locked=new FileStream(Path.Combine(old,"TimersApp.dll"),FileMode.Open,FileAccess.Read,FileShare.Read);
            bool failed=false;try{UpdatePackage.Apply(old,stage,work);}catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){failed=true;}
            Require(failed,"Expected locked replacement failure");Require(File.ReadAllText(Path.Combine(old,"TimersApp.exe")).StartsWith("0.7.0"),"Earlier changed file rolled back");
            Require(JsonSerializer.Deserialize<UpdateJournal>(File.ReadAllText(Path.Combine(work,"journal.json")))?.Phase=="RolledBack","Rollback journal durable");
        });
        test("Update job refuses overlapping install, helper and data folders",()=>
        {
            string root=NewFolder(),work=Path.Combine(root,"work");Directory.CreateDirectory(work);string path=Path.Combine(work,"job.json");
            var release=new GitHubRelease("0.8.0","v0.8.0-preview","unused",new string('a',64),10);
            File.WriteAllText(path,JsonSerializer.Serialize(new UpdateJob(root,work,Path.Combine(root,"data"),0,0,release)));
            bool rejected=false;try{UpdateWorker.Load(path);}catch(InvalidDataException){rejected=true;}Require(rejected,"Overlapping app/data roots rejected");
        });
        test("Interrupted updater process restores original files after every replacement step",()=>
        {
            for(int step=1;step<=7;step++)
            {
                string root=NewFolder(),old=Path.Combine(root,"install"),stage=Path.Combine(root,"stage"),work=Path.Combine(root,"work");Directory.CreateDirectory(work);Fixture(old,"0.7.0",false);Fixture(stage,"0.8.0",true);
                string spec=Path.Combine(root,"fault.json");File.WriteAllText(spec,JsonSerializer.Serialize(new[]{old,stage,work,step.ToString()}));
                var start=new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!){UseShellExecute=false,CreateNoWindow=true};
                if(Path.GetFileNameWithoutExtension(Environment.ProcessPath).Equals("dotnet",StringComparison.OrdinalIgnoreCase))start.ArgumentList.Add(typeof(UpdaterChecks).Assembly.Location);
                start.ArgumentList.Add("--crash-update-apply");start.ArgumentList.Add(spec);
                using var process=System.Diagnostics.Process.Start(start)!;if(!process.WaitForExit(20000)){process.Kill();throw new Exception("Fault subprocess timed out");}Require(process.ExitCode==77,"Fault subprocess did not interrupt expected step");
                var journal=JsonSerializer.Deserialize<UpdateJournal>(File.ReadAllText(Path.Combine(work,"journal.json")))!;Require(journal.Phase=="Replacing","Interrupted journal retained");
                UpdatePackage.Restore(old,work,journal);Require(UpdatePackage.ReadManifest(old).Version=="0.7.0"&&File.ReadAllText(Path.Combine(old,"TimersApp.dll")).StartsWith("0.7.0")&&!File.Exists(Path.Combine(old,"new.dll")),"Interrupted transaction did not restore old install");
            }
        });
        test("Isolated updater process fixture preserves timers and a separate user asset",()=>
        {
            string data=NewFolder();var workspace=new Workspace{Name="Updater process test"};workspace.Settings.ExitChoice=ExitChoice.Save;
            var engine=new TimerEngine(workspace);var timer=engine.Add("Retain this timer","Updater smoke data only");
            timer.Segments.Add(new(){RunId=timer.RunId,Name=timer.Name,Description=timer.Description,Start=DateTimeOffset.Now.AddMinutes(-10),End=DateTimeOffset.Now,ElapsedTicks=TimeSpan.FromMinutes(10).Ticks});workspace.CleanShutdown=true;
            new WorkspaceStore(data).Save(workspace);File.WriteAllText(Path.Combine(data,"user-asset.txt"),"preserve-me");
            string smoke=Path.GetFullPath("artifacts/updater-smoke");Directory.CreateDirectory(smoke);File.WriteAllText(Path.Combine(smoke,"data-path.txt"),data);
            Require(new WorkspaceStore(data).Load()!.Timers.Single().Name=="Retain this timer","Fixture round trip");
        });
        test("Stale and foreign recovery pointers do not block startup; late readiness clears recovery",()=>
        {
            string root=NewFolder(),target=Path.Combine(root,"install"),data=Path.Combine(root,"data"),work=Path.Combine(root,"work");Directory.CreateDirectory(data);Directory.CreateDirectory(work);
            string pointer=UpdateWorker.PointerPath(target,data),path=Path.Combine(work,"job.json");
            File.WriteAllText(pointer,Path.Combine(root,"missing","job.json"));Require(UpdateWorker.PendingRecovery(target,data) is null,"Missing recovery job cannot block startup");
            using var parent=System.Diagnostics.Process.GetCurrentProcess();
            var job=new UpdateJob(target,work,data,parent.Id,parent.StartTime.ToUniversalTime().Ticks,new("0.8.0","v0.8.0-preview","unused",new string('a',64),10));
            File.WriteAllText(path,JsonSerializer.Serialize(job with {Target=Path.Combine(root,"foreign")}));File.WriteAllText(pointer,path);
            Require(UpdateWorker.PendingRecovery(target,data) is null&&File.Exists(pointer),"Foreign install pointer is ignored and preserved");
            File.WriteAllText(path,JsonSerializer.Serialize(job));UpdatePackage.SaveJournal(work,new(){Phase="Installed"});File.WriteAllText(Path.Combine(work,"ready"),"Ready");
            Require(UpdateWorker.PendingRecovery(target,data) is null&&!File.Exists(pointer),"Late-ready update starts normally");
            Require(JsonSerializer.Deserialize<UpdateJournal>(File.ReadAllText(Path.Combine(work,"journal.json")))!.Phase=="Ready","Late readiness finalized journal");
            UpdatePackage.SaveJournal(work,new(){Phase="Installed"});File.WriteAllText(pointer,path);
            using(var locked=new FileStream(Path.Combine(work,"journal.json"),FileMode.Open,FileAccess.Read,FileShare.Read))Require(UpdateWorker.PendingRecovery(target,data) is null&&!File.Exists(pointer),"Acknowledged startup must survive a failed final journal write");
            UpdatePackage.SaveJournal(work,new(){Phase="Ready"});File.WriteAllText(pointer,path);
            using(var locked=new FileStream(pointer,FileMode.Open,FileAccess.Read,FileShare.Read))Require(UpdateWorker.PendingRecovery(target,data) is null,"Finished update must start despite a locked pointer");
            File.Delete(Path.Combine(work,"ready"));UpdatePackage.SaveJournal(work,new(){Phase="Installed"});File.WriteAllText(pointer,path);
            UpdateWorker.CompleteRestart(job,path,new Version(0,8,0));Require(!File.Exists(pointer)&&File.Exists(Path.Combine(work,"ready")),"Restart app confirms readiness independently of helper timeout");
            UpdatePackage.SaveJournal(work,new(){Phase="Replacing"});File.WriteAllText(pointer,path);
            using(var locked=new FileStream(Path.Combine(work,"journal.json"),FileMode.Open,FileAccess.Read,FileShare.None))Require(UpdateWorker.PendingRecovery(target,data)==path,"Locked matching recovery journal must not allow normal database startup");
        });
        test("Pre-replacement failure restarts unchanged app while uncertain replacement never does",()=>
        {
            string root=NewFolder(),old=Path.Combine(root,"install"),stage=Path.Combine(root,"stage"),work=Path.Combine(root,"work");Directory.CreateDirectory(work);Fixture(old,"0.7.0",false);Fixture(stage,"0.8.0",true);
            string journal=Path.Combine(work,"journal.json"),job=Path.Combine(work,"job.json");UpdatePackage.SaveJournal(work,new());
            using(var locked=new FileStream(Path.Combine(old,"TimersApp.dll"),FileMode.Open,FileAccess.Read,FileShare.None))
            {
                bool failed=false;try{UpdatePackage.Apply(old,stage,work);}catch(IOException){failed=true;}
                Require(failed&&UpdatePackage.ReadManifest(old).Version=="0.7.0","Failure occurred before replacement");
                Require(UpdateWorker.CanRestartAfterFailure(false,true,journal,job,old),"Prepared failure must reopen unchanged app");
            }
            foreach(string phase in new[]{"Prepared","RolledBack","Replacing","Installed","Unknown"})
            {
                UpdatePackage.SaveJournal(work,new(){Phase=phase});
                Require(UpdateWorker.CanRestartAfterFailure(false,true,journal,job,old)==(phase is "Prepared" or "RolledBack"),"Wrong restart decision for "+phase);
                Require(!UpdateWorker.CanRestartAfterFailure(true,true,journal,job,old),"Unreadable recovery cannot restart");
            }
        });
        test("Recovery validates real app binaries and rejects tampering, version mismatch and missing files",()=>
        {
            string root=NewFolder(),source=Path.GetDirectoryName(typeof(MainWindow).Assembly.Location)!;
            foreach(string name in new[]{"TimersApp.exe","TimersApp.dll","TimersApp.deps.json","TimersApp.runtimeconfig.json"})File.Copy(Path.Combine(source,name),Path.Combine(root,name));
            string version=typeof(MainWindow).Assembly.GetName().Version!.ToString(3);Manifest(root,version);
            Require(UpdatePackage.InstalledFilesValid(root),"Real matching binaries must validate");
            Manifest(root,"99.0.0");Require(!UpdatePackage.InstalledFilesValid(root),"Manifest/binary version mismatch rejected");Manifest(root,version);
            File.AppendAllText(Path.Combine(root,"TimersApp.deps.json"),"tampered");Require(!UpdatePackage.InstalledFilesValid(root),"Content hash mismatch rejected");
            File.Copy(Path.Combine(source,"TimersApp.deps.json"),Path.Combine(root,"TimersApp.deps.json"),true);File.Delete(Path.Combine(root,"TimersApp.exe"));Require(!UpdatePackage.InstalledFilesValid(root),"Missing executable rejected");
        });
        test("Mandatory update backup survives automatic backup limit of one",()=>
        {
            string data=NewFolder();var store=new WorkspaceStore(data);store.Save(new Workspace());store.BackupForUpdate();store.Backup(new(){MaxBackups=1});
            Require(Directory.GetFiles(data,"preupdate-*.db").Length==1,"Automatic rotation removed mandatory update copy");Require(store.Backups().Count>=2,"Pre-update copy visible in backup browser");Require(WorkspaceStore.BackupFiles(data).Any(p=>Path.GetFileName(p).StartsWith("preupdate-")),"Startup recovery must offer pre-update copies");
        });
        test("Recovery job rewrite is atomic and abandoning corrupt recovery preserves data",()=>
        {
            string root=NewFolder(),target=Path.Combine(root,"install"),data=Path.Combine(root,"data"),work=Path.Combine(root,"work");Directory.CreateDirectory(data);Directory.CreateDirectory(work);using var parent=System.Diagnostics.Process.GetCurrentProcess();
            var job=new UpdateJob(target,work,data,parent.Id,parent.StartTime.ToUniversalTime().Ticks,new("0.8.0","v0.8.0-preview","unused",new string('a',64),10));string path=Path.Combine(work,"job.json");UpdateWorker.SaveJob(path,job);byte[] before=File.ReadAllBytes(path);
            using(var locked=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
            {bool refused=false;try{UpdateWorker.SaveJob(path,job with{ParentPid=999});}catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){refused=true;}Require(refused,"Locked job replacement must fail");}
            Require(File.ReadAllBytes(path).SequenceEqual(before)&&Directory.GetFiles(work,"job-*.tmp").Length==0,"Interrupted job write must preserve old JSON");
            string pointer=UpdateWorker.PointerPath(target,data);File.WriteAllText(pointer,path);File.WriteAllText(Path.Combine(work,"journal.json"),"corrupt journal");File.WriteAllText(Path.Combine(data,"keep.txt"),"saved data");
            Require(UpdateWorker.PendingRecovery(target,data)==path,"Corrupt matching journal must enter recovery");
            foreach(string invalid in new[]{"null","{\"Phase\":\"Unknown\"}"})
            {
                File.WriteAllText(Path.Combine(work,"journal.json"),invalid);
                Require(UpdateWorker.PendingRecovery(target,data)==path,"Null or unknown matching journal must enter recovery");
            }
            UpdateWorker.AbandonRecovery(job,path);Require(!File.Exists(pointer)&&Directory.GetFiles(data,"*.quarantined-*.txt").Length==1,"Explicit recovery escape quarantines pointer");
            Require(File.ReadAllText(Path.Combine(data,"keep.txt"))=="saved data"&&File.Exists(Path.Combine(work,"journal.json")),"Recovery escape must retain saved data and recovery files");
        });
        test("Completed and abandoned updater jobs are cleaned without deleting active recovery",()=>
        {
            string root=NewFolder(),updates=Path.Combine(root,"updates"),target=Path.Combine(root,"install"),data=Path.Combine(root,"data");Directory.CreateDirectory(updates);Directory.CreateDirectory(data);using var parent=System.Diagnostics.Process.GetCurrentProcess();
            var keep=new List<string>();
            foreach(string phase in new[]{"Ready","Prepared","Replacing"})
            {
                string work=Path.Combine(updates,Guid.NewGuid().ToString("N"));Directory.CreateDirectory(work);
                var job=new UpdateJob(target,work,data,parent.Id,parent.StartTime.ToUniversalTime().Ticks,new("0.8.0","v0.8.0-preview","unused",new string('a',64),10));File.WriteAllText(Path.Combine(work,"job.json"),JsonSerializer.Serialize(job));
                UpdatePackage.SaveJournal(work,new(){Phase=phase});File.SetLastWriteTimeUtc(Path.Combine(work,"journal.json"),DateTime.UtcNow.AddDays(-2));keep.Add(work);
            }
            UpdateWorker.CleanupCompleted(target,data,updates);Require(!Directory.Exists(keep[0])&&!Directory.Exists(keep[1])&&Directory.Exists(keep[2]),"Cleanup must retain unfinished replacement jobs");
        });
    }
    internal static void Windows(string artifacts)
    {
        string? previous=Environment.GetEnvironmentVariable("TIMERSAPP_DATA_DIR");string folder=Path.Combine(artifacts,"update-close-"+Guid.NewGuid().ToString("N"));Environment.SetEnvironmentVariable("TIMERSAPP_DATA_DIR",folder);
        var restartProperty=typeof(App).GetProperty("RestartAfterUpdate",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic)!;bool before=(bool)restartProperty.GetValue(null)!;
        try
        {
            var window=new MainWindow();window.Engine.Workspace.Settings.ExitChoice=ExitChoice.Discard;window.Engine.Workspace.Settings.RestoreOnLaunch=false;
            var timer=window.Engine.Add("Keep this unsaved timer");window.Engine.Start(timer);
            string work=Path.Combine(artifacts,"close-job-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(work);string jobPath=Path.Combine(work,"job.json");
            using var parent=System.Diagnostics.Process.GetCurrentProcess();
            File.WriteAllText(jobPath,JsonSerializer.Serialize(new UpdateJob(Path.Combine(artifacts,"close-target-"+Guid.NewGuid().ToString("N")),work,folder,parent.Id,parent.StartTime.ToUniversalTime().Ticks,new("0.8.0","v0.8.0-preview","unused",new string('a',64),10))));
            typeof(MainWindow).GetField("updateJobForClose",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!.SetValue(window,jobPath);
            typeof(MainWindow).GetField("updateExitRequested",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!.SetValue(window,true);window.Close();
            if(!File.Exists(Path.Combine(work,"saved-for-update"))||Directory.GetFiles(folder,"preupdate-*.db").Length==0)throw new Exception("Update did not acknowledge the save and mandatory backup");
            var store=new WorkspaceStore(folder);var saved=store.Load()??throw new Exception("Update did not save");if(saved.Timers.Count!=1)throw new Exception("Update used remembered Discard");
            var segment=saved.Timers[0].Segments.Last();segment.ElapsedTicks=TimeSpan.FromMinutes(10).Ticks;segment.MeasuredThrough=DateTimeOffset.Now.AddHours(-5);store.Save(saved);
            restartProperty.SetValue(null,true);var resumed=new MainWindow();resumed.Show();resumed.UpdateLayout();
            if(!resumed.Engine.Workspace.Timers[0].IsRunning||Math.Abs(resumed.Engine.Total(resumed.Engine.Workspace.Timers[0]).TotalMinutes-10)>1)throw new Exception("Update restart failed to resume without downtime");
            typeof(MainWindow).GetField("updateExitRequested",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!.SetValue(resumed,true);resumed.Close();
        }
        finally{restartProperty.SetValue(null,before);Environment.SetEnvironmentVariable("TIMERSAPP_DATA_DIR",previous);}
    }
}
