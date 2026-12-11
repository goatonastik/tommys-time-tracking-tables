using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using TimersApp.Core;

namespace TimersApp.Desktop;

// Clone the supplied template's real paragraphs, runs and cells. No Word installation is required.
internal static class WordExport
{
    internal static readonly XNamespace W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    internal static Stream DefaultTemplate() => typeof(WordExport).Assembly.GetManifestResourceStream("TimersApp.Desktop.Resources.WordExportDefault.docx")
        ?? throw new InvalidOperationException("The default Word template is missing.");

    internal static void Reset(AppSettings settings)
    {
        settings.WordExportFont = "";
        settings.WordExportFontSize = 0;
    }

    public static void Write(string path, Workspace workspace, ReportOptions options)
    {
        var settings = workspace.Settings;
        string font = (settings.WordExportFont ?? "").Trim();
        double size = settings.WordExportFontSize;
        if (!double.IsFinite(size) || (size != 0 && (size < 6 || size > 72)))
            throw new ArgumentException("Word font size must be 6–72 points, or blank for the template default.");
        if (font.Length > 200 || font.Any(char.IsControl)) throw new ArgumentException("Invalid Word font name.");
        var days = ExportTable.Build(workspace, options, TimeZoneInfo.Local).GroupBy(r => r.Day).ToArray();
        using var template = DefaultTemplate();
        using var source = new ZipArchive(template, ZipArchiveMode.Read);
        XDocument document;
        using (var input = source.GetEntry("word/document.xml")!.Open())
        using (var reader = XmlReader.Create(input, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
            document = XDocument.Load(reader, LoadOptions.PreserveWhitespace);
        var body = document.Root!.Element(W + "body")!;
        var pattern = body.Elements().Where(e => e.Name != W + "sectPr").Select(e => new XElement(e)).ToArray();
        var section = new XElement(body.Element(W + "sectPr")!);
        body.RemoveNodes();
        if (days.Length == 0) AddDay(options.From ?? DateOnly.FromDateTime(DateTime.Today), [], true);
        else foreach (var day in days) AddDay(day.Key, day.ToArray(), false);
        body.Add(section);

        if (font.Length > 0 || size != 0)
        {
            // Include paragraph marks so blank cells use the selected font/size too.
            foreach (var paragraph in body.Descendants(W + "p"))
            {
                var pp = paragraph.Element(W + "pPr");
                if (pp is null) { pp = new XElement(W + "pPr"); paragraph.AddFirst(pp); }
                if (pp.Element(W + "rPr") is null) pp.Add(new XElement(W + "rPr"));
            }
            foreach (var run in body.Descendants(W + "r"))
                if (run.Element(W + "rPr") is null) run.AddFirst(new XElement(W + "rPr"));
            foreach (var properties in body.Descendants(W + "rPr").ToArray())
            {
                if (font.Length > 0)
                {
                    properties.Element(W + "rFonts")?.Remove();
                    SetRunProperty(properties, new XElement(W + "rFonts", new XAttribute(W + "ascii", font), new XAttribute(W + "hAnsi", font), new XAttribute(W + "cs", font), new XAttribute(W + "eastAsia", font)));
                }
                if (size != 0)
                    foreach (string name in new[] { "sz", "szCs" })
                    {
                        properties.Element(W + name)?.Remove();
                        SetRunProperty(properties, new XElement(W + name, new XAttribute(W + "val", Math.Round(size * 2, MidpointRounding.AwayFromZero).ToString(CultureInfo.InvariantCulture))));
                    }
            }
        }
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var file = File.Create(temporary))
            using (var output = new ZipArchive(file, ZipArchiveMode.Create))
                foreach (var entry in source.Entries)
                {
                    using var target = output.CreateEntry(entry.FullName, CompressionLevel.Optimal).Open();
                    if (entry.FullName == "word/document.xml") document.Save(target, SaveOptions.DisableFormatting);
                    else { using var input = entry.Open(); input.CopyTo(target); }
                }
            File.Move(temporary, path, true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }

        void AddDay(DateOnly date, ExportLine[] lines, bool empty)
        {
            var block = pattern.Select(e => new XElement(e)).ToArray();
            var title = block[0];
            if (body.HasElements)
            {
                var pp = title.Element(W + "pPr")!;
                pp.AddFirst(new XElement(W + "pageBreakBefore"));
            }
            foreach (var text in title.Descendants(W + "t"))
                text.Value = text.Value.Replace("DAY,", date.ToString("dddd,", CultureInfo.InvariantCulture)).Replace("DATE", date.ToString("MMMM d, yyyy", CultureInfo.InvariantCulture));
            var table = block.Single(e => e.Name == W + "tbl");
            // Word requires a paragraph after a table. Keep the template's trailing
            // paragraphs, but make their invisible line boxes tiny so a full table
            // cannot strand them on an otherwise blank page before the next day.
            foreach (var spacer in block.Skip(Array.IndexOf(block, table) + 1).Where(e => e.Name == W + "p" && !e.Descendants(W + "t").Any()))
            {
                spacer.Element(W + "pPr")?.Remove();
                spacer.AddFirst(new XElement(W + "pPr",
                    new XElement(W + "spacing", new XAttribute(W + "before", "0"), new XAttribute(W + "after", "0"), new XAttribute(W + "line", "20"), new XAttribute(W + "lineRule", "exact")),
                    new XElement(W + "rPr", new XElement(W + "sz", new XAttribute(W + "val", "2")), new XElement(W + "szCs", new XAttribute(W + "val", "2")))));
            }
            var rows = table.Elements(W + "tr").ToArray();
            var rowPattern = new XElement(rows[1]);
            var header = rows[0];
            var headerProperties = header.Element(W + "trPr");
            if (headerProperties is null) { headerProperties = new XElement(W + "trPr"); header.AddFirst(headerProperties); }
            headerProperties.Add(new XElement(W + "tblHeader"));
            foreach (var row in rows.Skip(1)) row.Remove();
            for (int i = 0; i < Math.Max(rows.Length - 1, lines.Length); i++)
            {
                var row = new XElement(rowPattern);
                var cells = row.Elements(W + "tc").ToArray();
                if (i < lines.Length)
                {
                    var line = lines[i];
                    Fill(cells[0], Math.Round((decimal)line.DailyTicks / TimeSpan.TicksPerHour, 1, MidpointRounding.AwayFromZero).ToString("0.0", CultureInfo.InvariantCulture));
                    Fill(cells[1], line.Name); Fill(cells[2], line.Description);
                }
                else if (i == 0 && empty) Fill(cells[2], "No recorded time matches the selected filters.");
                table.Add(row);
            }
            // Duplicated Office editing IDs are not semantic; remove them from cloned body elements.
            foreach (var attr in block.SelectMany(e => e.DescendantsAndSelf()).Attributes().Where(a => a.Name.LocalName is "paraId" or "textId").ToArray()) attr.Remove();
            body.Add(block);
        }
    }

    private static void SetRunProperty(XElement properties, XElement property)
    {
        string[] order = ["rStyle", "rFonts", "b", "bCs", "i", "iCs", "caps", "smallCaps", "strike", "dstrike", "outline", "shadow", "emboss", "imprint", "noProof", "snapToGrid", "vanish", "webHidden", "color", "spacing", "w", "kern", "position", "sz", "szCs", "highlight", "u", "effect", "bdr", "shd", "fitText", "vertAlign", "rtl", "cs", "em", "lang", "eastAsianLayout", "specVanish", "oMath"];
        int rank = Array.IndexOf(order, property.Name.LocalName);
        var next = properties.Elements().FirstOrDefault(e => Array.IndexOf(order, e.Name.LocalName) > rank);
        if (next is null) properties.Add(property); else next.AddBeforeSelf(property);
    }

    private static void Fill(XElement cell, string value)
    {
        var paragraph = cell.Element(W + "p")!;
        var run = new XElement(W + "r");
        var rp = paragraph.Element(W + "pPr")?.Element(W + "rPr");
        if (rp is not null) run.Add(new XElement(rp));
        var cleanText = new System.Text.StringBuilder();
        foreach (var rune in value.EnumerateRunes())
            if (rune.Value is 9 or 10 or 13 || rune.Value is >= 0x20 and <= 0xD7FF || rune.Value is >= 0xE000 and <= 0xFFFD || rune.Value is >= 0x10000 and <= 0x10FFFF)
                cleanText.Append(rune.ToString());
        string clean = cleanText.ToString();
        var lines = clean.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            if (i > 0) run.Add(new XElement(W + "br"));
            var tabs = lines[i].Split('\t');
            for (int j = 0; j < tabs.Length; j++)
            {
                if (j > 0) run.Add(new XElement(W + "tab"));
                run.Add(new XElement(W + "t", new XAttribute(XNamespace.Xml + "space", "preserve"), tabs[j]));
            }
        }
        paragraph.Add(run);
    }
}
