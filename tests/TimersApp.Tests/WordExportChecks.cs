using System.IO;
using System.IO.Compression;
using System.Xml.Linq;
using TimersApp.Core;
using TimersApp.Desktop;

internal static class WordExportChecks
{
    internal static void Run(Action<string, Action> test, string artifacts)
    {
        XNamespace w = WordExport.W;
        void Check(bool ok, string error) { if (!ok) throw new Exception(error); }
        XDocument Read(string path) { using var z = ZipFile.OpenRead(path); using var s = z.GetEntry("word/document.xml")!.Open(); return XDocument.Load(s); }
        test("Word retains template geometry and package parts, daily hour precision, filters and literal Unicode", () =>
        {
            var workspace = new Workspace(); var t = new TimerRecord { Name = "Name <&> 😀", Description = "First line\nSecond\tcolumn\u0001", Archived = true }; workspace.Timers.Add(t);
            var start = new DateTimeOffset(new DateTime(2026, 1, 31, 12, 0, 0, DateTimeKind.Local));
            for (int i = 0; i < 3; i++) t.Segments.Add(new() { Start = start.AddMinutes(i * 5), End = start.AddMinutes(i * 5 + 1), ElapsedTicks = TimeSpan.TicksPerMinute });
            t.Segments.Add(new() { Start = start.AddDays(1), End = start.AddDays(1).AddMinutes(90), ElapsedTicks = 90 * TimeSpan.TicksPerMinute });
            t.Segments.Add(new() { Start = start.AddDays(1).AddHours(3), MeasuredThrough = start.AddDays(1).AddHours(4), ElapsedTicks = TimeSpan.TicksPerHour });
            workspace.Timers.Add(new() { Name = "Excluded", Segments = [new() { Start = start, End = start.AddHours(1), ElapsedTicks = TimeSpan.TicksPerHour }] });
            string path = Path.Combine(artifacts, "word-filtered.docx"); var day = DateOnly.FromDateTime(start.DateTime);
            WordExport.Write(path, workspace, new(day, day, TimerIds: [t.Id])); var doc = Read(path);
            var table = doc.Descendants(w + "tbl").Single(); var rows = table.Elements(w + "tr").ToArray();
            Check(string.Concat(doc.Root!.Element(w + "body")!.Elements(w + "p").First().Descendants(w + "t").Select(t => t.Value)) == "TIME LISTINGS - [Saturday, January 31, 2026]", "Exact daily title missing");
            var section = doc.Descendants(w + "sectPr").Single(); Check((string?)section.Element(w + "pgSz")!.Attribute(w + "w") == "12240" && section.Element(w + "pgMar")!.Attributes().Where(a => new[] { "top", "right", "bottom", "left" }.Contains(a.Name.LocalName)).All(a => a.Value == "1440"), "Letter page geometry changed");
            Check(doc.Root!.Element(w + "body")!.Elements(w + "p").TakeLast(2).All(p => (string?)p.Element(w + "pPr")?.Element(w + "spacing")?.Attribute(w + "line") == "20"), "Invisible trailing spacers must not create blank overflow pages");
            Check(!doc.Descendants(w + "trHeight").Any() && !doc.Descendants(w + "cantSplit").Any(), "Descriptions must grow and split across pages");
            Check(rows.Length == 8 && table.Element(w + "tblGrid")!.Elements().Select(e => (string?)e.Attribute(w + "w")).SequenceEqual(new[] { "2155", "2070", "5125" }), "Template row count/column widths changed");
            Check(rows[1].Descendants(w + "t").First().Value == "0.1", "Round daily sum once to nearest 0.1 hours, midpoint away from zero");
            Check(doc.ToString().Contains("😀") && doc.ToString().Contains("Name &lt;&amp;&gt;") && doc.Descendants(w + "br").Any() && doc.Descendants(w + "tab").Any(), "Literal text, emoji or multiline structure lost");
            Check(!doc.ToString().Contains("Excluded") && !doc.ToString().Contains("February 1"), "Timer/date filtering failed");
            using (var stream = WordExport.DefaultTemplate()) using (var source = new ZipArchive(stream)) using (var actual = ZipFile.OpenRead(path))
            {
            foreach (var entry in source.Entries.Where(e => e.FullName != "word/document.xml"))
            { using var a = entry.Open(); using var b = actual.GetEntry(entry.FullName)!.Open(); using var aa = new MemoryStream(); using var bb = new MemoryStream(); a.CopyTo(aa); b.CopyTo(bb); Check(aa.ToArray().SequenceEqual(bb.ToArray()), "Preserved package part changed: " + entry.FullName); }
            }
            WordExport.Write(path, workspace, new(null, null, IncludeRunning: false, TimerIds: [t.Id])); doc = Read(path);
            Check(doc.Descendants(w + "tbl").Count() == 2 && doc.Descendants(w + "pageBreakBefore").Count() == 1, "Each day requires its own titled page");
            Check(doc.Descendants(w + "tbl").Last().Elements(w + "tr").Skip(1).First().Descendants(w + "t").First().Value == "1.5", "Running filter or decimal hours failed");
        });
        test("Word font preferences persist and reset restores template; invalid options preserve destination", () =>
        {
            var workspace = new Workspace(); workspace.Settings.WordExportFont = "Arial"; workspace.Settings.WordExportFontSize = 14;
            var start = new DateTimeOffset(new DateTime(2026, 12, 11, 12, 0, 0, DateTimeKind.Local));
            workspace.Timers.Add(new() { Name = "Custom font timer", Description = "Filled cells must also use Arial 14.", Segments = [new() { Start = start, End = start.AddHours(1), ElapsedTicks = TimeSpan.TicksPerHour }] });
            var copy = WorkspaceStore.Copy(workspace); Check(copy.Settings.WordExportFont == "Arial" && copy.Settings.WordExportFontSize == 14, "Preferences not persisted");
            string path = Path.Combine(artifacts, "word-custom.docx"); WordExport.Write(path, copy, new(null, null)); var doc = Read(path);
            Check(doc.Descendants(w + "rFonts").All(e => (string?)e.Attribute(w + "ascii") == "Arial") && doc.Descendants(w + "sz").All(e => (string?)e.Attribute(w + "val") == "28"), "Custom font not applied");
            Check(doc.Descendants(w + "r").Where(r => r.Elements(w + "t").Any()).All(r => (string?)r.Element(w + "rPr")?.Element(w + "rFonts")?.Attribute(w + "ascii") == "Arial" && (string?)r.Element(w + "rPr")?.Element(w + "sz")?.Attribute(w + "val") == "28"), "Filled text runs lack the selected font/size");
            WordExport.Reset(copy.Settings); Check(copy.Settings.WordExportFont == "" && copy.Settings.WordExportFontSize == 0, "Reset failed");
            WordExport.Write(Path.Combine(artifacts, "word-reset.docx"), copy, new(null, null)); Check(!Read(Path.Combine(artifacts, "word-reset.docx")).Descendants(w + "rFonts").Any(e => (string?)e.Attribute(w + "ascii") == "Arial"), "Reset retained custom font");
            byte[] before = File.ReadAllBytes(path); copy.Settings.WordExportFontSize = double.NaN;
            try { WordExport.Write(path, copy, new(null, null)); throw new Exception("Invalid size accepted"); } catch (ArgumentException) { }
            Check(before.SequenceEqual(File.ReadAllBytes(path)), "Failure overwrote existing destination");
            copy.Settings.WordExportFontSize = 0;
            using (var locked = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                try { WordExport.Write(path, copy, new(null, null)); throw new Exception("Locked destination accepted"); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
                Check(before.SequenceEqual(File.ReadAllBytes(path)), "Locked replacement changed the old file");
            }
            Check(!Directory.GetFiles(artifacts, "word-custom.docx.*.tmp").Any(), "Failed replacement left a temporary file");
            string empty = Path.Combine(artifacts, "word-empty.docx"); WordExport.Write(empty, new Workspace(), new(null, null));
            Check(Read(empty).Descendants(w + "t").Any(t => t.Value == "No recorded time matches the selected filters."), "Empty export needs an explicit message");
        });
        test("Word sample spans two days with 12 timers and wrapping descriptions", () =>
        {
            var workspace = new Workspace(); var start = new DateTimeOffset(new DateTime(2026, 12, 10, 12, 0, 0, DateTimeKind.Local));
            for (int i = 0; i < 12; i++)
            {
                var t = new TimerRecord { Name = $"Timer {i + 1:00}", Description = i == 0 ? "A multiline description.\nSecond line, with literal <tags> & punctuation." : "Review work and record the completed tasks, decisions, and follow-up items." }; workspace.Timers.Add(t);
                for (int day = 0; day < 2; day++) t.Segments.Add(new() { Start = start.AddDays(day), End = start.AddDays(day).AddMinutes(30 + i * 6), ElapsedTicks = (30 + i * 6) * TimeSpan.TicksPerMinute });
            }
            WordExport.Write(Path.Combine(artifacts, "word-12-timers.docx"), workspace, new(null, null));
            var doc = Read(Path.Combine(artifacts, "word-12-timers.docx")); Check(doc.Descendants(w + "tr").Count() == 26, "Rows missing");
            workspace.Timers[0].Description = string.Join("\n", Enumerable.Range(1, 90).Select(i => $"Long description line {i:00}: verify continuation text wraps and remains visible."));
            WordExport.Write(Path.Combine(artifacts, "word-overflow.docx"), workspace, new(null, null));
            var overflow = Read(Path.Combine(artifacts, "word-overflow.docx")); Check(overflow.Descendants(w + "t").Count(e => e.Value.Contains("Long description line 90")) == 2 && !overflow.Descendants(w + "trHeight").Any() && !overflow.Descendants(w + "cantSplit").Any(), "Overflow text or flexible row flow lost");
            var boundary = new Workspace();
            for (int i = 0; i < 21; i++) boundary.Timers.Add(new() { Name = $"Timer {i + 1:00}", Description = "Single line.", Segments = [new() { Start = start, End = start.AddHours(1), ElapsedTicks = TimeSpan.TicksPerHour }, new() { Start = start.AddDays(1), End = start.AddDays(1).AddHours(1), ElapsedTicks = TimeSpan.TicksPerHour }] });
            WordExport.Write(Path.Combine(artifacts, "word-boundary.docx"), boundary, new(null, null));
            foreach (string file in new[] { "word-filtered.docx", "word-custom.docx", "word-reset.docx", "word-empty.docx", "word-12-timers.docx", "word-overflow.docx", "word-boundary.docx" })
            {
                using var package = DocumentFormat.OpenXml.Packaging.WordprocessingDocument.Open(Path.Combine(artifacts, file), false);
                var errors = new DocumentFormat.OpenXml.Validation.OpenXmlValidator(DocumentFormat.OpenXml.FileFormatVersions.Office2019).Validate(package).ToArray();
                Check(errors.Length == 0, file + " OOXML validation: " + string.Join("; ", errors.Select(e => e.Description).Take(5)));
            }
        });
    }
}
