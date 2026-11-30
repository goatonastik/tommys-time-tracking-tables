using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TimersApp.Core;
using TimersApp.Desktop;

internal static class PdfChecks
{
    internal static void Run(MainWindow host,string artifacts)
    {
        void Require(bool condition,string message){if(!condition)throw new Exception(message);}
        var added=new List<TimerRecord>();
        try
        {
            while(host.Engine.Workspace.Timers.Count(t=>!t.Archived)<12)
                added.Add(host.Engine.Add($"PDF timer {added.Count+1}","Captured appearance — description with several words."));
            var running=added.Last();host.Engine.Start(running);int segments=running.Segments.Count;
            host.RefreshWorkspaceView();host.UpdateLayout();
            var shots=host.CaptureTimerSnapshots();Require(shots.Count==12,"Capture all twelve timers");
            Require(shots.All(s=>s.Image.IsFrozen),"Snapshots must be immutable");
            byte[] Pixels(BitmapSource bitmap){var bytes=new byte[bitmap.PixelWidth*bitmap.PixelHeight*4];bitmap.CopyPixels(bytes,bitmap.PixelWidth*4,0);return bytes;}
            foreach(var shot in shots){var ink=Pixels(shot.Image);Require(Enumerable.Range(0,ink.Length/4).Count(i=>ink[i*4]>220&&ink[i*4+1]>220&&ink[i*4+2]>220)>50,"Every captured timer must contain its rendered white text");}
            var capturedPixels=Pixels(shots[0].Image);
            Require(Enumerable.Range(0,capturedPixels.Length/4).Count(i=>capturedPixels[i*4]>220&&capturedPixels[i*4+1]>220&&capturedPixels[i*4+2]>220)>50,"Captured timer contains visible white text");
            Require(Enumerable.Range(0,capturedPixels.Length/4).Any(i=>capturedPixels[i*4]<100&&capturedPixels[i*4+1]<100&&capturedPixels[i*4+2]<100),"Captured timer contains its dark background");
            var cards=(System.Windows.Controls.Panel)host.FindName("Cards");var first=cards.Children[0];cards.Children.RemoveAt(0);cards.Children.Add(first);host.UpdateLayout();
            var reorderedExpected=Pixels(TimerPdf.Capture((FrameworkElement)first).Image);
            Require(Pixels(host.CaptureTimerSnapshots()[0].Image).SequenceEqual(reorderedExpected),"Capture identifies timers by ID after presenter reordering");
            cards.Children.Remove(first);cards.Children.Insert(0,first);host.UpdateLayout();
            Require(running.IsRunning&&running.Segments.Count==segments,"Capture must not stop or checkpoint timers");
            var auto=PdfGrid.Create(shots,0,0,false,false,100);Require(auto.PageCount(12)==1,"Automatic twelve-timer fit");
            var grid=PdfGrid.Create(shots,3,2,false,false,100);Require(grid.PageCount(12)==2,"Manual grid paginates");
            for(int i=0;i<12;i++){var r=grid.CellImage(shots[i],i%grid.Capacity);Require(r.Left>=24&&r.Top>=24&&r.Right<=grid.PageWidth-24+.01&&r.Bottom<=grid.PageHeight-24+.01,"Complete timers stay on page");}
            var small=grid with {Scale=50};Require(Math.Abs(small.CellImage(shots[0],0).Width*2-grid.CellImage(shots[0],0).Width)<.001,"Scale preserves aspect ratio and shrinks footprint");
            Require(PdfGrid.Create(shots,4,0,true,true,100).PageWidth>PdfGrid.Create(shots,4,0,true,true,100).PageHeight,"Landscape orientation");
            void SavePreview(BitmapSource bitmap,string name){var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));using var stream=File.Create(Path.Combine(artifacts,name));png.Save(stream);}
            SavePreview(TimerPdf.Preview(shots,auto,0),"pdf-auto-preview.png");
            SavePreview(TimerPdf.Preview(shots,grid,0),"pdf-grid-preview.png");
            TimerPdf.Write(Path.Combine(artifacts,"timers-twelve.pdf"),shots,grid);
            TimerPdf.Write(Path.Combine(artifacts,"timers-auto.pdf"),shots,auto);
            string pngPath=Path.Combine(artifacts,"timers-page2.png");TimerPdf.WritePng(pngPath,shots,grid,1);
            using(var input=File.OpenRead(pngPath))
            {
                var pngFrame=BitmapDecoder.Create(input,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad).Frames[0];
                Require(pngFrame.PixelWidth==2550&&pngFrame.PixelHeight==3300,"Letter PNG has 300 DPI page dimensions");
                Require(Math.Abs(pngFrame.DpiX-300)<.1,"PNG DPI metadata");
            }
            var pdf=File.ReadAllBytes(Path.Combine(artifacts,"timers-twelve.pdf"));Require(System.Text.Encoding.ASCII.GetString(pdf,0,8)=="%PDF-1.4","PDF header");
            string body=System.Text.Encoding.ASCII.GetString(pdf);
            int xref=int.Parse(System.Text.RegularExpressions.Regex.Match(body,@"startxref\n(\d+)").Groups[1].Value);
            Require(body.Substring(xref,4)=="xref","PDF xref pointer");
            var table=body[xref..].Split('\n');int objects=int.Parse(table[1].Split(' ')[1]);
            for(int id=1;id<objects;id++){int offset=int.Parse(table[id+2][..10]);Require(body[offset..].StartsWith($"{id} 0 obj\n"),"PDF object offset");}
            Require(body.Contains("/Count 2 /Kids"),"PDF page tree has two pages");
            var a4=TimerPdf.Preview(shots,PdfGrid.Create(shots,2,2,true,true,100),0,300);
            var corner=new byte[4];a4.CopyPixels(new Int32Rect(a4.PixelWidth-1,a4.PixelHeight-1,1,1),corner,4,0);Require(corner[3]==255,"A4 edge remains opaque");
            byte[] before=File.ReadAllBytes(pngPath);
            using(var locked=new FileStream(pngPath,FileMode.Open,FileAccess.Read,FileShare.None))
            {bool failed=false;try{TimerPdf.WritePng(pngPath,shots,grid,0);}catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){failed=true;}Require(failed,"Locked PNG overwrite must report failure");}
            Require(File.ReadAllBytes(pngPath).SequenceEqual(before),"Failed overwrite preserves existing PNG");
            Require(Directory.GetFiles(artifacts,"timers-page2.png.*.tmp").Length==0,"Failed overwrite removes temporary file");
            var dialog=PdfExportDialog.Create(host);
            try{dialog.Show();dialog.UpdateLayout();TextColorChecks.AssertWhite(dialog);var bmp=new RenderTargetBitmap((int)dialog.ActualWidth,(int)dialog.ActualHeight,96,96,PixelFormats.Pbgra32);bmp.Render(dialog);SavePreview(bmp,"pdf-dialog-preview.png");}
            finally{dialog.Close();}
            var pngDialog=PdfExportDialog.Create(host,true);
            try{pngDialog.Show();pngDialog.UpdateLayout();TextColorChecks.AssertWhite(pngDialog);}
            finally{pngDialog.Close();}
        }
        finally {foreach(var timer in added){host.Engine.Stop(timer);host.Engine.Workspace.Timers.Remove(timer);}host.RefreshWorkspaceView();}
    }
}
