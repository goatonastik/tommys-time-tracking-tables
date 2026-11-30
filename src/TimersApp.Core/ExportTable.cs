namespace TimersApp.Core;

public sealed record ExportLine(DateOnly Day, Guid TimerId, string Name, string Description,
    long TotalTicks, long DailyTicks, IReadOnlyList<ReportRow> Portions)
{
    public decimal DailyMinutes => Math.Round((decimal)DailyTicks / TimeSpan.TicksPerMinute, 1, MidpointRounding.AwayFromZero);
}

public static class ExportTable
{
    public static List<ExportLine> Build(Workspace workspace, ReportOptions options, TimeZoneInfo zone)
    {
        var timers = workspace.Timers.ToDictionary(t => t.Id);
        var totals = workspace.Timers.Where(t => (options.TimerId is null || t.Id == options.TimerId) && (options.TimerIds is null || options.TimerIds.Contains(t.Id)))
            .ToDictionary(t => t.Id, t => t.Segments.Where(s => s.End is not null || options.IncludeRunning).Sum(s => s.ElapsedTicks));
        return Reports.Build(workspace, options, zone).GroupBy(p => (p.TimerId, p.Day))
            .Select(g =>
            {
                var timer = timers[g.Key.TimerId];
                return new ExportLine(g.Key.Day, timer.Id, timer.Name, timer.Description,
                    totals[timer.Id],
                    g.Sum(p => p.Ticks), g.OrderBy(p => p.PortionStart).ToArray());
            }).OrderBy(p => p.Day).ThenBy(p => p.Name).ThenBy(p => p.TimerId).ToList();
    }
}
