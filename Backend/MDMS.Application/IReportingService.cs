namespace MDMS.Application;

public interface IReportingService
{
    Task<ConsumptionReportResponse> GetConsumptionAsync(string period, DateOnly startDate, DateOnly endDate,
        int? zoneId, int? customerId, int? meterId, CancellationToken ct);
    Task<IReadOnlyList<ZoneMapResponse>> GetEnterpriseMapAsync(CancellationToken ct);
}
