using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace TimersApp.Desktop;

internal static class PdfExportDialog
{
    internal static void Show(MainWindow host,bool png=false,Window? owner=null)
    {
        try {var dialog=Create(host,png,owner);dialog.ShowDialog();}
        catch(Exception ex){MessageBox.Show(owner??host,ex.Message,"Could not export timers");}
    }
    internal static Window Create(MainWindow host,bool png=false,Window? owner=null)
    {
        var snapshots=host.CaptureTimerSnapshots();
        if(snapshots.Count==0)throw new InvalidOperationException("Add a timer before exporting.");
        var dialog=new FormDialog(owner??host,png?"Export timers to PNG":"Export timers to PDF",1050);
        dialog.Label("Captures the current visible timers in workspace order, using each pop-out’s appearance when open. Timers keep running; the captured values stay fixed until Refresh snapshot.");
        dialog.Label("Paper size");var paper=dialog.Select(new[]{"Letter","A4"},"Letter");var landscape=dialog.Check("Landscape page",false);
        var columns=new NumberSlider("Columns (0 = automatic)",0,12,0);var rows=new NumberSlider("Rows per page (0 = automatic)",0,12,0);
        var scale=new NumberSlider("Timer scale within each cell (%)",10,100,100);
        foreach(var item in new[]{columns,rows,scale})dialog.Fields.Children.Add(item);
        dialog.Label("100% fits each complete timer inside its cell. Lower values shrink it. Extra timers continue onto additional pages.");
        var refresh=new Button{Content="Refresh snapshot"};dialog.Fields.Children.Add(refresh);
        var status=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,12,0,8)};dialog.Fields.Children.Add(status);
        var image=new Image{Stretch=System.Windows.Media.Stretch.Uniform,MaxHeight=590};
        var pageLabel=new TextBlock{Margin=new Thickness(8)};var previous=new Button{Content="Previous page"};var next=new Button{Content="Next page"};
        var navigation=new StackPanel{Orientation=Orientation.Horizontal};navigation.Children.Add(previous);navigation.Children.Add(pageLabel);navigation.Children.Add(next);
        var preview=new DockPanel{Margin=new Thickness(12)};DockPanel.SetDock(navigation,Dock.Bottom);preview.Children.Add(navigation);preview.Children.Add(image);dialog.Preview(preview,570);
        int page=0;PdfGrid grid=null!;
        void Update()
        {
            grid=PdfGrid.Create(snapshots,(int)columns.Value,(int)rows.Value,(string)paper.SelectedItem=="A4",landscape.IsChecked==true,scale.Value);
            int pages=grid.PageCount(snapshots.Count);page=Math.Clamp(page,0,pages-1);
            image.Source=TimerPdf.Preview(snapshots,grid,page);pageLabel.Text=$"Page {page+1} of {pages}";
            status.Text=$"{snapshots.Count} timers · {grid.Columns} columns × {grid.Rows} rows · {pages} pages";
            previous.IsEnabled=page>0;next.IsEnabled=page+1<pages;
        }
        void GridChanged(NumberSlider item){double whole=Math.Round(item.Value);if(item.Value!=whole){item.Value=whole;return;}Update();}
        columns.ValueChanged+=(_,_)=>GridChanged(columns);rows.ValueChanged+=(_,_)=>GridChanged(rows);scale.ValueChanged+=(_,_)=>Update();
        paper.SelectionChanged+=(_,_)=>Update();landscape.Checked+=(_,_)=>Update();landscape.Unchecked+=(_,_)=>Update();
        previous.Click+=(_,_)=>{page--;Update();};next.Click+=(_,_)=>{page++;Update();};
        refresh.Click+=(_,_)=>{try{var captured=host.CaptureTimerSnapshots();if(captured.Count==0)throw new InvalidOperationException("No timers to capture.");snapshots=captured;Update();}catch(Exception ex){MessageBox.Show(dialog,ex.Message,"Could not refresh snapshot");}};
        if(png)dialog.Label("PNG saves the currently previewed page at 300 DPI. Use Previous/Next to choose a different page.");
        dialog.Actions((png?"Save current page as PNG…":"Save PDF…",()=>{
            var save=new SaveFileDialog{Filter=png?"PNG image (*.png)|*.png":"PDF document (*.pdf)|*.pdf",FileName=png?$"Timers-{DateTime.Now:yyyy-MM-dd}-page-{page+1}.png":$"Timers-{DateTime.Now:yyyy-MM-dd}.pdf",DefaultExt=png?".png":".pdf",AddExtension=true};
            if(save.ShowDialog(dialog)!=true)return;
            try{Update();if(png)TimerPdf.WritePng(save.FileName,snapshots,grid,page);else TimerPdf.Write(save.FileName,snapshots,grid);dialog.DialogResult=true;}catch(Exception ex){MessageBox.Show(dialog,ex.Message,"Could not save export");}
        }),("Cancel",()=>dialog.Close()));
        Update();return dialog;
    }
}
