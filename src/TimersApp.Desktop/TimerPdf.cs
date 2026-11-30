using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace TimersApp.Desktop;

internal sealed record TimerSnapshot(BitmapSource Image, double Width, double Height);
internal sealed record PdfGrid(int Columns, int Rows, double PageWidth, double PageHeight, double Scale)
{
    internal int Capacity => Columns * Rows;
    internal int PageCount(int count) => (count + Capacity - 1) / Capacity;
    internal static PdfGrid Create(IReadOnlyList<TimerSnapshot> images, int columns, int rows, bool a4, bool landscape, double scale)
    {
        if(images.Count==0)throw new InvalidOperationException("Add a timer before exporting to PDF.");
        if(columns is <0 or >12 || rows is <0 or >12 || !double.IsFinite(scale) || scale is <10 or >100)throw new ArgumentException("Use 0–12 rows/columns and 10–100% scale.");
        double w=a4?595.276:612,h=a4?841.89:792;if(landscape)(w,h)=(h,w);
        if(columns==0 && rows==0)
        {
            double best=-1;
            for(int c=1;c<=Math.Min(12,images.Count);c++)
            {
                int r=Math.Clamp((int)Math.Ceiling(images.Count/(double)c),1,12);
                var candidate=new PdfGrid(c,r,w,h,scale);
                // Prefer readable occupied area, with fewer pages taking priority.
                double area=images.Sum(x=>{var rect=candidate.CellImage(x,0);return rect.Width*rect.Height;})/candidate.PageCount(images.Count);
                if(area>best){best=area;columns=c;rows=r;}
            }
        }
        else if(columns==0)columns=Math.Clamp((int)Math.Ceiling(images.Count/(double)rows),1,12);
        else if(rows==0)rows=Math.Clamp((int)Math.Ceiling(images.Count/(double)columns),1,12);
        return new(columns,rows,w,h,scale);
    }
    internal Rect CellImage(TimerSnapshot image,int slot)
    {
        const double margin=24,gap=8;
        double cw=(PageWidth-2*margin-gap*(Columns-1))/Columns,ch=(PageHeight-2*margin-gap*(Rows-1))/Rows;
        double factor=Math.Min(cw/image.Width,ch/image.Height)*Scale/100;
        double width=image.Width*factor,height=image.Height*factor;
        return new(margin+(slot%Columns)*(cw+gap)+(cw-width)/2,margin+(slot/Columns)*(ch+gap)+(ch-height)/2,width,height);
    }
}

