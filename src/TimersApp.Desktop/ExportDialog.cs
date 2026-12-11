using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using TimersApp.Core;

namespace TimersApp.Desktop;
internal enum ExportMode { All, Today, Range, Custom }
internal static class ExportDialog
{
    internal static ReportOptions Options(ExportMode mode, DateOnly today, string from, string through, Guid[] ids, bool running)
    {
        DateOnly Parse(string text) => DateOnly.ParseExact(text.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var options = mode switch
        {
            ExportMode.Today => new ReportOptions(today, today, IncludeRunning: running),
            ExportMode.Range => new ReportOptions(Parse(from), Parse(through), IncludeRunning: running),
            ExportMode.Custom when ids.Length > 0 => new ReportOptions(null, null, IncludeRunning: running, TimerIds: ids),
            ExportMode.Custom => throw new ArgumentException("Select at least one timer."),
            _ => new ReportOptions(null, null, IncludeRunning: running)
        };
        if (options.From > options.Through) throw new ArgumentException("Start date must be on or before end date.");
        return options;
    }
    public static void Show(MainWindow host)
    {
        Create(host).ShowDialog();
    }
    internal static FormDialog Create(MainWindow host)
    {
        var d = new FormDialog(host, "Export recorded time", 620);
        var pdf = new Button { Content = "Export timers to PDF…", Margin = new Thickness(0,0,0,12) }; d.Fields.Children.Add(pdf); pdf.Click += (_,_) => PdfExportDialog.Show(host,false,d);
        var png = new Button { Content = "Export timers to PNG…", Margin = new Thickness(0,0,0,12) }; d.Fields.Children.Add(png); png.Click += (_,_) => PdfExportDialog.Show(host,true,d);
        d.Label($"Workspace: {host.Engine.Workspace.Name}. Export includes recorded history and archived timers in this workspace.");
        var modes = new WrapPanel(); d.Fields.Children.Add(modes); var selected = ExportMode.All;
        var range = new StackPanel(); var timers = new StackPanel();
        foreach (var (mode, label) in new[] { (ExportMode.All, "Export all"), (ExportMode.Today, "Only today's"), (ExportMode.Range, "Date range"), (ExportMode.Custom, "Custom") })
        {
            var radio = new RadioButton { Content = label, GroupName = "ExportMode", Margin = new Thickness(0, 8, 16, 8), IsChecked = mode == ExportMode.All };
            radio.Checked += (_, _) => { selected = mode; range.Visibility = mode == ExportMode.Range ? Visibility.Visible : Visibility.Collapsed; timers.Visibility = mode == ExportMode.Custom ? Visibility.Visible : Visibility.Collapsed; };
            modes.Children.Add(radio);
        }
        range.Children.Add(new TextBlock { Text = "Inclusive date range (YYYY-MM-DD)" });
        var from = new TextBox { Text = DateTime.Today.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture) }; var through = new TextBox { Text = from.Text }; range.Children.Add(from); range.Children.Add(through);
        System.Windows.Automation.AutomationProperties.SetName(from,"Start date, YYYY-MM-DD");System.Windows.Automation.AutomationProperties.SetName(through,"End date, inclusive, YYYY-MM-DD");
        timers.Children.Add(new TextBlock { Text = "Select timers (Ctrl/Shift selects several)" });
        var choices = host.Engine.Workspace.Timers.Select(t => new Choice(t.Id, t.Name + (t.Archived ? " (archived)" : "") + " · " + t.Id.ToString("N")[..8])).ToArray();
        var list = new ListBox { ItemsSource = choices, SelectionMode = SelectionMode.Extended, Height = 160, Foreground = Brushes.White }; timers.Children.Add(list);
        System.Windows.Automation.AutomationProperties.SetName(list,"Select timers to export");
        range.Visibility = timers.Visibility = Visibility.Collapsed; d.Fields.Children.Add(range); d.Fields.Children.Add(timers);
        var running = d.Check("Include snapshots of currently running timers", true);
        d.Label("Word formatting · defaults match your supplied Time Listings template. Word uses daily hours rounded to 0.1, with one dated table per day.");
        d.Label("Word font (Template default preserves the original Times New Roman)");
        var wordFont = d.Select(new[] { "Template default" }.Concat(Fonts.SystemFontFamilies.Select(f => f.Source).Append(host.Engine.Workspace.Settings.WordExportFont ?? "").Where(f => f.Length > 0).Distinct().OrderBy(f => f)),
            string.IsNullOrEmpty(host.Engine.Workspace.Settings.WordExportFont) ? "Template default" : host.Engine.Workspace.Settings.WordExportFont);
        d.Label("Word font size: 6–72 points, rounded to 0.5 (use a period). Blank uses the template's 12 / 11 point sizes.");
        var wordSize = d.Text(host.Engine.Workspace.Settings.WordExportFontSize == 0 ? "" : host.Engine.Workspace.Settings.WordExportFontSize.ToString(CultureInfo.InvariantCulture));
        var resetWord = new Button { Content = "Reset Word to default", Margin = new Thickness(0,8,0,8) };
        d.Fields.Children.Add(resetWord);
        resetWord.Click += (_,_) => { var settings = host.Engine.Workspace.Settings; bool changed = !string.IsNullOrEmpty(settings.WordExportFont) || settings.WordExportFontSize != 0; WordExport.Reset(settings); wordFont.SelectedItem = "Template default"; wordSize.Text = ""; if (changed) host.ExportSettingsChanged(); };
        d.Label("The first Excel sheet has overall timer time, daily minutes, name and description, grouped by calendar month/day. Segment details on the second sheet retain start/stop timestamps, status and IDs. Both sheets use the same filters; overall totals include days outside the selected range. CSV exports the four-column report only.");
        void Export(bool wordOnly)
        {
            try
            {
                var options = Options(selected, DateOnly.FromDateTime(DateTime.Today), from.Text, through.Text, list.SelectedItems.Cast<Choice>().Select(t => t.Id).ToArray(), running.IsChecked == true);
                string name = string.Concat(host.Engine.Workspace.Name.Select(c => System.IO.Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
                var save = new SaveFileDialog { Filter = wordOnly ? "Word document (*.docx)|*.docx" : "Excel workbook (*.xlsx)|*.xlsx|CSV table (*.csv)|*.csv|Word document (*.docx)|*.docx", FileName = $"{name}-{DateTime.Now.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)}" + (wordOnly ? ".docx" : ".xlsx") };
                if (save.ShowDialog(d) != true) return;
                if (wordOnly && !System.IO.Path.GetExtension(save.FileName).Equals(".docx",StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException("Use a .docx filename for Word export.");
                host.Engine.Checkpoint();
                if (System.IO.Path.GetExtension(save.FileName).Equals(".docx",StringComparison.OrdinalIgnoreCase))
                {
                    if (!double.TryParse(wordSize.Text.Trim().Length == 0 ? "0" : wordSize.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double points) || !double.IsFinite(points) || (points != 0 && (points < 6 || points > 72)))
                        throw new ArgumentException("Word font size must be 6–72 points, or blank for the template default.");
                    var settings = host.Engine.Workspace.Settings;
                    string previousFont = settings.WordExportFont ?? ""; double previousSize = settings.WordExportFontSize;
                    settings.WordExportFont = wordFont.SelectedItem is string font && font != "Template default" ? font : ""; settings.WordExportFontSize = points;
                    try { WordExport.Write(save.FileName, host.Engine.Workspace, options); }
                    catch { settings.WordExportFont = previousFont; settings.WordExportFontSize = previousSize; throw; }
                    if (previousFont != settings.WordExportFont || previousSize != settings.WordExportFontSize) host.ExportSettingsChanged();
                }
                else ExcelExport.Write(save.FileName, host.Engine.Workspace, options);
                d.DialogResult = true;
            }
            catch (Exception ex) { MessageBox.Show(d, ex.Message, "Could not export"); }
        }
        d.Actions(("Export Word…", () => Export(true)), ("Export…", () => Export(false)), ("Cancel", () => d.Close()));
        return d;
    }
    private sealed record Choice(Guid Id, string Name) { public override string ToString() => Name; }
}
