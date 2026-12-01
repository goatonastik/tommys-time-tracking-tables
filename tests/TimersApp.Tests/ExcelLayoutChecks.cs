using ClosedXML.Excel;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Xml.Linq;
using TimersApp.Core;
using TimersApp.Desktop;
using Microsoft.VisualBasic.FileIO;

internal static class ExcelLayoutChecks
{
    internal static void Run(Action<string,Action> test,string artifacts)
    {
        void Check(bool value,string message){if(!value)throw new Exception(message);}
        test("Four-column workbook preserves renamed archived timers, calendar headings and CSV precision",()=>
        {
            var w=new Workspace();var timer=new TimerRecord{Name="Renamed, timer",Description="Current description",Archived=true};w.Timers.Add(timer);w.Timers.Add(new(){Name="Never started"});
            var start=new DateTimeOffset(new DateTime(2026,1,31,12,0,0,DateTimeKind.Local));
            timer.Segments.Add(new(){RunId=Guid.NewGuid(),Name="Old name",Description="Old description",Start=start,End=start.AddSeconds(56.7),ElapsedTicks=TimeSpan.FromSeconds(56.7).Ticks});
            timer.Segments.Add(new(){RunId=timer.RunId,Name="Another old name",Start=start.AddDays(1),End=start.AddDays(1).AddSeconds(3),ElapsedTicks=TimeSpan.FromSeconds(3).Ticks});
            string path=Path.Combine(artifacts,"four-column-calendar.xlsx");ExcelExport.Write(path,w,new(null,null));
            using(var book=new XLWorkbook(path))
            {
                var s=book.Worksheet(1);var data=s.RowsUsed().Where(r=>r.Cell(2).DataType==XLDataType.Number).ToArray();
                Check(data.Length==2&&s.ColumnsUsed().Count()==4,"Expected two timer/day rows and four columns");
                Check(data.All(r=>Math.Abs(r.Cell(1).GetTimeSpan().TotalSeconds-59)<.00001),"Overall retained-run seconds must truncate consistently");
                Check(data[0].Cell(2).GetDouble()==.9&&data[1].Cell(2).GetDouble()==.1,"Daily numeric values must store rounded tenths");
                Check(data.All(r=>r.Cell(3).GetString()==timer.Name&&r.Cell(4).GetString()==timer.Description),"Export must use current metadata after rename");
                foreach(var row in s.RowsUsed().Where(r=>r.Cell(1).IsMerged()))Check(row.Cell(1).Style.Alignment.Horizontal==XLAlignmentHorizontalValues.Left&&row.Cell(1).Style.Font.FontName=="Calibri","Heading style overridden");
                Check(s.RowsUsed().Count(r=>r.Cell(1).GetFormattedString()=="January 2026"||r.Cell(1).GetFormattedString()=="February 2026")==2,"Calendar month grouping missing");
                Check(data[0].Cell(2).GetComment().Text.Contains(start.ToString("O")),"Original timestamp missing");
                Check(Math.Abs(s.Column(4).Width/s.Column(3).Width-3)<.00001,"Saved column split mismatch");
            }
            using(var zip=ZipFile.OpenRead(path))
            {
                using var stream=zip.GetEntry("xl/worksheets/sheet1.xml")!.Open();var xml=XDocument.Load(stream);XNamespace ns="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
                var setup=xml.Root!.Element(ns+"pageSetup")!;Check((string?)setup.Attribute("fitToHeight")=="0"&&((string?)setup.Attribute("fitToWidth")??"1")=="1","Print fit must allow unlimited pages tall");
                Check((string?)xml.Root.Element(ns+"sheetPr")!.Element(ns+"pageSetUpPr")!.Attribute("fitToPage")=="1","Print fit mode missing");
            }
            string csv=Path.ChangeExtension(path,".csv");ExcelExport.Write(csv,w,new(null,null));
            using var parser=new TextFieldParser(csv);parser.SetDelimiters(",");parser.HasFieldsEnclosedInQuotes=true;var records=new List<string[]>();while(!parser.EndOfData)records.Add(parser.ReadFields()!);
            Check(records.All(r=>r.Length==4)&&records.Count==5,"CSV must have four fields, one header, two day headings and two data rows");
            Check(records[2][0]=="00:00:59"&&records[2][1]=="0.9"&&records[2][2]==timer.Name,"CSV precision/name mismatch");
        });
        test("Spreadsheet date grouping stays Gregorian under a Thai Windows culture",()=>
        {
            var old=CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture=CultureInfo.GetCultureInfo("th-TH");var w=new Workspace();var t=new TimerRecord{Name="Culture check"};w.Timers.Add(t);var start=new DateTimeOffset(new DateTime(2026,1,31,12,0,0,DateTimeKind.Local));
                t.Segments.Add(new(){Start=start,End=start.AddMinutes(1),ElapsedTicks=TimeSpan.TicksPerMinute});string path=Path.Combine(artifacts,"invariant-dates.csv");ExcelExport.Write(path,w,new(null,null));
                Check(File.ReadAllText(path).Contains("2026-01-31")&&!File.ReadAllText(path).Contains("2569"),"CSV grouping must retain Gregorian years");
            }
            finally{CultureInfo.CurrentCulture=old;}
        });
        test("Second sheet retains filtered overnight portions, original metadata, offsets and running status",()=>
        {
            var w=new Workspace();var timer=new TimerRecord{Name="Current name",Description="Current description",Archived=true};w.Timers.Add(timer);var other=new TimerRecord{Name=timer.Name};w.Timers.Add(other);
            var start=new DateTimeOffset(new DateTime(2026,1,31,23,59,0,DateTimeKind.Local));var day=DateOnly.FromDateTime(start.AddDays(1).DateTime);
            timer.Segments.Add(new(){Id=Guid.Parse("abcdef01-0000-0000-0000-000000000001"),Name="=Recorded name",Description="Original description",Start=start,End=start.AddMinutes(2),ElapsedTicks=2*TimeSpan.TicksPerMinute,Recovered=true,ClockAdjusted=true});
            timer.Segments.Add(new(){Id=Guid.Parse("abcdef01-0000-0000-0000-000000000002"),Name="Active name",Start=start.AddHours(2),MeasuredThrough=start.AddHours(2).AddSeconds(30),ElapsedTicks=30*TimeSpan.TicksPerSecond});
            other.Segments.Add(new(){Start=start,End=start.AddMinutes(2),ElapsedTicks=2*TimeSpan.TicksPerMinute});
            string path=Path.Combine(artifacts,"segment-detail-filters.xlsx");ExcelExport.Write(path,w,new(day,day,TimerIds:[timer.Id]));
            using(var book=new XLWorkbook(path))
            {
                Check(book.Worksheets.Count==2&&book.Worksheet(1).Name=="Recorded time"&&book.Worksheet(2).Name=="Segment details","Expected summary followed by detail sheet");
                var detail=book.Worksheet(2);Check(detail.ColumnsUsed().Count()==10&&detail.RowsUsed().Count()==3,"Timer/date filters must apply to detail rows");
                Check(detail.Cell(2,1).GetTimeSpan()==TimeSpan.FromMinutes(1)&&detail.Cell(3,1).GetTimeSpan()==TimeSpan.FromSeconds(30),"Exact allocated durations missing");
                Check(detail.Cell(2,2).GetDouble()==1.5&&detail.Cell(3,2).IsEmpty(),"Daily minutes must appear once per timer/day");
                Check(detail.Cell(2,3).GetString()=="=Recorded name"&&!detail.Cell(2,3).HasFormula&&detail.Cell(2,4).GetString()=="Original description","Historical segment metadata must remain literal text");
                Check(detail.Cell(2,6).GetDateTime()==start.DateTime&&detail.Cell(2,6).GetComment().Text==start.ToString("O"),"Original start timestamp/offset lost");
                Check(detail.Cell(2,7).GetDateTime()==start.AddMinutes(2).DateTime&&detail.Cell(3,7).IsEmpty(),"Original stopped/running end timestamps lost");
                Check(detail.Cell(2,8).GetString().Contains("partial segment")&&detail.Cell(2,8).GetString().Contains("recovered")&&detail.Cell(2,8).GetString().Contains("clock changed"),"Segment flags missing");
                Check(detail.Cell(3,8).GetString().Contains("Running snapshot")&&detail.Cell(2,8).GetString().Contains("short ID collision"),"Running/collision status missing");
                Check(detail.Cell(2,9).GetComment().Text.Contains(timer.Segments[0].Id.ToString("N"))&&detail.Cell(2,10).GetDateTime()==day.ToDateTime(TimeOnly.MinValue),"Full IDs or allocation day missing");
            }
            ExcelExport.Write(path,w,new(day,day,IncludeRunning:false,TimerIds:[timer.Id]));using(var book=new XLWorkbook(path))Check(book.Worksheet(2).RowsUsed().Count()==2&&book.Worksheet(2).Cell(2,2).GetDouble()==1,"Running filter must apply equally to both sheets");
            string empty=Path.Combine(artifacts,"empty-two-sheets.xlsx");ExcelExport.Write(empty,new Workspace(),new(null,null));using(var book=new XLWorkbook(empty))Check(book.Worksheets.Count==2&&book.Worksheet(2).RowsUsed().Count()==1,"Empty export must retain both sheet headers");
        });
        test("Busy timer-day comments stay within Excel limits and disclose omitted segment details",()=>
        {
            var w=new Workspace();var timer=new TimerRecord{Name="Busy day"};w.Timers.Add(timer);var start=new DateTimeOffset(new DateTime(2026,1,31,12,0,0,DateTimeKind.Local));
            for(int i=0;i<250;i++)timer.Segments.Add(new(){Start=start.AddSeconds(i*3),End=start.AddSeconds(i*3+2),ElapsedTicks=2*TimeSpan.TicksPerSecond});
            string path=Path.Combine(artifacts,"busy-day.xlsx");ExcelExport.Write(path,w,new(null,null));using var book=new XLWorkbook(path);var cell=book.Worksheet(1).Cell(4,2);
            Check(cell.GetComment().Text.Length<32767&&cell.GetComment().Text.Contains("additional segment(s)"),"Oversized comment must disclose retained in-app details");
            Check(cell.GetDouble()==8.3,"Comment limiting must not alter totals");
            Check(book.Worksheet("Segment details").RowsUsed().Count()==251,"Every segment must remain available on the second sheet despite summary comment limits");
        });
    }
}

