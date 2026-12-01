using ClosedXML.Excel;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using TimersApp.Core;

namespace TimersApp.Desktop;
internal static partial class ExcelExport
{
    private static void AddSegmentDetails(XLWorkbook book, IReadOnlyList<ExportLine> rows)
    {
        var sheet=book.AddWorksheet("Segment details");
        string[] headers=["Segment time", "Daily total (min)", "Timer name", "Timer description", "Date started", "Actual start", "Actual stop", "Status", "Segment ID", "Allocated day"];
        sheet.Style.Font.FontName="Calibri";sheet.Style.Font.FontSize=11;
        for(int c=0;c<headers.Length;c++)sheet.Cell(1,c+1).Value=headers[c];
        sheet.Cell(1,1).CreateComment().AddText("Exact measured time allocated to this segment/day portion. The first sheet contains overall totals; this sheet preserves recorded names, descriptions and system timestamps. All filters match the first sheet. Calendar days use the report's current system time zone.");
        sheet.Cell(1,2).CreateComment().AddText("Daily minutes appear once per timer/day to avoid double counting. All segments are summed before rounding to one decimal; subsequent cells are intentionally blank.");
        var portions=rows.SelectMany(x=>x.Portions).ToArray();
        var collisions=portions.GroupBy(p=>p.SegmentId.ToString("N")[..8]).Where(g=>g.Select(p=>(p.TimerId,p.SegmentId)).Distinct().Count()>1).Select(g=>g.Key).ToHashSet();
        int row=2;
        foreach(var day in rows)
        {
            bool first=true;
            foreach(var p in day.Portions)
            {
                sheet.Cell(row,1).Value=(double)p.Ticks/TimeSpan.TicksPerDay;
                sheet.Cell(row,1).CreateComment().AddText(FormattableString.Invariant($"Exact allocated ticks: {p.Ticks}\nAllocated start: {p.PortionStart:O}\nAllocated stop: {p.PortionStop:O}"));
                if(first){sheet.Cell(row,2).Value=(double)day.DailyMinutes;first=false;}
                sheet.Cell(row,3).Value=p.Name;sheet.Cell(row,4).Value=p.Description;
                sheet.Cell(row,5).Value=p.ActualStart.Date;
                sheet.Cell(row,6).Value=p.ActualStart.DateTime;sheet.Cell(row,6).CreateComment().AddText(p.ActualStart.ToString("O"));
                if(p.ActualStop is {} stop){sheet.Cell(row,7).Value=stop.DateTime;sheet.Cell(row,7).CreateComment().AddText(stop.ToString("O"));}
                string status=p.ActualStop is null?"Running snapshot through "+p.MeasuredThrough.ToString("O"):"Stopped";
                if(p.PortionStart!=p.ActualStart||p.PortionStop!=(p.ActualStop??p.MeasuredThrough))status+="; partial segment";
                if(p.Recovered)status+="; recovered";
                if(p.ClockAdjusted)status+="; clock changed, calendar allocation estimated";
                string shortId=p.SegmentId.ToString("N")[..8];
                if(collisions.Contains(shortId))status+="; short ID collision (full IDs in comment)";
                sheet.Cell(row,8).Value=status;sheet.Cell(row,9).Value=shortId;
                sheet.Cell(row,9).CreateComment().AddText($"Segment: {p.SegmentId:N}\nTimer: {p.TimerId:N}");
                sheet.Cell(row,10).Value=p.Day.ToDateTime(TimeOnly.MinValue);
                row++;
            }
        }
        sheet.Column(1).Style.NumberFormat.Format="[hh]:mm:ss.000";sheet.Column(2).Style.NumberFormat.Format="0.0";
        sheet.Column(5).Style.DateFormat.Format="mmmm d, yyyy";sheet.Columns(6,7).Style.DateFormat.Format="yyyy-mm-dd hh:mm:ss.000";
        sheet.Column(10).Style.DateFormat.Format="yyyy-mm-dd";
        double[] widths=[18,14,22,45,23,26,26,42,14,16];for(int c=0;c<widths.Length;c++)sheet.Column(c+1).Width=widths[c];
        var range=sheet.Range(1,1,Math.Max(1,row-1),headers.Length);range.Style.Alignment.WrapText=true;range.Style.Alignment.Vertical=XLAlignmentVerticalValues.Center;
        var header=sheet.Range(1,1,1,headers.Length);header.Style.Fill.BackgroundColor=XLColor.FromHtml("#182338");header.Style.Font.FontColor=XLColor.White;header.Style.Font.Bold=true;header.Style.Alignment.Horizontal=XLAlignmentHorizontalValues.Center;
        for(int r=1;r<row;r++)
        {
            double height=24;
            for(int c=1;c<=headers.Length;c++)
            {
                string value=sheet.Cell(r,c).GetFormattedString();
                var text=new FormattedText(value.Length==0?" ":value,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
                    new Typeface(new FontFamily("Calibri"),FontStyles.Normal,r==1?FontWeights.Bold:FontWeights.Normal,FontStretches.Normal),11*96d/72,Brushes.White,1){MaxTextWidth=Math.Max(10,widths[c-1]*7-8)};
                height=Math.Max(height,text.Height*72/96+8);
            }
            sheet.Row(r).Height=Math.Min(409,height);
        }
        sheet.SheetView.FreezeRows(1);range.SetAutoFilter();
        sheet.PageSetup.PaperSize=XLPaperSize.LetterPaper;sheet.PageSetup.PageOrientation=XLPageOrientation.Landscape;
        sheet.PageSetup.PagesWide=1;sheet.PageSetup.PagesTall=0;sheet.PageSetup.SetRowsToRepeatAtTop(1,1);sheet.PageSetup.PrintAreas.Add(1,1,Math.Max(1,row-1),headers.Length);
    }
}
