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
[Route("api/imports/customers")]
public sealed class CustomerImportsController(IManagementService management, IAccountWorkflowService workflows,
    CustomerImportStagingStore staging, IConfiguration configuration, ILogger<CustomerImportsController> logger) : ControllerBase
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

        var validRows = new List<CustomerImportRow>();
        var errors = new List<CustomerImportValidationError>();
        var emails = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var customerNumbers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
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
            var required = new[] { "CustomerNumber", "FullName", "Email", "Phone", "Address" };
            if (required.Any(header => !headers.Any(value => string.Equals(value.Trim(), header, StringComparison.OrdinalIgnoreCase))))
                return BadRequest(new ProblemDetails { Title = $"CSV headers must include: {string.Join(", ", required)}." });

            var rowNumber = 1;
            while (await csv.ReadAsync())
            {
                ct.ThrowIfCancellationRequested();
                rowNumber++;
                if (rowNumber > MaximumRows + 1) return BadRequest(new ProblemDetails { Title = "A CSV import can contain at most 1,000 customer rows." });
                var customer = new CustomerWriteRequest(csv.GetField("CustomerNumber")?.Trim() ?? string.Empty,
                    csv.GetField("FullName")?.Trim() ?? string.Empty, csv.GetField("Email")?.Trim() ?? string.Empty,
                    csv.GetField("Phone")?.Trim() ?? string.Empty, csv.GetField("Address")?.Trim() ?? string.Empty, zoneId);
                var validation = new List<ValidationResult>();
                if (!Validator.TryValidateObject(customer, new ValidationContext(customer), validation, validateAllProperties: true))
                {
                    errors.Add(new CustomerImportValidationError(rowNumber, string.Join(" ", validation.Select(x => x.ErrorMessage))));
                    continue;
                }
                if (!emails.Add(customer.Email) || !customerNumbers.Add(customer.CustomerNumber))
                {
                    errors.Add(new CustomerImportValidationError(rowNumber, "Email address and customer number must be unique within the file."));
                    continue;
                }
                var check = await management.ValidateImportedCustomerAsync(customer, ct);
                if (!check.Succeeded)
                {
                    errors.Add(new CustomerImportValidationError(rowNumber, check.Error ?? "Customer row failed validation."));
                    continue;
                }
                validRows.Add(new CustomerImportRow(rowNumber, customer));
            }
        }
        catch (CsvHelperException)
        {
            return BadRequest(new ProblemDetails { Title = "The CSV file could not be parsed. Check its quoting and field values." });
        }

        if (validRows.Count == 0 && errors.Count == 0)
            return BadRequest(new ProblemDetails { Title = "The CSV file has no customer data rows." });

        var staged = new StagedCustomerImport(userId, zoneId, Path.GetFileName(file.FileName), validRows, errors);
        var jobId = staging.Stage(staged);
        return Ok(new
        {
            jobId,
            expiresAt = DateTimeOffset.UtcNow.AddMinutes(15),
            totalRows = validRows.Count + errors.Count,
            validCount = validRows.Count,
            invalidCount = errors.Count,
            rows = errors.Select(x => new { row = x.RowNumber, valid = false, error = (string?)x.Error })
                .Concat(validRows.Select(x => new { row = x.RowNumber, valid = true, error = (string?)null }))
                .OrderBy(x => x.row)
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
        var imported = new List<object>();
        foreach (var row in staged.ValidRows)
        {
            ct.ThrowIfCancellationRequested();
            var result = await management.CreateCustomerAsync(row.Customer, Actor, ct);
            if (!result.Succeeded)
            {
                var error = result.Error ?? "Customer row failed during import.";
                outcomes.Add(new ImportRowOutcome(row.RowNumber, null, ImportRowStatus.Failed, error));
                imported.Add(new { row = row.RowNumber, succeeded = false, error });
                continue;
            }
            var setupEmailSent = await TrySendSetupAsync(result.Value!.UserId, ct);
            outcomes.Add(new ImportRowOutcome(row.RowNumber, result.Value.Customer.Id, ImportRowStatus.Imported, null));
            imported.Add(new { row = row.RowNumber, succeeded = true, customerId = result.Value.Customer.Id, setupEmailSent });
        }
        var jobIdPersisted = await management.RecordCustomerImportAsync(zoneId, Actor, staged.FileName, outcomes, ct);
        return Ok(new
        {
            importJobId = jobIdPersisted,
            importedCount = outcomes.Count(x => x.Status == ImportRowStatus.Imported),
            failedCount = outcomes.Count(x => x.Status != ImportRowStatus.Imported),
            rows = outcomes.OrderBy(x => x.RowNumber)
        });
    }

    private async Task<bool> TrySendSetupAsync(int userId, CancellationToken ct)
    {
        var baseUrl = configuration["Frontend:BaseUrl"];
        if (string.IsNullOrWhiteSpace(baseUrl)) return false;
        try { return await workflows.SendAccountSetupAsync(userId, baseUrl, ct); }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Customer import created an account but its setup message could not be delivered.");
            return false;
        }
    }

    private string Actor => User.FindFirst("name")?.Value ?? User.FindFirst("sub")?.Value ?? "unknown";
}
