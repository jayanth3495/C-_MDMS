using System.ComponentModel.DataAnnotations;
using System.Globalization;
using CsvHelper;
using CsvHelper.Configuration;
using MDMS.API.Services;
using MDMS.Application;
using MDMS.Domain;
using MDMS.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

[ApiController]
[Authorize(Roles = MdmsRoles.ZoneAdmin)]
[Route("api/imports/meters")]
public sealed class MeterImportsController(IManagementService management, MeterImportStagingStore staging) : ControllerBase
{
    private const long MaximumFileBytes = 5_242_880;
    private const int MaximumRows = 1_000;

    [HttpPost("preview")]
    [RequestSizeLimit(MaximumFileBytes)]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> Preview([FromForm, Required] IFormFile file, CancellationToken ct)
    {
        if (file is null || file.Length == 0) return BadRequest(new ProblemDetails { Title = "Choose a non-empty CSV file." });
        if (file.Length > MaximumFileBytes) return BadRequest(new ProblemDetails { Title = "The CSV file cannot exceed 5 MB." });
        if (!int.TryParse(User.FindFirst("sub")?.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var userId) ||
            !int.TryParse(User.FindFirst("zone_id")?.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var zoneId)) return Forbid();

        var validRows = new List<StagedMeterRow>();
        var errors = new List<CustomerImportValidationError>();
        var serials = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var reader = new StreamReader(file.OpenReadStream());
            using var csv = new CsvReader(reader, new CsvConfiguration(CultureInfo.InvariantCulture)
            {
                PrepareHeaderForMatch = args => args.Header.Trim().ToLowerInvariant(),
                IgnoreBlankLines = true
            });
            if (!await csv.ReadAsync()) return BadRequest(new ProblemDetails { Title = "The CSV file is empty." });
            csv.ReadHeader();
            var headers = csv.HeaderRecord ?? [];
            var required = new[] { "CustomerNumber", "SerialNumber", "MeterType", "Status", "InstalledAt" };
            if (required.Any(header => !headers.Any(value => string.Equals(value.Trim(), header, StringComparison.OrdinalIgnoreCase))))
                return BadRequest(new ProblemDetails { Title = $"CSV headers must include: {string.Join(", ", required)}." });

            var rowNumber = 1;
            while (await csv.ReadAsync())
            {
                ct.ThrowIfCancellationRequested();
                rowNumber++;
                if (rowNumber > MaximumRows + 1) return BadRequest(new ProblemDetails { Title = "A CSV import can contain at most 1,000 meter rows." });
                var serial = csv.GetField("SerialNumber")?.Trim() ?? string.Empty;
                var customerNumber = csv.GetField("CustomerNumber")?.Trim() ?? string.Empty;
                var meterType = csv.GetField("MeterType")?.Trim() ?? string.Empty;
                if (!serials.Add(serial))
                {
                    errors.Add(new CustomerImportValidationError(rowNumber, "Meter serial number must be unique within the file."));
                    continue;
                }
                if (!Enum.TryParse<MeterStatus>(csv.GetField("Status")?.Trim(), true, out var status) || !Enum.IsDefined(status))
                {
                    errors.Add(new CustomerImportValidationError(rowNumber, "Status must be Active, Inactive or Faulty."));
                    continue;
                }
                if (!DateTimeOffset.TryParse(csv.GetField("InstalledAt"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var installedAt))
                {
                    errors.Add(new CustomerImportValidationError(rowNumber, "InstalledAt must be a valid ISO date or timestamp."));
                    continue;
                }
                var draft = new MeterWriteRequest(1, serial, meterType, status, installedAt);
                var validation = new List<ValidationResult>();
                if (!Validator.TryValidateObject(draft, new ValidationContext(draft), validation, validateAllProperties: true) || string.IsNullOrWhiteSpace(customerNumber))
                {
                    var messages = validation.Select(x => x.ErrorMessage).ToList();
                    if (string.IsNullOrWhiteSpace(customerNumber)) messages.Add("CustomerNumber is required.");
                    errors.Add(new CustomerImportValidationError(rowNumber, string.Join(" ", messages)));
                    continue;
                }
                var owner = await management.ValidateImportedMeterAsync(zoneId, customerNumber, draft, ct);
                if (!owner.Succeeded)
                {
                    errors.Add(new CustomerImportValidationError(rowNumber, owner.Error ?? "Meter row failed validation."));
                    continue;
                }
                validRows.Add(new StagedMeterRow(rowNumber, draft with { CustomerId = owner.Value }));
            }
        }
        catch (CsvHelperException)
        {
            return BadRequest(new ProblemDetails { Title = "The CSV file could not be parsed. Check its quoting and field values." });
        }
        if (validRows.Count == 0 && errors.Count == 0) return BadRequest(new ProblemDetails { Title = "The CSV file has no meter data rows." });

        var staged = new StagedMeterImport(userId, zoneId, Path.GetFileName(file.FileName), validRows, errors);
        var jobId = staging.Stage(staged);
        return Ok(new
        {
            jobId, expiresAt = DateTimeOffset.UtcNow.AddMinutes(15), totalRows = validRows.Count + errors.Count,
            validCount = validRows.Count, invalidCount = errors.Count,
            rows = errors.Select(x => new { row = x.RowNumber, valid = false, error = (string?)x.Error })
                .Concat(validRows.Select(x => new { row = x.RowNumber, valid = true, error = (string?)null })).OrderBy(x => x.row)
        });
    }

    [HttpPost("{jobId:guid}/commit")]
    public async Task<IActionResult> Commit(Guid jobId, CancellationToken ct)
    {
        if (!int.TryParse(User.FindFirst("sub")?.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var userId) ||
            !int.TryParse(User.FindFirst("zone_id")?.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var zoneId)) return Forbid();
        if (!staging.TryConsume(jobId, userId, zoneId, out var staged) || staged is null)
            return StatusCode(StatusCodes.Status410Gone, new ProblemDetails { Title = "This import preview expired or has already been committed. Upload the file again." });

        var outcomes = staged.Errors.Select(x => new ImportRowOutcome(x.RowNumber, null, ImportRowStatus.Invalid, x.Error)).ToList();
        foreach (var row in staged.ValidRows)
        {
            ct.ThrowIfCancellationRequested();
            var result = await management.CreateMeterAsync(row.Meter, Actor, ct);
            outcomes.Add(result.Succeeded
                ? new ImportRowOutcome(row.RowNumber, null, ImportRowStatus.Imported, null, result.Value!.Id)
                : new ImportRowOutcome(row.RowNumber, null, ImportRowStatus.Failed, result.Error ?? "Meter row failed during import."));
        }
        var persistedJobId = await management.RecordMeterImportAsync(zoneId, Actor, staged.FileName, outcomes, ct);
        return Ok(new { importJobId = persistedJobId, importedCount = outcomes.Count(x => x.Status == ImportRowStatus.Imported),
            failedCount = outcomes.Count(x => x.Status != ImportRowStatus.Imported), rows = outcomes.OrderBy(x => x.RowNumber) });
    }

    private string Actor => User.FindFirst("name")?.Value ?? User.FindFirst("sub")?.Value ?? "unknown";
}
