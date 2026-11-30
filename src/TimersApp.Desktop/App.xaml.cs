using System.Windows;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Controls;
using System.Windows.Media;

namespace TimersApp.Desktop;
public partial class App : Application
{
    internal static bool RestartAfterUpdate {get;private set;}
    internal static string InstanceName(string folder)=>"Local\\TimersApp."+Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar).ToUpperInvariant())))[..24];
    private Mutex? instance;
    private bool ownsMutex;
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        if(e.Args.Length==2&&e.Args[0]=="--apply-update")
        {
            try{var updater=UpdateWorker.CreateWindow(e.Args[1]);MainWindow=updater;ShutdownMode=ShutdownMode.OnMainWindowClose;updater.Show();}catch(Exception ex){MessageBox.Show(ex.Message,"Updater could not start");Shutdown(1);}return;
        }
        UpdateJob? restart=null;string? restartPath=null;
        if(e.Args.Length==2&&e.Args[0]=="--update-restart")
        {
            try{restartPath=e.Args[1];restart=UpdateWorker.Load(restartPath);if(!Path.GetFullPath(restart.Target).TrimEnd(Path.DirectorySeparatorChar).Equals(Path.GetFullPath(AppContext.BaseDirectory).TrimEnd(Path.DirectorySeparatorChar),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Update restart target does not match this app.");Environment.SetEnvironmentVariable("TIMERSAPP_DATA_DIR",restart.Data);RestartAfterUpdate=true;}
            catch(Exception ex){MessageBox.Show(ex.Message,"Invalid update restart");Shutdown(1);return;}
        }
        string folder = Environment.GetEnvironmentVariable("TIMERSAPP_DATA_DIR") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TimersApp");
        instance = new Mutex(false, InstanceName(folder));
        try { ownsMutex = instance.WaitOne(RestartAfterUpdate?TimeSpan.FromSeconds(5):TimeSpan.Zero); } catch (AbandonedMutexException) { ownsMutex = true; }
        if (!ownsMutex) { MessageBox.Show("Tommy’s Time Tracking Tables is already open. Check your taskbar.", "T⁴"); Shutdown(); return; }
        try
        {
            string? pending=restart is null?UpdateWorker.PendingRecovery(AppContext.BaseDirectory,folder):null;
            if(pending is not null)
            {
                var recovery=UpdateWorker.Load(pending);using var current=System.Diagnostics.Process.GetCurrentProcess();
                if(UpdateWorker.JobIsRunning(recovery)){Shutdown();return;}
                recovery=recovery with {ParentPid=current.Id,ParentStarted=current.StartTime.ToUniversalTime().Ticks};
                try{UpdateWorker.SaveJob(pending,recovery);using var helper=UpdateWorker.StartHelper(pending);Shutdown();return;}
                catch(Exception ex){if(!UpdateWorker.OfferRecoveryEscape(null,recovery,pending,ex.Message)){Shutdown(1);return;}}
            }
            if(restart is not null)File.WriteAllText(UpdatePackage.PathIn(restart.Work,"database-opened"),"Opening saved data");
            try { var store = new WorkspaceStore(folder); _ = store.Load(); _ = store.Load("preferences"); }
            catch (Exception ex)
            {
                if (!RecoverStartup(folder, ex.Message)) { Shutdown(1); return; }
            }
            var window = new MainWindow(); MainWindow = window;
            if(restart is not null)window.Loaded+=(_,_)=>{try{if(window.UpdateStartupHealthy)UpdateWorker.CompleteRestart(restart,restartPath!,System.Reflection.Assembly.GetExecutingAssembly().GetName().Version!);}catch(Exception ex){window.Notify("Update confirmation could not be saved. "+ex.Message,true);}};
            window.Show(); ShutdownMode = ShutdownMode.OnMainWindowClose;
        }
        catch (Exception ex) { MessageBox.Show($"The app could not open. Saved data has been preserved.\n\n{ex.Message}", "Startup problem"); Shutdown(1); }
    }
    private bool RecoverStartup(string folder, string reason)
    {
        var d = new FormDialog(null, "Recover saved timers", 650);
        d.Label("The saved workspace could not be read. Restore a backup or start a new workspace. Existing database files will be preserved in a separate folder.");
        d.Label(reason);
        var backups = WorkspaceStore.BackupFiles(folder);
        var list = new ListBox { ItemsSource = backups, Height = 200, Foreground = Brushes.White }; d.Fields.Children.Add(list);
        d.Actions(("Restore selected backup", () =>
        {
            if (list.SelectedItem is not string backup) return;
            try { WorkspaceStore.RecoverDatabase(folder, backup); d.DialogResult = true; } catch (Exception ex) { MessageBox.Show(d, ex.Message, "Recovery failed"); }
        }), ("Start new (preserve old files)", () => { try { WorkspaceStore.RecoverDatabase(folder, null); d.DialogResult = true; } catch (Exception ex) { MessageBox.Show(d, ex.Message); } }), ("Exit", () => d.Close()));
        return d.ShowDialog() == true;
    }
    protected override void OnExit(ExitEventArgs e) { if (ownsMutex) instance?.ReleaseMutex(); instance?.Dispose(); base.OnExit(e); }
}
