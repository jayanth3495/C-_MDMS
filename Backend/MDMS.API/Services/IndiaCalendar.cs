namespace MDMS.API.Services;

public static class IndiaCalendar
{
    private static readonly TimeSpan IndiaOffset = TimeSpan.FromMinutes(330);

    public static (DateTimeOffset StartUtc, DateTimeOffset EndExclusiveUtc) ToUtcRange(DateOnly startDate, DateOnly endDate)
    {
        if (endDate < startDate || endDate == DateOnly.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(endDate));

        var localStart = new DateTimeOffset(startDate.ToDateTime(TimeOnly.MinValue), IndiaOffset);
        var localEndExclusive = new DateTimeOffset(endDate.AddDays(1).ToDateTime(TimeOnly.MinValue), IndiaOffset);
        return (localStart.ToUniversalTime(), localEndExclusive.ToUniversalTime());
    }
}