internal static class TimerPdf
{
    internal static TimerSnapshot Capture(FrameworkElement source)
    {
        source.UpdateLayout();double w=source.ActualWidth,h=source.ActualHeight;
        if(!double.IsFinite(w)||!double.IsFinite(h)||w<=0||h<=0)throw new InvalidOperationException("A timer has not finished laying out. Try again after opening the workspace.");
        double factor=Math.Min(2,2048/Math.Max(w,h));
        int pixelsWide=(int)Math.Ceiling(w*factor),pixelsHigh=(int)Math.Ceiling(h*factor);
        var visual=new DrawingVisual();using(var dc=visual.RenderOpen())
        {dc.DrawRectangle((Brush)Application.Current.FindResource("WindowBackground"),null,new Rect(0,0,pixelsWide/factor,pixelsHigh/factor));dc.DrawRectangle(new VisualBrush(source){Stretch=Stretch.Fill},null,new Rect(0,0,w,h));}
        var bitmap=new RenderTargetBitmap(pixelsWide,pixelsHigh,96*factor,96*factor,PixelFormats.Pbgra32);
        bitmap.Render(visual);bitmap.Freeze();return new(bitmap,w,h);
    }
    internal static BitmapSource Preview(IReadOnlyList<TimerSnapshot> images,PdfGrid grid,int page,double dpi=144)
    {
        int pixelsWide=(int)Math.Ceiling(grid.PageWidth*dpi/72),pixelsHigh=(int)Math.Ceiling(grid.PageHeight*dpi/72);
        var visual=new DrawingVisual();RenderOptions.SetBitmapScalingMode(visual,BitmapScalingMode.HighQuality);using(var dc=visual.RenderOpen())
        {
            dc.DrawRectangle(Brushes.White,null,new Rect(0,0,pixelsWide*96/dpi,pixelsHigh*96/dpi));
            dc.PushTransform(new ScaleTransform(96d/72,96d/72));
            for(int slot=0;slot<grid.Capacity;slot++){int i=page*grid.Capacity+slot;if(i>=images.Count)break;dc.DrawImage(images[i].Image,grid.CellImage(images[i],slot));}
            dc.Pop();
        }
        var bitmap=new RenderTargetBitmap(pixelsWide,pixelsHigh,dpi,dpi,PixelFormats.Pbgra32);bitmap.Render(visual);bitmap.Freeze();return bitmap;
    }
    internal static void WritePng(string path,IReadOnlyList<TimerSnapshot> images,PdfGrid grid,int page)
    {
        if(page<0||page>=grid.PageCount(images.Count))throw new ArgumentOutOfRangeException(nameof(page));
        string full=Path.GetFullPath(path),temp=full+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(Preview(images,grid,page,300)));
            using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write)){encoder.Save(stream);stream.Flush(true);}
            File.Move(temp,full,true);
        }
        finally{if(File.Exists(temp))File.Delete(temp);}
    }
    // Small PDF 1.4 image document writer: captured timer images, no font or printer dependencies.
    internal static void Write(string path,IReadOnlyList<TimerSnapshot> images,PdfGrid grid)
    {
        if(images.Count==0)throw new ArgumentException("No timers to export.");
        string full=Path.GetFullPath(path),temp=full+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write))
            {
                int pages=grid.PageCount(images.Count),imageBase=3+pages*2,total=imageBase+images.Count;
                var offsets=new long[total];
                void Text(string s){var bytes=Encoding.ASCII.GetBytes(s);file.Write(bytes);}
                void Object(int id,string body){offsets[id]=file.Position;Text($"{id} 0 obj\n{body}\nendobj\n");}
                void Stream(int id,string dictionary,byte[] bytes){offsets[id]=file.Position;Text($"{id} 0 obj\n<< {dictionary} /Length {bytes.Length} >>\nstream\n");file.Write(bytes);Text("\nendstream\nendobj\n");}
                string N(double n)=>n.ToString("0.####",CultureInfo.InvariantCulture);
                Text("%PDF-1.4\n");Object(1,"<< /Type /Catalog /Pages 2 0 R >>");
                Object(2,$"<< /Type /Pages /Count {pages} /Kids [ {string.Join(" ",Enumerable.Range(0,pages).Select(p=>$"{3+p*2} 0 R"))} ] >>");
                for(int p=0;p<pages;p++)
                {
                    var resources=new StringBuilder();var commands=new StringBuilder();
                    for(int slot=0;slot<grid.Capacity;slot++)
                    {
                        int i=p*grid.Capacity+slot;if(i>=images.Count)break;var rect=grid.CellImage(images[i],slot);
                        resources.Append($"/I{i} {imageBase+i} 0 R ");commands.Append($"q {N(rect.Width)} 0 0 {N(rect.Height)} {N(rect.X)} {N(grid.PageHeight-rect.Bottom)} cm /I{i} Do Q\n");
                    }
                    Object(3+p*2,$"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {N(grid.PageWidth)} {N(grid.PageHeight)}] /Resources << /XObject << {resources} >> >> /Contents {4+p*2} 0 R >>");
                    Stream(4+p*2,"",Encoding.ASCII.GetBytes(commands.ToString()));
                }
                for(int i=0;i<images.Count;i++)
                {
                    var encoder=new JpegBitmapEncoder{QualityLevel=95};encoder.Frames.Add(BitmapFrame.Create(images[i].Image));using var memory=new MemoryStream();encoder.Save(memory);
                    Stream(imageBase+i,$"/Type /XObject /Subtype /Image /Width {images[i].Image.PixelWidth} /Height {images[i].Image.PixelHeight} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode",memory.ToArray());
                }
                long xref=file.Position;Text($"xref\n0 {total}\n0000000000 65535 f \n");for(int i=1;i<total;i++)Text($"{offsets[i]:0000000000} 00000 n \n");
                Text($"trailer\n<< /Size {total} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");file.Flush(true);
            }
            File.Move(temp,full,true);
        }
        finally {if(File.Exists(temp))File.Delete(temp);}
    }
}
