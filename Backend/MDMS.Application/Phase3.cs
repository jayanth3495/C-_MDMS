using System.ComponentModel.DataAnnotations;
using MDMS.Domain;

namespace MDMS.Application;

/// <summary>Request to generate a fixed-tariff bill.</summary>
public sealed record GenerateBillRequest(
    [Range(1, int.MaxValue)] int MeterId,
    DateTimeOffset PeriodStart,
    DateTimeOffset PeriodEnd);

/// <summary>Request to attempt a mock payment.</summary>
public sealed record MockPaymentRequest(
    [Required, StringLength(30)] string Method,
    [Range(0, 1)] int SimulateSuccess);

/// <summary>A saved payment attempt.</summary>
public sealed record PaymentResponse(int Id, int BillId, string ReferenceNumber, decimal Amount, string Method, PaymentStatus Status, DateTimeOffset AttemptedAt);

/// <summary>Request to evaluate one meter for a high-consumption alert.</summary>
public sealed record EvaluateAlertRequest(
    [Range(1, int.MaxValue)] int MeterId,
    DateTimeOffset PeriodStart,
    DateTimeOffset PeriodEnd);

/// <summary>Request to create a zone-scoped bulk meter command.</summary>
public sealed record BulkCommandRequestDto(
    [Required, MinLength(1)] IReadOnlyList<int> MeterIds,
    MeterCommandType CommandType);

public sealed record BulkCommandItemResponse(Guid Id, int MeterId, string MeterSerialNumber, MeterCommandStatus Status, string? Result, DateTimeOffset? StartedAt, DateTimeOffset? CompletedAt, int AttemptCount);
public sealed record BulkCommandRequestResponse(Guid Id, int ZoneId, MeterCommandType CommandType, DateTimeOffset RequestedAt, IReadOnlyList<BulkCommandItemResponse> Commands);
public sealed record Phase3ZoneDashboardResponse(
    int ZoneId, string ZoneName, int MeterCount, int CustomerCount, int BillsGenerated,
    int PaidBills, int UnpaidBills, int HighConsumptionAlertCount, int BulkCommandRequestCount,
    IReadOnlyList<MeterReadingResponse> RecentMeterActivity,
    IReadOnlyList<AlertResponse> RecentAlerts,
    IReadOnlyList<BillResponse> RecentBills,
    IReadOnlyList<ConsumptionBucketResponse> Consumption);

public interface IPhase3Service
{
    Task<ServiceResult<BillResponse>> GenerateBillAsync(int zoneId, GenerateBillRequest request, CancellationToken ct);
    Task<IReadOnlyList<BillResponse>> GetZoneBillsAsync(int zoneId, CancellationToken ct);
    Task<ServiceResult<PaymentResponse>> MockPaymentAsync(int zoneId, int billId, MockPaymentRequest request, CancellationToken ct);
    Task<IReadOnlyList<PaymentResponse>> GetPaymentHistoryAsync(int zoneId, int billId, CancellationToken ct);
    Task<ServiceResult<PaymentResponse>> MockCustomerPaymentAsync(int customerId, int billId, MockPaymentRequest request, CancellationToken ct);
    Task<ServiceResult<IReadOnlyList<PaymentResponse>>> GetCustomerPaymentHistoryAsync(int customerId, int billId, CancellationToken ct);
    Task<ServiceResult<AlertResponse>> EvaluateAlertAsync(int zoneId, EvaluateAlertRequest request, CancellationToken ct);
    Task<ServiceResult<AlertResponse>> EvaluateCustomerAlertAsync(int customerId, EvaluateAlertRequest request, CancellationToken ct);
    Task<IReadOnlyList<AlertResponse>> GetZoneAlertsAsync(int zoneId, CancellationToken ct);
    Task<ServiceResult<BulkCommandRequestResponse>> CreateBulkCommandsAsync(int zoneId, int userId, BulkCommandRequestDto request, CancellationToken ct);
    Task<ServiceResult<BulkCommandRequestResponse>> GetBulkRequestAsync(int zoneId, Guid requestId, CancellationToken ct);
    Task<ServiceResult<IReadOnlyList<BulkCommandItemResponse>>> GetBulkCommandsAsync(int zoneId, Guid requestId, CancellationToken ct);
    Task<Phase3ZoneDashboardResponse> GetZoneDashboardAsync(int zoneId, DateTimeOffset periodStart, DateTimeOffset periodEnd, CancellationToken ct);
}

public interface IMeterCommandPublisher
{
    Task PublishAsync(Guid commandId, Guid requestId, int meterId, MeterCommandType commandType, CancellationToken ct);
}

public static class Phase3Calculations
{
    public static decimal CalculateConsumption(decimal openingCumulativeKwh, decimal closingCumulativeKwh)
    {
        var consumption = closingCumulativeKwh - openingCumulativeKwh;
        return consumption < 0m ? throw new ArgumentException("Closing reading cannot be lower than opening reading.") : consumption;
    }

    public static decimal CalculateFixedTariffAmount(decimal consumptionKwh, decimal tariffPerKwh) =>
        tariffPerKwh < 0m ? throw new ArgumentException("Tariff cannot be negative.") : decimal.Round(consumptionKwh * tariffPerKwh, 2);

    public static bool IsHighConsumption(decimal consumptionKwh, decimal thresholdKwh) => consumptionKwh > thresholdKwh;
}
