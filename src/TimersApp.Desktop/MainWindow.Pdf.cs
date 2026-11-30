using System.Windows;

namespace TimersApp.Desktop;

public partial class MainWindow
{
    internal IReadOnlyList<TimerSnapshot> CaptureTimerSnapshots()
    {
        var timers=Engine.Workspace.Timers.Where(t=>!t.Archived).ToArray();
        var presenters=Cards.Children.OfType<TimerCardPresenter>().ToDictionary(p=>p.Card.TimerId);
        if(timers.Length!=presenters.Count)throw new InvalidOperationException("The workspace is updating. Try exporting again.");
        var result=new List<TimerSnapshot>();long pixels=0;
        for(int i=0;i<timers.Length;i++)
        {
            if(!presenters.TryGetValue(timers[i].Id,out var presenter))throw new InvalidOperationException("The workspace is updating. Try exporting again.");
            FrameworkElement source=popouts.TryGetValue(timers[i].Id,out var window)&&window.Content is TimerCard card?card:presenter;
            var captured=TimerPdf.Capture(source);pixels+=(long)captured.Image.PixelWidth*captured.Image.PixelHeight;
            if(pixels>32_000_000)throw new InvalidOperationException("These timer windows are too large to capture together. Reduce their size and try again.");
            result.Add(captured);
        }
        return result;
    }
}
