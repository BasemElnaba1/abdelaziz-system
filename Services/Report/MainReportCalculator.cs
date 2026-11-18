namespace HossamFullAuth.Services.Report;

internal readonly record struct MainReportOccupancyInterval(DateTime Start, DateTime End);

internal static class MainReportCalculator
{
    internal static int CalculateVacantDays(
        DateTime fromDate,
        DateTime toDate,
        IEnumerable<MainReportOccupancyInterval> occupancyIntervals)
    {
        var reportStart = fromDate.Date;
        var reportEnd = toDate.Date;
        if (reportStart > reportEnd)
        {
            throw new ArgumentException("The report start date must be on or before its end date.");
        }

        var clipped = occupancyIntervals
            .Select(interval => new MainReportOccupancyInterval(
                interval.Start.Date < reportStart ? reportStart : interval.Start.Date,
                interval.End.Date > reportEnd ? reportEnd : interval.End.Date))
            .Where(interval => interval.Start <= interval.End)
            .OrderBy(interval => interval.Start)
            .ThenBy(interval => interval.End)
            .ToList();

        if (clipped.Count == 0)
        {
            return InclusiveDays(reportStart, reportEnd);
        }

        var occupiedDays = 0;
        var currentStart = clipped[0].Start;
        var currentEnd = clipped[0].End;

        foreach (var interval in clipped.Skip(1))
        {
            if (interval.Start <= currentEnd.AddDays(1))
            {
                if (interval.End > currentEnd)
                {
                    currentEnd = interval.End;
                }

                continue;
            }

            occupiedDays += InclusiveDays(currentStart, currentEnd);
            currentStart = interval.Start;
            currentEnd = interval.End;
        }

        occupiedDays += InclusiveDays(currentStart, currentEnd);
        return InclusiveDays(reportStart, reportEnd) - occupiedDays;
    }

    private static int InclusiveDays(DateTime start, DateTime end) =>
        checked((int)(end - start).TotalDays + 1);
}
