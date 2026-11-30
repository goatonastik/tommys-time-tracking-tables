using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;

namespace TimersApp.Desktop;

internal sealed record UpdateJob(string Target,string Work,string Data,int ParentPid,long ParentStarted,GitHubRelease Release);
internal static class UpdateWorker
{
    internal static bool CanRestartAfterFailure(bool unreadable,bool replacing,string journalPath,string jobPath,string target)
    {
        if(unreadable)return false;
        if(!replacing)return true;
        try
        {
            if(File.Exists(journalPath))return JsonSerializer.Deserialize<UpdateJournal>(File.ReadAllText(journalPath))?.Phase is "Prepared" or "RolledBack";
            return File.Exists(jobPath)&&UpdatePackage.InstalledFilesValid(target);
        }
        catch{return false;}
    }
    internal static bool JobIsRunning(UpdateJob job)
    {
        using var mutex=new Mutex(false,App.InstanceName(job.Work)+".Updater");bool owned;try{owned=mutex.WaitOne(0);}catch(AbandonedMutexException){owned=true;}if(owned)mutex.ReleaseMutex();return !owned;
    }
    internal static void SaveJob(string path,UpdateJob job)
    {
        if(!Path.GetFullPath(path).Equals(UpdatePackage.PathIn(job.Work,"job.json"),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Invalid job destination.");
        string temporary=UpdatePackage.PathIn(job.Work,"job-"+Guid.NewGuid().ToString("N")+".tmp");
        try{using(var output=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write)){JsonSerializer.Serialize(output,job);output.Flush(true);}File.Move(temporary,path,true);}
        finally{if(File.Exists(temporary))File.Delete(temporary);}
    }
    internal static void AbandonRecovery(UpdateJob job,string jobPath)
    {
        string pointer=PointerPath(job.Target,job.Data);
        if(File.Exists(pointer)&&File.ReadAllText(pointer)==jobPath)File.Move(pointer,UpdatePackage.PathIn(job.Data,Path.GetFileName(pointer)+".quarantined-"+Guid.NewGuid().ToString("N")+".txt"));
        ClearRecoveryRegistration(job);
    }
    internal static bool OfferRecoveryEscape(Window? owner,UpdateJob job,string jobPath,string reason)
    {
        string message="The update recovery files could not be read. Saved timers and pre-update backups have been preserved.\n\n"+reason+"\n\nChoose Yes to stop automatic recovery. If the current app files verify, you can open them normally; otherwise the saved-data folder will open so you can reinstall the app and recover your timers. Recovery files are kept. Choose No to try recovery again later.";
        var answer=owner is null?MessageBox.Show(message,"Update recovery needs attention",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No):MessageBox.Show(owner,message,"Update recovery needs attention",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No);
        if(answer!=MessageBoxResult.Yes)return false;
        try
        {
            AbandonRecovery(job,jobPath);if(UpdatePackage.InstalledFilesValid(job.Target))return true;
            Process.Start(new ProcessStartInfo(job.Data){UseShellExecute=true});
            MessageBox.Show("The app files need repair. Reinstall the app before using it again. Your saved timers and backups remain in the folder that opened.","Reinstall app files");return false;
        }
        catch(Exception ex){MessageBox.Show("Automatic recovery could not be disabled. Saved data is intact. "+ex.Message,"Recovery files unavailable");return false;}
    }
    internal static string PointerPath(string target,string data)=>UpdatePackage.PathIn(data,"update-recovery-"+App.InstanceName(target).Split('.').Last()+".json");
    internal static string? PendingRecovery(string target,string data)
    {
        string? validatedJob=null;
        try
        {
            string pointer=PointerPath(target,data);if(!File.Exists(pointer)||new FileInfo(pointer).Length>16000)return null;
            string path=File.ReadAllText(pointer);var job=Load(path);
            if(!job.Target.Equals(Path.GetFullPath(target).TrimEnd(Path.DirectorySeparatorChar),StringComparison.OrdinalIgnoreCase)||!job.Data.Equals(Path.GetFullPath(data).TrimEnd(Path.DirectorySeparatorChar),StringComparison.OrdinalIgnoreCase))return null;
            validatedJob=path;
            string journalPath=UpdatePackage.PathIn(job.Work,"journal.json");
            if(!File.Exists(journalPath)){try{File.Delete(pointer);}catch{}ClearRecoveryRegistration(job);return null;}
            var journal=JsonSerializer.Deserialize<UpdateJournal>(File.ReadAllText(journalPath));
            if(journal?.Phase=="Installed"&&File.Exists(UpdatePackage.PathIn(job.Work,"ready"))){journal.Phase="Ready";try{UpdatePackage.SaveJournal(job.Work,journal);}catch{}}
            if(journal?.Phase is "Replacing" or "Installed")return path;
            if(journal?.Phase is not ("Ready" or "RolledBack" or "Prepared"))return path;
            try{File.Delete(pointer);}catch{}ClearRecoveryRegistration(job);return null;
        }
        catch{ return validatedJob; /* Unreadable matching journals must go through the external recovery helper; stale/foreign jobs are ignored. */ }
    }
    internal static void CompleteRestart(UpdateJob job,string jobPath,Version runningVersion)
    {
        string journalPath=UpdatePackage.PathIn(job.Work,"journal.json");
        if(File.Exists(journalPath))
        {
            var journal=JsonSerializer.Deserialize<UpdateJournal>(File.ReadAllText(journalPath))??throw new InvalidDataException("Unreadable update journal.");
            if(journal.Phase=="Replacing")throw new InvalidOperationException("Application replacement has not finished.");
            if(journal.Phase=="Installed")
            {
                if(runningVersion.ToString(3)!=job.Release.Version)throw new InvalidDataException("The launched application version does not match the update.");
                journal.Phase="Ready";UpdatePackage.SaveJournal(job.Work,journal);
            }
        }
        try
        {
            using var installed=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\{17AA17B2-C8E2-4A45-A338-C24D60DAED75}_is1",true);
            if(installed?.GetValue("InstallLocation") is string location&&Path.GetFullPath(location).TrimEnd(Path.DirectorySeparatorChar).Equals(job.Target,StringComparison.OrdinalIgnoreCase))installed.SetValue("DisplayVersion",runningVersion.ToString(3));
        }catch{ /* A portable installation or registry policy must not block an otherwise healthy app. */ }
        File.WriteAllText(UpdatePackage.PathIn(job.Work,"ready"),"Ready");
        string pointer=PointerPath(job.Target,job.Data);try{if(File.Exists(pointer)&&File.ReadAllText(pointer)==jobPath)File.Delete(pointer);}catch{}
        ClearRecoveryRegistration(job);
    }
    internal static void CleanupCompleted(string target,string data,string? baseFolder=null)
    {
        string root=Path.GetFullPath(baseFolder??Path.Combine(Path.GetTempPath(),"T4Updates"));if(!Directory.Exists(root))return;
        foreach(string folder in Directory.GetDirectories(root))
        {
            try
            {
                string name=Path.GetFileName(folder);if(!Guid.TryParseExact(name,"N",out _))continue;
                string safe=UpdatePackage.PathIn(root,name);var job=Load(UpdatePackage.PathIn(safe,"job.json"));
                if(!job.Work.Equals(safe,StringComparison.OrdinalIgnoreCase)||!job.Target.Equals(Path.GetFullPath(target).TrimEnd(Path.DirectorySeparatorChar),StringComparison.OrdinalIgnoreCase)||!job.Data.Equals(Path.GetFullPath(data).TrimEnd(Path.DirectorySeparatorChar),StringComparison.OrdinalIgnoreCase))continue;
                string journal=UpdatePackage.PathIn(safe,"journal.json");bool hasJournal=File.Exists(journal);
                if(DateTime.UtcNow-File.GetLastWriteTimeUtc(hasJournal?journal:UpdatePackage.PathIn(safe,"job.json"))<TimeSpan.FromDays(1))continue;
                if(hasJournal&&JsonSerializer.Deserialize<UpdateJournal>(File.ReadAllText(journal))?.Phase is not ("Ready" or "RolledBack" or "Prepared"))continue;
                using var guard=new Mutex(false,App.InstanceName(safe)+".Updater");bool owned;try{owned=guard.WaitOne(0);}catch(AbandonedMutexException){owned=true;}if(!owned)continue;
                try
                {
                var files=new List<string>();var directories=new List<string>();var pending=new Stack<string>();pending.Push(safe);
                while(pending.TryPop(out var directory))
                {
                    foreach(string entry in Directory.GetFileSystemEntries(directory))
                    {
                        string checkedPath=UpdatePackage.PathIn(safe,Path.GetRelativePath(safe,entry).Replace('\\','/'));
                        if(Directory.Exists(checkedPath)){directories.Add(checkedPath);pending.Push(checkedPath);}else files.Add(checkedPath);
                    }
                }
                // Metadata is deleted last, so locked files can be retried on the next check.
                foreach(string file in files.OrderBy(p=>Path.GetFileName(p) is "job.json" or "journal.json"?1:0))File.Delete(file);
                foreach(string directory in directories.OrderByDescending(p=>p.Length))Directory.Delete(directory);
                Directory.Delete(safe);
                }
                finally{guard.ReleaseMutex();}
            }catch{ /* Retain unfinished/locked recovery folders for a later attempt. */ }
        }
    }
    internal static void ClearRecoveryRegistration(UpdateJob job)
    {
        try{using var key=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\RunOnce",true);key?.DeleteValue("T4Update-"+App.InstanceName(job.Work).Split('.').Last(),false);}catch{}
    }
    private static void RegisterRecovery(UpdateJob job,string jobPath)
    {
        string command=RecoveryCommand(job,jobPath);
        using var key=Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\RunOnce");key.SetValue("T4Update-"+App.InstanceName(job.Work).Split('.').Last(),command,Microsoft.Win32.RegistryValueKind.String);
    }
    private static string RecoveryCommand(UpdateJob job,string jobPath)
    {
        string command="\""+UpdatePackage.PathIn(UpdatePackage.PathIn(job.Work,"helper"),"TimersApp.exe")+"\" --apply-update \""+jobPath+"\"";
        if(command.Length>260)throw new InvalidOperationException("The updater recovery path is too long. Use a shorter Windows temporary folder.");return command;
    }
    internal static UpdateJob Load(string path)
    {
        var job=JsonSerializer.Deserialize<UpdateJob>(File.ReadAllText(path))??throw new InvalidDataException("Missing update job.");
        string work=Path.GetFullPath(job.Work).TrimEnd(Path.DirectorySeparatorChar),target=Path.GetFullPath(job.Target).TrimEnd(Path.DirectorySeparatorChar),data=Path.GetFullPath(job.Data).TrimEnd(Path.DirectorySeparatorChar);
        if(!Path.GetFullPath(path).Equals(Path.Combine(work,"job.json"),StringComparison.OrdinalIgnoreCase)||target.Length<4||work.Length<4||data.Length<4)throw new InvalidDataException("Invalid update job paths.");
        bool Overlap(string a,string b)=>a.Equals(b,StringComparison.OrdinalIgnoreCase)||a.StartsWith(b+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)||b.StartsWith(a+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
        if(Overlap(target,work)||Overlap(target,data)||Overlap(work,data))throw new InvalidDataException("App files, updater and saved data must use separate folders.");
        if(job.ParentPid<1||job.ParentStarted<=0)throw new InvalidDataException("Invalid parent process identity.");
        _=UpdatePackage.PathIn(target,"TimersApp.exe");_=UpdatePackage.PathIn(work,"job.json");return job with {Target=target,Work=work,Data=data};
    }
    internal static string Prepare(string target,string data,GitHubRelease release,string? workFolder=null)
    {
        var manifest=UpdatePackage.ReadManifest(target);
        string work=workFolder??Path.Combine(Path.GetTempPath(),"T4Updates",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(work);
        using var parent=Process.GetCurrentProcess();
        var job=new UpdateJob(Path.GetFullPath(target),Path.GetFullPath(work),Path.GetFullPath(data),parent.Id,parent.StartTime.ToUniversalTime().Ticks,release);
        string path=Path.Combine(work,"job.json");SaveJob(path,job);_=Load(path);_=RecoveryCommand(job,path);
        UpdatePackage.SaveJournal(work,new UpdateJournal());
        string probe=UpdatePackage.PathIn(target,".update-probe-"+Guid.NewGuid().ToString("N"));using(File.Create(probe)){}File.Delete(probe);
        string helper=UpdatePackage.PathIn(work,"helper");Directory.CreateDirectory(helper);
        foreach(string name in manifest.Files.Keys.Append(UpdatePackage.ManifestName))
        {
            string source=UpdatePackage.PathIn(target,name),copy=UpdatePackage.PathIn(helper,name);
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);File.Copy(source,copy,false);
            if(name!=UpdatePackage.ManifestName&&!UpdatePackage.Hash(copy).Equals(manifest.Files[name],StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Installed app files changed or are missing. Reinstall the app before updating.");
        }
        return path;
    }
    internal static Process StartHelper(string path)
    {
        var job=Load(path);string exe=UpdatePackage.PathIn(UpdatePackage.PathIn(job.Work,"helper"),"TimersApp.exe");
        var start=new ProcessStartInfo(exe){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(exe)!};start.ArgumentList.Add("--apply-update");start.ArgumentList.Add(path);
        return Process.Start(start)??throw new IOException("Could not start the updater.");
    }
    internal static Process Restart(UpdateJob job,string path)
    {
        File.Delete(UpdatePackage.PathIn(job.Work,"database-opened"));File.Delete(UpdatePackage.PathIn(job.Work,"ready"));
        var start=new ProcessStartInfo(UpdatePackage.PathIn(job.Target,"TimersApp.exe")){UseShellExecute=false,WorkingDirectory=job.Target};
        start.ArgumentList.Add("--update-restart");start.ArgumentList.Add(path);start.Environment["TIMERSAPP_DATA_DIR"]=job.Data;
        return Process.Start(start)??throw new IOException("Could not restart the app.");
    }
    internal static Window CreateWindow(string jobPath)
    {
        var job=Load(jobPath);
        var workMutex=new Mutex(false,App.InstanceName(job.Work)+".Updater");bool workOwned;
        try{workOwned=workMutex.WaitOne(0);}catch(AbandonedMutexException){workOwned=true;}
        if(!workOwned){workMutex.Dispose();throw new InvalidOperationException("This update is already running.");}
        var dataMutex=new Mutex(false,App.InstanceName(job.Data));bool dataOwned=false,instanceBusy=false;
        void LockData(){if(dataOwned)return;try{dataOwned=dataMutex.WaitOne(0);}catch(AbandonedMutexException){dataOwned=true;}if(!dataOwned){instanceBusy=true;throw new InvalidOperationException("The app was opened again. Close it before updating.");}}
        void UnlockData(){if(dataOwned){dataMutex.ReleaseMutex();dataOwned=false;}}
        Process Launch(){UnlockData();return Restart(job,jobPath);}
        Process LaunchNormal(){UnlockData();var start=new ProcessStartInfo(UpdatePackage.PathIn(job.Target,"TimersApp.exe")){UseShellExecute=false,WorkingDirectory=job.Target};start.Environment["TIMERSAPP_DATA_DIR"]=job.Data;return Process.Start(start)??throw new IOException("Could not open the verified app.");}
        string pointer=PointerPath(job.Target,job.Data);
        string journalPath=UpdatePackage.PathIn(job.Work,"journal.json");
        void ClearPointer(){try{if(File.Exists(pointer)&&File.ReadAllText(pointer)==jobPath)File.Delete(pointer);}catch{}ClearRecoveryRegistration(job);}
        void RecoveryPointer(){string temp=UpdatePackage.PathIn(job.Data,"update-recovery-"+Guid.NewGuid().ToString("N")+".tmp");try{File.WriteAllText(temp,jobPath);using(var flush=new FileStream(temp,FileMode.Open,FileAccess.ReadWrite,FileShare.Read)){flush.Flush(true);}File.Move(temp,pointer,true);RegisterRecovery(job,jobPath);}finally{if(File.Exists(temp))File.Delete(temp);}}
        var dialog=new FormDialog(null,"Updating Tommy’s Time Tracking Tables",580);
        var status=new TextBlock{Text="Waiting for the app to save and close…",TextWrapping=TextWrapping.Wrap};dialog.Fields.Children.Add(status);
        dialog.Label("Saved timers stay in their separate data folder. Recovery files are retained if an update fails.");
        var cancel=new CancellationTokenSource();bool finished=false,replacing=false;
        var cancelButton=new Button{Content="Cancel update",IsEnabled=false};dialog.Fields.Children.Add(cancelButton);
        cancelButton.Click+=(_,_)=>{if(!replacing)cancel.Cancel();};
        dialog.Closing+=(_,e)=>{if(!finished){e.Cancel=true;if(cancelButton.IsEnabled&&!replacing)cancel.Cancel();}};
        dialog.Closed+=(_,_)=>{UnlockData();dataMutex.Dispose();workMutex.ReleaseMutex();workMutex.Dispose();};
        dialog.Loaded+=async(_,_)=>
        {
            var progress=new Progress<string>(message=>status.Text=message);bool parentClosed=false,relaunched=false,recoveryUnreadable=false;
            async Task ConfirmStartup(UpdateJournal installed)
            {
                status.Text="Starting updated app…";Process launched;
                try{launched=Launch();}
                catch(Exception startup)
                {
                    LockData();await Task.Run(()=>UpdatePackage.Restore(job.Target,job.Work,installed));ClearPointer();using var previous=Launch();relaunched=true;
                    throw new InvalidOperationException("The new app could not launch. The previous version was restored.",startup);
                }
                using var app=launched;var timeout=Stopwatch.StartNew();
                while(!File.Exists(UpdatePackage.PathIn(job.Work,"ready"))&&!app.HasExited&&timeout.Elapsed<TimeSpan.FromSeconds(60))await Task.Delay(200);
                if(!File.Exists(UpdatePackage.PathIn(job.Work,"ready")))
                {
                    if(File.Exists(UpdatePackage.PathIn(job.Work,"database-opened")))throw new InvalidOperationException("The new app accessed saved data but did not confirm readiness. New files were kept to avoid incompatible data rollback. A pre-update database backup and app recovery files are available. Recovery folder: "+job.Work);
                    if(!app.HasExited)throw new InvalidOperationException("The new app is still starting. Recovery files were retained: "+job.Work);
                    LockData();await Task.Run(()=>UpdatePackage.Restore(job.Target,job.Work,installed));ClearPointer();using var previous=Launch();relaunched=true;throw new InvalidOperationException("The new app could not start. The previous version was restored.");
                }
                installed.Phase="Ready";UpdatePackage.SaveJournal(job.Work,installed);ClearPointer();status.Text="Update complete.";
            }
            try
            {
                File.WriteAllText(UpdatePackage.PathIn(job.Work,"helper-ready"),"Ready");
                using(var wait=new CancellationTokenSource(TimeSpan.FromMinutes(2)))
                using(var linked=CancellationTokenSource.CreateLinkedTokenSource(cancel.Token,wait.Token))
                {
                    Process? parent=null;try{parent=Process.GetProcessById(job.ParentPid);if(parent.StartTime.ToUniversalTime().Ticks!=job.ParentStarted){parent.Dispose();parent=null;}}catch(Exception ex) when(ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception){parent?.Dispose();parent=null;}
                    if(parent is not null){using(parent){while(!parent.HasExited){if(File.Exists(UpdatePackage.PathIn(job.Work,"cancel")))return;await Task.Delay(200,linked.Token);parent.Refresh();}}}
                }
                parentClosed=true;if(File.Exists(UpdatePackage.PathIn(job.Work,"cancel")))return;LockData();
                if(File.Exists(journalPath))
                {
                    replacing=true;
                    UpdateJournal journal;try{journal=JsonSerializer.Deserialize<UpdateJournal>(File.ReadAllText(journalPath))??throw new InvalidDataException("Unreadable recovery journal.");}catch{recoveryUnreadable=true;throw;}
                    if(journal.Phase=="Replacing"){replacing=true;await Task.Run(()=>UpdatePackage.Restore(job.Target,job.Work,journal));ClearPointer();using var previous=Launch();return;}
                    if(journal.Phase=="Installed"){replacing=true;await ConfirmStartup(journal);return;}
                    if(journal.Phase is "Ready" or "RolledBack"){ClearPointer();using var current=LaunchNormal();return;}
                    if(journal.Phase!="Prepared"){recoveryUnreadable=true;throw new InvalidOperationException("The recovery journal contains an unknown state.");}
                    replacing=false;
                }
                if(!File.Exists(UpdatePackage.PathIn(job.Work,"saved-for-update")))throw new InvalidOperationException("The app did not confirm a successful save. No update was applied.");
                cancelButton.IsEnabled=true;string zip=UpdatePackage.PathIn(job.Work,"release.zip");
                if(!File.Exists(zip))await GitHubUpdates.Download(job.Release,zip,progress,cancel.Token);
                else if(!UpdatePackage.Hash(zip).Equals(job.Release.Sha256,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("The cached update failed verification. Check for updates again.");
                status.Text="Verifying and extracting update…";string stage=UpdatePackage.PathIn(job.Work,"stage");
                await Task.Run(()=>UpdatePackage.Extract(zip,stage,job.Release.Sha256,job.Release.Version),cancel.Token);
                string version=FileVersionInfo.GetVersionInfo(UpdatePackage.PathIn(stage,"TimersApp.exe")).FileVersion??"";
                if(!Version.TryParse(version,out var actual)||actual.ToString(3)!=job.Release.Version)throw new InvalidDataException("The update executable version does not match its release.");
                if(System.Reflection.AssemblyName.GetAssemblyName(UpdatePackage.PathIn(stage,"TimersApp.dll")).Version?.ToString(3)!=job.Release.Version)throw new InvalidDataException("The update application version does not match its release.");
                cancel.Token.ThrowIfCancellationRequested();replacing=true;cancelButton.IsEnabled=false;status.Text="Replacing application files…";
                var installed=await Task.Run(()=>UpdatePackage.Apply(job.Target,stage,job.Work,RecoveryPointer));
                await ConfirmStartup(installed);
            }
            catch(Exception ex)
            {
                try{File.WriteAllText(UpdatePackage.PathIn(job.Work,"error.txt"),ex.ToString());}catch{}
                bool safeToRestart=CanRestartAfterFailure(recoveryUnreadable,replacing,journalPath,jobPath,job.Target);
                if(parentClosed&&!relaunched&&!instanceBusy&&safeToRestart){try{ClearPointer();using var previous=Launch();}catch(Exception restart){ex=new AggregateException(ex,restart);}}
                string message=ex is OperationCanceledException?(cancel.IsCancellationRequested?"Update canceled. The previous app was left intact.":(parentClosed?"The update download timed out. The previous app was left intact.":"The app did not close in time. No update was applied.")):ex.Message;
                if(recoveryUnreadable){if(OfferRecoveryEscape(dialog,job,jobPath,message)){using var current=LaunchNormal();}}
                else MessageBox.Show(dialog,message,"Update did not finish");
            }
            finally{finished=true;dialog.Close();cancel.Dispose();}
        };
        return dialog;
    }

}
