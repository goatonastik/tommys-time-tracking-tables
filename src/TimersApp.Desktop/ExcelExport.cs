using ClosedXML.Excel;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using TimersApp.Core;

namespace TimersApp.Desktop;
internal static partial class ExcelExport
{
    internal static readonly string[] Headers = ["Total time", "Daily total (min)", "Timer name", "Timer description"];
    public static void Write(string path, Workspace workspace, ReportOptions options)
    {
        var rows = ExportTable.Build(workspace, options, TimeZoneInfo.Local);
        if (Path.GetExtension(path).Equals(".csv", StringComparison.OrdinalIgnoreCase)) { Csv(path, rows); return; }
        using var book = new XLWorkbook(); var sheet = book.AddWorksheet("Recorded time");
        sheet.Style.Font.FontName = "Calibri"; sheet.Style.Font.FontSize = 11;
        for (int c = 0; c < Headers.Length; c++) sheet.Cell(1, c + 1).Value = Headers[c];
        sheet.Cell(1, 1).CreateComment().AddText($"Workspace: {workspace.Name}\nReport time zone: {TimeZoneInfo.Local.Id}\nOverall recorded running time, including retained runs before Reset and days outside the selected range. Repeated for each day: do not sum this column. Whole seconds are truncated as on the timer. Current timer names/descriptions are shown. Running snapshots follow the export checkbox.");
        sheet.Cell(1, 2).CreateComment().AddText("Minutes for this timer on this calendar day, rounded to one decimal after adding all segments; midpoints round up. Exact day ticks remain in the cell comment.");
        int r = 2; (int Year,int Month)? month = null;
        foreach (var day in rows.GroupBy(p => p.Day))
        {
            if (month != (day.Key.Year,day.Key.Month))
            {
                Heading(sheet,r++,day.Key.ToString("MMMM yyyy",CultureInfo.InvariantCulture),"#182338");month=(day.Key.Year,day.Key.Month);
            }
            Heading(sheet,r++,day.Key.ToString("dddd, MMMM d, yyyy",CultureInfo.InvariantCulture),"#293C56");
            foreach (var line in day)
            {
                sheet.Cell(r, 1).Value = (double)(line.TotalTicks / TimeSpan.TicksPerSecond) / 86400;
                sheet.Cell(r, 2).Value = (double)line.DailyMinutes;
                sheet.Cell(r, 3).Value = line.Name; sheet.Cell(r, 4).Value = line.Description;
                sheet.Cell(r, 1).CreateComment().AddText($"Timer: {line.TimerId:N}\nOverall total ticks: {line.TotalTicks}");
                var comment=sheet.Cell(r, 2).CreateComment();comment.AddText(Details(line));comment.Style.Size.Width=420;comment.Style.Size.Height=200;
                r++;
            }
        }
        sheet.Column(1).Style.NumberFormat.Format = "[hh]:mm:ss";
        sheet.Column(2).Style.NumberFormat.Format = "0.0";
        sheet.Columns(1,2).Style.Font.FontName = "Consolas";
        sheet.Columns(1,2).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
        foreach(var row in sheet.RowsUsed().Where(row=>row.Cell(1).IsMerged()))
        {
            var range=sheet.Range(row.RowNumber(),1,row.RowNumber(),4);range.Style.Font.FontName="Calibri";range.Style.Alignment.Horizontal=XLAlignmentHorizontalValues.Left;
        }
        var header = sheet.Range(1, 1, 1, Headers.Length);
        header.Style.Fill.BackgroundColor = XLColor.FromHtml("#182338"); header.Style.Font.FontColor = XLColor.White; header.Style.Font.Bold = true;
        header.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        header.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        // A portrait Letter page with half-inch margins has approximately 100 Calibri character units.
        // Numeric columns are sized once for the largest value; remaining width is split exactly 1:3.
        sheet.Column(1).Width = Math.Max(12, rows.Select(p => Exact(p.TotalTicks).Length + 2d).DefaultIfEmpty(12).Max());
        sheet.Column(2).Width = Math.Max(12, rows.Select(p => p.DailyMinutes.ToString("0.0",CultureInfo.InvariantCulture).Length + 2d).DefaultIfEmpty(12).Max());
        double remaining = Math.Max(40, 100 - sheet.Column(1).Width - sheet.Column(2).Width);
        sheet.Column(3).Width = remaining / 4; sheet.Column(4).Width = remaining * 3 / 4;
        sheet.Range(1,1,Math.Max(1,r-1),4).Style.Alignment.WrapText = true;
        sheet.Range(1,1,Math.Max(1,r-1),4).Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        for (int row = 1; row < r; row++)
        {
            if(sheet.Row(row).CellsUsed().Any(c=>c.IsMerged())){sheet.Row(row).Height=24;continue;}
            double height = 24;
            for (int col = 1; col <= 4; col++)
            {
                string value = sheet.Cell(row,col).GetFormattedString();
                var formatted = new FormattedText(value.Length==0?" ":value,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
                    new Typeface(new FontFamily(col<=2?"Consolas":"Calibri"),FontStyles.Normal,row==1?FontWeights.Bold:FontWeights.Normal,FontStretches.Normal),11*96d/72,Brushes.White,1)
                    {MaxTextWidth=Math.Max(10,sheet.Column(col).Width*7-8)};
                double wrappedHeight=0;
                foreach(string part in value.Split('\n'))
                {
                    var line=new FormattedText(part.Length==0?" ":part,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface(new FontFamily(col<=2?"Consolas":"Calibri"),FontStyles.Normal,row==1?FontWeights.Bold:FontWeights.Normal,FontStretches.Normal),11*96d/72,Brushes.White,1);
                    wrappedHeight+=Math.Max(1,Math.Ceiling(line.WidthIncludingTrailingWhitespace/formatted.MaxTextWidth))*line.Height;
                }
                height=Math.Max(height,Math.Max(formatted.Height,wrappedHeight)*72/96+8);
            }
            sheet.Row(row).Height=Math.Min(409,height);
        }
        sheet.SheetView.FreezeRows(1);
        sheet.PageSetup.PaperSize=XLPaperSize.LetterPaper;sheet.PageSetup.PageOrientation=XLPageOrientation.Portrait;
        sheet.PageSetup.Margins.Left=sheet.PageSetup.Margins.Right=.5;
        sheet.PageSetup.Margins.Top=sheet.PageSetup.Margins.Bottom=.5;
        sheet.PageSetup.PagesWide=1;sheet.PageSetup.PagesTall=0;
        sheet.PageSetup.SetRowsToRepeatAtTop(1,1);sheet.PageSetup.PrintAreas.Add(1,1,Math.Max(1,r-1),4);
        AddSegmentDetails(book, rows);
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".xlsx";
        try { book.SaveAs(temporary); File.Move(temporary,path,true); } finally { if(File.Exists(temporary))File.Delete(temporary); }
    }
    private static void Heading(IXLWorksheet sheet,int row,string text,string color)
    {
        var range=sheet.Range(row,1,row,4).Merge();range.Value=text;
        range.Style.Fill.BackgroundColor=XLColor.FromHtml(color);range.Style.Font.FontColor=XLColor.White;range.Style.Font.Bold=true;
    }
    internal static string Exact(long ticks)
    {
        var time=TimeSpan.FromTicks(ticks);return FormattableString.Invariant($"{(long)time.TotalHours:00}:{time.Minutes:00}:{time.Seconds:00}");
    }
    private static string Details(ExportLine line)
    {
        var text=new StringBuilder(FormattableString.Invariant($"Day: {line.Day.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)}\nExact day ticks: {line.DailyTicks}\n"));
        for(int i=0;i<line.Portions.Count;i++)
        {
            var p=line.Portions[i];string detail=FormattableString.Invariant($"Segment {p.SegmentId:N}: {p.ActualStart:O} to {(p.ActualStop?.ToString("O")??"running snapshot "+p.MeasuredThrough.ToString("O"))}; allocated ticks {p.Ticks}")+(p.ClockAdjusted?"; clock changed, calendar allocation estimated":"")+(p.Recovered?"; recovered":"");
            if(text.Length+detail.Length>30000){text.Append($"\n{line.Portions.Count-i} additional segment(s). Complete start/stop history remains in the app.");break;}
            text.AppendLine(detail);
        }
        return text.ToString();
    }
    private static void Csv(string path,List<ExportLine> rows)
    {
        static string Quote(string value){if(value.Length>0&&"=+-@\t\r".Contains(value[0]))value="'"+value;return "\""+value.Replace("\"","\"\"")+"\"";}
        var text=new StringBuilder();text.AppendLine(string.Join(",",Headers.Select(Quote)));
        foreach(var day in rows.GroupBy(p=>p.Day))
        {
            text.AppendLine(string.Join(",",new[]{day.Key.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),"","",""}.Select(Quote)));
            foreach(var line in day)text.AppendLine(string.Join(",",new[]{Exact(line.TotalTicks),line.DailyMinutes.ToString("0.0",CultureInfo.InvariantCulture),line.Name,line.Description}.Select(Quote)));
        }
        string temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{File.WriteAllText(temporary,text.ToString(),new UTF8Encoding(true));File.Move(temporary,path,true);}finally{if(File.Exists(temporary))File.Delete(temporary);}
    }
}

