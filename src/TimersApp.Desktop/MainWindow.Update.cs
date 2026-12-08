using System.Reflection;
using System.Windows;
using System.Windows.Controls;

namespace TimersApp.Desktop;

public partial class MainWindow
{
    private bool updateExitRequested;
    private string? updateJobForClose;
    private void Update_Click(object sender,RoutedEventArgs e)
    {
        var dialog=new FormDialog(this,"Check for updates",580);
        var version=Assembly.GetExecutingAssembly().GetName().Version!;
        dialog.Label($"Installed version: {version.ToString(3)}. Updates come from goatonastik/tommys-time-tracking-tables on GitHub. Preview releases are included before version 1.0.");
        var status=new TextBlock{Text="Checking GitHub…",TextWrapping=TextWrapping.Wrap};dialog.Fields.Children.Add(status);
        var button=new Button{Content="Update and restart",IsEnabled=false};dialog.Fields.Children.Add(button);
        GitHubRelease? release=null;var cancel=new CancellationTokenSource();dialog.Closed+=(_,_)=>cancel.Cancel();
        dialog.Loaded+=async(_,_)=>
        {
            try
            {
                await Task.Run(()=>UpdateWorker.CleanupCompleted(AppContext.BaseDirectory,store.Folder));
                release=await GitHubUpdates.Check(version,cancel.Token);
                if(!dialog.IsVisible)return;
                if(release is null)
                {
                    status.Text="You are up to date";
                    var confirmation=new FormDialog(dialog,"Update",360);
                    confirmation.Label("You are up to date");
                    confirmation.Actions(("OK",()=>confirmation.DialogResult=true));
                    confirmation.PreviewKeyDown+=(_,key)=>
                    {
                        if(key.Key is System.Windows.Input.Key.Enter or System.Windows.Input.Key.Escape){key.Handled=true;confirmation.DialogResult=true;}
                    };
                    confirmation.ShowDialog();
                    if(dialog.IsVisible)dialog.Close();
                    return;
                }
                status.Text=$"Version {release.Version} is available. Update saves your timers, closes the app, downloads and verifies the ZIP, replaces application files and restarts. Update downtime is excluded from running totals. Completed recovery files are kept for at least one day.";
                button.IsEnabled=true;
            }
            catch(OperationCanceledException)
            {
                if(dialog.IsVisible)status.Text=cancel.IsCancellationRequested?"Update check canceled.":"The update check timed out. Please try again.";
            }
            catch(Exception ex){if(dialog.IsVisible)status.Text="Could not check GitHub. "+ex.Message;}
        };
        button.Click+=async(_,_)=>
        {
            if(release is null)return;button.IsEnabled=false;status.Text="Preparing the updater…";string? job=null;
            try
            {
                job=await Task.Run(()=>UpdateWorker.Prepare(AppContext.BaseDirectory,store.Folder,release));
                if(!dialog.IsVisible){System.IO.File.WriteAllText(UpdatePackage.PathIn(UpdateWorker.Load(job).Work,"cancel"),"");return;}
                using var helper=UpdateWorker.StartHelper(job);var started=System.Diagnostics.Stopwatch.StartNew();
                while(!System.IO.File.Exists(UpdatePackage.PathIn(UpdateWorker.Load(job).Work,"helper-ready"))&&!helper.HasExited&&started.Elapsed<TimeSpan.FromSeconds(15))await Task.Delay(100);
                if(helper.HasExited||!System.IO.File.Exists(UpdatePackage.PathIn(UpdateWorker.Load(job).Work,"helper-ready")))throw new InvalidOperationException("The updater did not start. Your app has been left running.");
                if(!dialog.IsVisible){System.IO.File.WriteAllText(UpdatePackage.PathIn(UpdateWorker.Load(job).Work,"cancel"),"");return;}
                updateJobForClose=job;updateExitRequested=true;dialog.Close();Close();
                if(!exiting){updateExitRequested=false;System.IO.File.WriteAllText(UpdatePackage.PathIn(UpdateWorker.Load(job).Work,"cancel"),"");}
            }
            catch(Exception ex){updateExitRequested=false;if(job is not null)System.IO.File.WriteAllText(UpdatePackage.PathIn(UpdateWorker.Load(job).Work,"cancel"),"");status.Text="Update could not start. "+ex.Message;button.IsEnabled=true;}
        };
        dialog.Actions(("Close",()=>dialog.Close()));dialog.ShowDialog();
    }
}
