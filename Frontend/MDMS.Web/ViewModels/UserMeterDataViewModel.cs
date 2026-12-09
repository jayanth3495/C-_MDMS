namespace MDMS.Web.ViewModels;

/// <summary>End User Meter Data page: the customer's own meters, consumption summaries and reading history.</summary>
public sealed class UserMeterDataViewModel
{
    public IReadOnlyList<UserMeterItemViewModel> Meters { get; set; } = [];
    public int? SelectedMeterId { get; set; }
    public UserMeterItemViewModel? SelectedMeter => Meters.FirstOrDefault(x => x.Id == SelectedMeterId);

    /// <summary>India calendar date the summaries are anchored to.</summary>
    public DateOnly ReferenceDate { get; set; }
    /// <summary>True when the reference date was taken from the meter's latest reading rather than chosen by the user.</summary>
    public bool ReferenceDateFromLatestReading { get; set; }
    public DateTimeOffset? LatestReadingAt { get; set; }

    /// <summary>Selected breakdown period: day, week or month.</summary>
    public string Period { get; set; } = "week";
    public IReadOnlyList<ConsumptionSummaryViewModel> Summaries { get; set; } = [];
    public List<ConsumptionBucketViewModel> Buckets { get; set; } = [];
    public string? ConsumptionError { get; set; }

    public IReadOnlyList<MeterReadingItemViewModel> Readings { get; set; } = [];
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public int TotalCount { get; set; }
    public int TotalPages => PageSize <= 0 ? 1 : Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));
    public string? ReadingsError { get; set; }
    public string? FilterError { get; set; }

    public string? ErrorMessage { get; set; }
    public string? Notice { get; set; }
}

public sealed class UserMeterItemViewModel
{
    public int Id { get; set; }
    public string SerialNumber { get; set; } = string.Empty;
    public string MeterType { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string ZoneName { get; set; } = string.Empty;
    public DateTimeOffset InstalledAt { get; set; }
}

public sealed class ConsumptionSummaryViewModel
{
    public string Period { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public decimal TotalKwh { get; set; }
    public int ReadingCount { get; set; }
    public bool Loaded { get; set; }
}

public sealed class MeterReadingItemViewModel
{
    public int Id { get; set; }
    public DateTimeOffset ReadAt { get; set; }
    public decimal ConsumptionKwh { get; set; }
    public decimal CumulativeKwh { get; set; }
}
