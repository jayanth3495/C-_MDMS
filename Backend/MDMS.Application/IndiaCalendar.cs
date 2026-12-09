namespace MDMS.Application;

/// <summary>
/// Calendar helpers for Indian Standard Time (UTC+05:30), the business time zone used by
/// consumption reports. Keeps date filters and dashboard totals on the same day boundaries.
/// </summary>
public static class IndiaCalendar
{
    public static readonly TimeSpan Offset = TimeSpan.FromMinutes(330);

    /// <summary>The current calendar date in India.</summary>
    public static DateOnly Today(DateTimeOffset utcNow) => ToLocalDate(utcNow);

    /// <summary>The Indian calendar date on which an instant falls.</summary>
    public static DateOnly ToLocalDate(DateTimeOffset instant) => DateOnly.FromDateTime(instant.ToOffset(Offset).DateTime);

    /// <summary>
    /// Converts an inclusive Indian calendar-date range to a UTC half-open interval
    /// [start, endExclusive). PostgreSQL timestamptz parameters must be UTC.
    /// </summary>
    public static (DateTimeOffset StartUtc, DateTimeOffset EndExclusiveUtc) ToUtcRange(DateOnly from, DateOnly to) =>
        (new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue), Offset).ToUniversalTime(),
         new DateTimeOffset(to.AddDays(1).ToDateTime(TimeOnly.MinValue), Offset).ToUniversalTime());
}
