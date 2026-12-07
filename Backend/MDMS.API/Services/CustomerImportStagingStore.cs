using MDMS.Application;
using Microsoft.Extensions.Caching.Memory;

namespace MDMS.API.Services;

public sealed record CustomerImportRow(int RowNumber, CustomerWriteRequest Customer);
public sealed record CustomerImportValidationError(int RowNumber, string Error);
public sealed record StagedCustomerImport(int UserId, int ZoneId, string FileName,
    IReadOnlyList<CustomerImportRow> ValidRows, IReadOnlyList<CustomerImportValidationError> Errors);

public sealed class CustomerImportStagingStore(IMemoryCache cache)
{
    private readonly object _gate = new();

    public Guid Stage(StagedCustomerImport import)
    {
        var id = Guid.NewGuid();
        cache.Set(Key(id), import, TimeSpan.FromMinutes(15));
        return id;
    }

    public bool TryConsume(Guid id, int userId, int zoneId, out StagedCustomerImport? import)
    {
        lock (_gate)
        {
            if (!cache.TryGetValue(Key(id), out import) || import is null) return false;
            if (import.UserId != userId || import.ZoneId != zoneId) return false;
            cache.Remove(Key(id));
            return true;
        }
    }

    private static string Key(Guid id) => $"customer-import:{id:N}";
}
