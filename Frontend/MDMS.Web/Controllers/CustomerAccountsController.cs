using System.Text.Json;
using MDMS.Web.Services;
using MDMS.Web.Services.ApiClient;
using MDMS.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.Web.Controllers;

/// <summary>
/// Enterprise Admin customer account management: an account overview and the one-time
/// bulk provisioning workflow. Calls the existing API with the signed-in administrator's
/// own session JWT; the API independently enforces the Enterprise Admin role.
/// </summary>
[Authorize(Roles = "Enterprise Admin")]
public sealed class CustomerAccountsController(MdmsApiClient api) : Controller
{
    private const string ViewPath = "~/Views/Enterprise/CustomerAccounts.cshtml";
    private const int ApiPageSize = 100;
    private const int MaximumPages = 100;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [HttpGet("/enterprise/customer-accounts")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var model = new CustomerAccountsViewModel();
        await LoadAccountsAsync(model, ct);
        return Render(model);
    }

    [HttpPost("/enterprise/customer-accounts/provision"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Provision(CancellationToken ct)
    {
        var model = new CustomerAccountsViewModel();
        var response = await api.WriteJsonAsync(HttpMethod.Post, "/api/users/provision-customers",
            JsonSerializer.SerializeToElement(new { }), ct);

        if (response.Succeeded && response.Body is { ValueKind: JsonValueKind.Object } body)
        {
            var result = body.Deserialize<ProvisioningResultViewModel>(JsonOptions) ?? new ProvisioningResultViewModel();
            // The API names this collection createdCredentials.
            if (body.TryGetProperty("createdCredentials", out var created) && created.ValueKind == JsonValueKind.Array)
                result.Credentials = created.Deserialize<List<ProvisionedCredentialViewModel>>(JsonOptions) ?? [];
            result.CredentialsCsv = CustomerCredentialsCsv.Build(result.Credentials);
            model.Result = result;
        }
        else
        {
            model.ProvisioningError = response.StatusCode switch
            {
                404 => "Customer login provisioning is available only when the API runs in the Development environment.",
                401 => "Your session has expired. Sign in again as an Enterprise Admin and retry.",
                403 => "Only Enterprise Admins can provision customer logins.",
                503 => "The Backend API is unavailable. No accounts were created.",
                _ => response.Error ?? "Provisioning could not be completed. Check the API logs; no credentials were returned."
            };
        }

        await LoadAccountsAsync(model, ct);
        return Render(model);
    }

    private IActionResult Render(CustomerAccountsViewModel model)
    {
        // Temporary passwords may be on this page: forbid caching so they are not
        // kept by the browser or shown again from history.
        Response.Headers.CacheControl = "no-store, no-cache, must-revalidate";
        Response.Headers.Pragma = "no-cache";
        Response.Headers.Expires = "0";
        ViewData["Role"] = "enterprise";
        ViewData["Title"] = "Customer Account Management";
        return View(ViewPath, model);
    }

    /// <summary>Joins customers with their End User Identity accounts. Never reads passwords or hashes.</summary>
    private async Task LoadAccountsAsync(CustomerAccountsViewModel model, CancellationToken ct)
    {
        var customers = await ReadAllAsync<CustomerApiItem>("/api/customers", ct);
        var users = await ReadAllAsync<UserApiItem>("/api/users?role=" + Uri.EscapeDataString("End-user"), ct);
        if (customers is null || users is null)
        {
            model.AccountsError = "The account overview could not be loaded from the API.";
            return;
        }

        var accountsByCustomer = users.Where(x => x.CustomerId.HasValue)
            .GroupBy(x => x.CustomerId!.Value)
            .ToDictionary(g => g.Key, g => g.First());

        model.Accounts = customers.OrderBy(x => x.Id).Select(customer =>
        {
            accountsByCustomer.TryGetValue(customer.Id, out var account);
            return new CustomerAccountRowViewModel
            {
                CustomerId = customer.Id,
                CustomerNumber = customer.CustomerNumber,
                FullName = customer.FullName,
                Email = customer.Email,
                ZoneName = customer.ZoneName,
                CustomerActive = customer.IsActive,
                HasLogin = account is not null,
                AccountActive = account?.IsActive
            };
        }).ToList();
    }

    private async Task<List<T>?> ReadAllAsync<T>(string path, CancellationToken ct)
    {
        var rows = new List<T>();
        var separator = path.Contains('?') ? '&' : '?';
        for (var page = 1; page <= MaximumPages; page++)
        {
            var data = await api.GetAsync($"{path}{separator}page={page}&pageSize={ApiPageSize}", ct);
            if (data is not { ValueKind: JsonValueKind.Object } json ||
                !json.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array)
                return null;
            rows.AddRange(items.Deserialize<List<T>>(JsonOptions) ?? []);
            var total = json.TryGetProperty("totalCount", out var count) && count.TryGetInt32(out var value) ? value : rows.Count;
            if (items.GetArrayLength() == 0 || rows.Count >= total) break;
        }
        return rows;
    }

    private sealed record CustomerApiItem(int Id, string CustomerNumber, string FullName, string Email, string ZoneName, bool IsActive);
    private sealed record UserApiItem(int Id, int? CustomerId, bool IsActive);
}
