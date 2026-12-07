using MDMS.Application;
using Microsoft.Extensions.Caching.Memory;

namespace MDMS.API.Services;

public sealed record StagedMeterRow(int RowNumber, MeterWriteRequest Meter);
public sealed record StagedMeterImport(int UserId, int ZoneId, string FileName,
    IReadOnlyList<StagedMeterRow> ValidRows, IReadOnlyList<CustomerImportValidationError> Errors);

public sealed class MeterImportStagingStore(IMemoryCache cache)
{
    private readonly object _gate = new();

    public Guid Stage(StagedMeterImport import)
    {
        var id = Guid.NewGuid();
        cache.Set(Key(id), import, TimeSpan.FromMinutes(15));
        return id;
    }

    public bool TryConsume(Guid id, int userId, int zoneId, out StagedMeterImport? import)
    {
        lock (_gate)
        {
            if (!cache.TryGetValue(Key(id), out import) || import is null || import.UserId != userId || import.ZoneId != zoneId)
                return false;
            cache.Remove(Key(id));
            return true;
        }
    }

    private static string Key(Guid id) => $"meter-import:{id:N}";
}
