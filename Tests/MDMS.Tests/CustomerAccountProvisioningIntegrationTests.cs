using System.Net;
using System.Reflection;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using MDMS.API.Controllers;
using MDMS.Application;
using MDMS.Domain;
using MDMS.Infrastructure.Identity;
using MDMS.Infrastructure.Persistence;
using MDMS.Web.Controllers;
using MDMS.Web.Services;
using MDMS.Web.Services.ApiClient;
using MDMS.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace MDMS.Tests;

/// <summary>
/// Runs the real provisioning service against ASP.NET Core Identity (UserManager hashing,
/// roles and claims) on an EF Core in-memory database configured like the API.
/// </summary>
public sealed class CustomerAccountProvisioningIntegrationTests
{
    private const string ExistingPassword = "Existing#Pass2026";

    [Fact]
    public async Task Provisioning_CreatesMissingAccounts_AndPreservesExistingAccount()
    {
        await using var harness = await Harness.CreateAsync();
        var existing = await harness.Users.FindByEmailAsync("c1@mdms.example");
        var originalHash = existing!.PasswordHash;
        var originalStamp = existing.SecurityStamp;

        var result = await harness.ProvisionAsync();

        Assert.Equal(5, result.TotalCustomers);
        Assert.Equal(2, result.AccountsCreated);
        Assert.Equal(1, result.ExistingAccountsSkipped);
        Assert.Equal(1, result.InvalidEmailsSkipped);
        Assert.Equal(0, result.Failures);
        Assert.True(result.MustChangePasswordOnFirstLogin);
        Assert.Equal([2, 3], result.CreatedCredentials.Select(x => x.CustomerId).Order());
        Assert.Contains(result.Issues, x => x.CustomerId == 5 && x.ReasonCode == "InactiveCustomer");
        Assert.Contains(result.Issues, x => x.CustomerId == 4 && x.ReasonCode == "InvalidEmail");

        var reloaded = await harness.ReloadUserAsync(existing.Id);
        Assert.Equal(originalHash, reloaded.PasswordHash);
        Assert.Equal(originalStamp, reloaded.SecurityStamp);
        Assert.True(await harness.Users.CheckPasswordAsync(reloaded, ExistingPassword));
    }

    [Fact]
    public async Task Provisioning_IsRepeatable_AndNeverCreatesDuplicates()
    {
        await using var harness = await Harness.CreateAsync();
        await harness.ProvisionAsync();
        var hashesAfterFirstRun = await harness.Db.Users.AsNoTracking().ToDictionaryAsync(x => x.Id, x => x.PasswordHash);

        var second = await harness.ProvisionAsync();

        Assert.Equal(0, second.AccountsCreated);
        Assert.Equal(3, second.ExistingAccountsSkipped);
        Assert.Empty(second.CreatedCredentials);
        var users = await harness.Db.Users.AsNoTracking().ToListAsync();
        Assert.Equal(hashesAfterFirstRun.Count, users.Count);
        Assert.All(users, user => Assert.Equal(hashesAfterFirstRun[user.Id], user.PasswordHash));
        Assert.Equal(users.Count(x => x.CustomerId.HasValue), users.Where(x => x.CustomerId.HasValue).Select(x => x.CustomerId).Distinct().Count());
        Assert.Equal(users.Count, users.Select(x => x.NormalizedEmail).Distinct().Count());
    }

    [Fact]
    public async Task ProvisionedAccount_HasHashedPassword_EndUserRole_ScopeAndFirstLoginClaim()
    {
        await using var harness = await Harness.CreateAsync();
        var result = await harness.ProvisionAsync();
        var credential = result.CreatedCredentials.Single(x => x.CustomerId == 3);

        var user = await harness.ReloadUserAsync(credential.UserId);
        Assert.Equal("c3@mdms.example", user.Email);
        Assert.Equal(user.Email, user.UserName);
        Assert.Equal(3, user.CustomerId);
        Assert.Equal(2, user.ZoneId); // Customer 3 belongs to zone 2.
        Assert.Equal(2, credential.ZoneId);
        Assert.True(user.IsActive);
        Assert.True(user.EmailConfirmed);

        Assert.False(string.IsNullOrWhiteSpace(user.PasswordHash));
        Assert.NotEqual(credential.TemporaryPassword, user.PasswordHash);
        Assert.DoesNotContain(credential.TemporaryPassword, user.PasswordHash!, StringComparison.Ordinal);
        Assert.True(await harness.Users.CheckPasswordAsync(user, credential.TemporaryPassword));
        Assert.False(await harness.Users.CheckPasswordAsync(user, credential.TemporaryPassword + "x"));

        Assert.Equal([MdmsRoles.EndUser], await harness.Users.GetRolesAsync(user));
        var claims = await harness.Users.GetClaimsAsync(user);
        Assert.Contains(claims, c => c.Type == MdmsUserClaims.MustChangePassword && c.Value == "true");
    }

    [Fact]
    public async Task TemporaryPasswords_AreNotStoredInDatabase_OrWrittenToLogs()
    {
        await using var harness = await Harness.CreateAsync();
        var result = await harness.ProvisionAsync();
        Assert.NotEmpty(result.CreatedCredentials);

        var storedStrings = new List<string?>();
        foreach (var user in await harness.Db.Users.AsNoTracking().ToListAsync())
            storedStrings.AddRange(typeof(ApplicationUser).GetProperties()
                .Where(p => p.PropertyType == typeof(string)).Select(p => (string?)p.GetValue(user)));
        storedStrings.AddRange(await harness.Db.UserClaims.AsNoTracking().Select(x => x.ClaimValue).ToListAsync());
        storedStrings.AddRange(await harness.Db.UserTokens.AsNoTracking().Select(x => x.Value).ToListAsync());
        storedStrings.AddRange(await harness.Db.AuditLogs.AsNoTracking().Select(x => x.Details).ToListAsync());

        Assert.NotEmpty(harness.Logs.Messages);
        foreach (var credential in result.CreatedCredentials)
        {
            Assert.DoesNotContain(storedStrings, value => value?.Contains(credential.TemporaryPassword, StringComparison.Ordinal) == true);
            Assert.DoesNotContain(harness.Logs.Messages, message => message.Contains(credential.TemporaryPassword, StringComparison.Ordinal));
        }
    }

    [Fact]
    public async Task Provisioning_DoesNotLinkAnEmailAlreadyUsedByAnotherAccount()
    {
        await using var harness = await Harness.CreateAsync(async (users, _) =>
        {
            // An administrator already owns customer 2's email address.
            var admin = new ApplicationUser { UserName = "c2@mdms.example", Email = "c2@mdms.example", EmailConfirmed = true, FullName = "Admin", IsActive = true };
            Assert.True((await users.CreateAsync(admin, ExistingPassword)).Succeeded);
        });

        var result = await harness.ProvisionAsync();

        Assert.Equal(1, result.Failures);
        Assert.Contains(result.Issues, x => x.CustomerId == 2 && x.ReasonCode == "DuplicateEmail");
        Assert.DoesNotContain(result.CreatedCredentials, x => x.CustomerId == 2);
        Assert.False(await harness.Db.Users.AnyAsync(x => x.CustomerId == 2));
    }

    [Fact]
    public async Task ProvisionedCustomer_LogsInWithTemporaryPassword_AndMustChangeItFirst()
    {
        await using var harness = await Harness.CreateAsync();
        var credential = (await harness.ProvisionAsync()).CreatedCredentials.Single(x => x.CustomerId == 2);
        var authentication = new IdentityAuthenticationService(harness.Users, harness.Db);
        var workflows = new AccountWorkflowService(harness.Users, new NoEmailService());

        var firstLogin = await authentication.ValidateCredentialsAsync(new LoginRequest(credential.Email, credential.TemporaryPassword), CancellationToken.None);
        Assert.NotNull(firstLogin);
        Assert.Equal(MdmsRoles.EndUser, firstLogin!.Role);
        Assert.Equal(2, firstLogin.CustomerId);
        Assert.True(firstLogin.MustChangePassword);
        Assert.Null(await authentication.ValidateCredentialsAsync(new LoginRequest(credential.Email, "Wrong#Password1"), CancellationToken.None));

        // Reusing the temporary password is rejected while the first-login requirement is pending.
        Assert.False(await workflows.ChangePasswordAsync(credential.UserId, credential.TemporaryPassword, credential.TemporaryPassword));
        Assert.True(await workflows.ChangePasswordAsync(credential.UserId, credential.TemporaryPassword, "Customer#Chosen2026"));

        var user = await harness.ReloadUserAsync(credential.UserId);
        Assert.DoesNotContain(await harness.Users.GetClaimsAsync(user), c => c.Type == MdmsUserClaims.MustChangePassword);
        Assert.Null(await authentication.ValidateCredentialsAsync(new LoginRequest(credential.Email, credential.TemporaryPassword), CancellationToken.None));
        var normalLogin = await authentication.ValidateCredentialsAsync(new LoginRequest(credential.Email, "Customer#Chosen2026"), CancellationToken.None);
        Assert.NotNull(normalLogin);
        Assert.False(normalLogin!.MustChangePassword);
    }

    [Fact]
    public async Task ExistingCustomerLogin_StillWorks_AndDeactivatedAccountsAreRejected()
    {
        await using var harness = await Harness.CreateAsync();
        await harness.ProvisionAsync();
        var authentication = new IdentityAuthenticationService(harness.Users, harness.Db);

        var existing = await authentication.ValidateCredentialsAsync(new LoginRequest("c1@mdms.example", ExistingPassword), CancellationToken.None);
        Assert.NotNull(existing);
        Assert.Equal(1, existing!.CustomerId);
        Assert.False(existing.MustChangePassword);

        var user = await harness.Users.FindByEmailAsync("c1@mdms.example");
        user!.IsActive = false;
        await harness.Users.UpdateAsync(user);
        Assert.Null(await authentication.ValidateCredentialsAsync(new LoginRequest("c1@mdms.example", ExistingPassword), CancellationToken.None));
    }

    [Fact]
    public void TemporaryPasswords_NeverStartWithASpreadsheetFormulaCharacter()
    {
        for (var i = 0; i < 5000; i++)
        {
            var password = CustomerAccountProvisioningService.GenerateTemporaryPassword();
            Assert.True(char.IsLetterOrDigit(password[0]), password);
            Assert.Equal(16, password.Length);
        }
    }

    [Theory]
    [InlineData(MdmsRoles.EnterpriseAdmin, true)]
    [InlineData(MdmsRoles.ZoneAdmin, false)]
    [InlineData(MdmsRoles.EndUser, false)]
    [InlineData(null, false)]
    public async Task ProvisioningEndpoint_AuthorizesOnlyEnterpriseAdmins(string? role, bool expected)
    {
        var authorize = typeof(UsersController).GetMethod(nameof(UsersController.ProvisionCustomers))!
            .GetCustomAttributes<AuthorizeAttribute>()
            .Concat(typeof(UsersController).GetCustomAttributes<AuthorizeAttribute>());
        Assert.Empty(typeof(UsersController).GetMethod(nameof(UsersController.ProvisionCustomers))!.GetCustomAttributes<AllowAnonymousAttribute>());

        var services = new ServiceCollection().AddLogging().AddAuthorization().BuildServiceProvider();
        var policy = await AuthorizationPolicy.CombineAsync(services.GetRequiredService<IAuthorizationPolicyProvider>(), authorize);
        var principal = role is null
            ? new ClaimsPrincipal(new ClaimsIdentity())
            : new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "9"), new Claim("role", role)], "Bearer", "name", "role"));

        var outcome = await services.GetRequiredService<IAuthorizationService>().AuthorizeAsync(principal, policy!);

        Assert.Equal(expected, outcome.Succeeded);
    }

    [Fact]
    public void WebCustomerAccountPages_AreEnterpriseAdminOnly_AndProvisioningIsAntiForgeryProtectedPost()
    {
        var authorize = typeof(CustomerAccountsController).GetCustomAttribute<AuthorizeAttribute>();
        Assert.Equal("Enterprise Admin", authorize?.Roles);
        Assert.Null(typeof(CustomerAccountsController).GetCustomAttribute<AllowAnonymousAttribute>());

        var provision = typeof(CustomerAccountsController).GetMethod(nameof(CustomerAccountsController.Provision))!;
        Assert.NotNull(provision.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
        Assert.NotNull(provision.GetCustomAttribute<HttpPostAttribute>());
        Assert.Null(provision.GetCustomAttribute<HttpGetAttribute>());
        Assert.Null(provision.GetCustomAttribute<AllowAnonymousAttribute>());
    }

    [Fact]
    public void CredentialsCsv_ContainsExpectedColumnsAndExactPasswords()
    {
        var csv = CustomerCredentialsCsv.Build(
        [
            new ProvisionedCredentialViewModel { CustomerId = 2, CustomerNumber = "CUS-0002", FullName = "Asha \"AK\" Kumar", Email = "c2@mdms.example", TemporaryPassword = "Ab3#x=+-@yZ9pq7K" },
            new ProvisionedCredentialViewModel { CustomerId = 3, CustomerNumber = "CUS-0003", FullName = "=HYPERLINK(\"x\")", Email = "c3@mdms.example", TemporaryPassword = "Zq8!mN2_k-Lp4rT6" }
        ]);

        var lines = csv.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal("\"CustomerId\",\"CustomerNumber\",\"CustomerName\",\"Email\",\"TemporaryPassword\"", lines[0]);
        Assert.Equal(3, lines.Length);
        Assert.Equal("\"2\",\"CUS-0002\",\"Asha \"\"AK\"\" Kumar\",\"c2@mdms.example\",\"Ab3#x=+-@yZ9pq7K\"", lines[1]);
        // Formula-like names are neutralised; passwords are kept exactly as generated.
        Assert.Equal("\"3\",\"CUS-0003\",\"'=HYPERLINK(\"\"x\"\")\",\"c3@mdms.example\",\"Zq8!mN2_k-Lp4rT6\"", lines[2]);
    }

    [Fact]
    public async Task WebProvision_ShowsCredentialsOnce_WithoutCachingOrLogging()
    {
        const string password = "Kp7#mQ2!xR9_vL4z";
        var api = new StubApiHandler();
        api.Responses["POST /api/users/provision-customers"] = JsonSerializer.Serialize(new
        {
            totalCustomers = 2, accountsCreated = 1, existingAccountsSkipped = 1, invalidEmailsSkipped = 0, failures = 0,
            mustChangePasswordOnFirstLogin = true, emailDeliveryWarning = "Warning: .mdms.example cannot receive email.",
            createdCredentials = new[] { new { customerId = 2, customerNumber = "CUS-0002", fullName = "Customer Two", email = "c2@mdms.example", zoneId = 1, userId = 7, temporaryPassword = password } },
            issues = Array.Empty<object>()
        });
        api.Responses["GET /api/customers"] = JsonSerializer.Serialize(new
        {
            items = new[]
            {
                new { id = 1, customerNumber = "CUS-0001", fullName = "Customer One", email = "c1@mdms.example", zoneName = "North", isActive = true },
                new { id = 2, customerNumber = "CUS-0002", fullName = "Customer Two", email = "c2@mdms.example", zoneName = "North", isActive = true }
            },
            page = 1, pageSize = 100, totalCount = 2
        });
        api.Responses["GET /api/users"] = JsonSerializer.Serialize(new
        {
            items = new[] { new { id = 2, customerId = 1, isActive = true }, new { id = 7, customerId = 2, isActive = true } },
            page = 1, pageSize = 100, totalCount = 2
        });
        var logs = new CapturingLoggerProvider();
        var controller = CreateWebController(api, logs);

        var view = Assert.IsType<ViewResult>(await controller.Provision(CancellationToken.None));

        var model = Assert.IsType<CustomerAccountsViewModel>(view.Model);
        var credential = Assert.Single(model.Result!.Credentials);
        Assert.Equal(password, credential.TemporaryPassword);
        Assert.Contains(password, model.Result.CredentialsCsv, StringComparison.Ordinal);
        Assert.Equal(1, model.Result.AccountsCreated);
        Assert.All(model.Accounts, row => Assert.Equal("Active", row.AccountStatus));
        Assert.Contains("no-store", controller.Response.Headers.CacheControl.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(logs.Messages, message => message.Contains(password, StringComparison.Ordinal));
        Assert.Contains("POST /api/users/provision-customers", api.Requests);
    }

    [Fact]
    public async Task WebProvision_ExplainsDevelopmentOnlyEndpoint_WhenApiReturnsNotFound()
    {
        var api = new StubApiHandler();
        api.Statuses["POST /api/users/provision-customers"] = HttpStatusCode.NotFound;
        var controller = CreateWebController(api, new CapturingLoggerProvider());

        var view = Assert.IsType<ViewResult>(await controller.Provision(CancellationToken.None));

        var model = Assert.IsType<CustomerAccountsViewModel>(view.Model);
        Assert.Null(model.Result);
        Assert.Contains("Development", model.ProvisioningError, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WebOverview_ShowsCustomersWithoutLoginAsNoLogin()
    {
        var api = new StubApiHandler();
        api.Responses["GET /api/customers"] = JsonSerializer.Serialize(new
        {
            items = new[]
            {
                new { id = 1, customerNumber = "CUS-0001", fullName = "One", email = "c1@mdms.example", zoneName = "North", isActive = true },
                new { id = 2, customerNumber = "CUS-0002", fullName = "Two", email = "c2@mdms.example", zoneName = "South", isActive = true }
            },
            page = 1, pageSize = 100, totalCount = 2
        });
        api.Responses["GET /api/users"] = JsonSerializer.Serialize(new { items = new[] { new { id = 2, customerId = 1, isActive = false } }, page = 1, pageSize = 100, totalCount = 1 });
        var controller = CreateWebController(api, new CapturingLoggerProvider());

        var model = Assert.IsType<CustomerAccountsViewModel>(Assert.IsType<ViewResult>(await controller.Index(CancellationToken.None)).Model);

        Assert.Equal(["Inactive", "No login"], model.Accounts.Select(x => x.AccountStatus));
        Assert.Equal(1, model.WithoutLoginCount);
        Assert.Contains("/api/users?role=End-user&page=1&pageSize=100", api.RequestUris);
    }

    private static CustomerAccountsController CreateWebController(StubApiHandler handler, CapturingLoggerProvider logs)
    {
        var httpContext = new DefaultHttpContext();
        var accessor = new HttpContextAccessor { HttpContext = httpContext };
        var loggerFactory = LoggerFactory.Create(builder => builder.AddProvider(logs).SetMinimumLevel(LogLevel.Trace));
        var client = new MdmsApiClient(new StubHttpClientFactory(handler), loggerFactory.CreateLogger<MdmsApiClient>(), accessor);
        return new CustomerAccountsController(client)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext }
        };
    }

    private sealed class Harness : IAsyncDisposable
    {
        private readonly ServiceProvider _provider;
        private readonly AsyncServiceScope _scope;

        private Harness(ServiceProvider provider, CapturingLoggerProvider logs)
        {
            _provider = provider;
            _scope = provider.CreateAsyncScope();
            Logs = logs;
        }

        public CapturingLoggerProvider Logs { get; }
        public ApplicationDbContext Db => _scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        public UserManager<ApplicationUser> Users => _scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        public static async Task<Harness> CreateAsync(Func<UserManager<ApplicationUser>, ApplicationDbContext, Task>? arrange = null)
        {
            var logs = new CapturingLoggerProvider();
            var services = new ServiceCollection();
            services.AddLogging(builder => builder.AddProvider(logs).SetMinimumLevel(LogLevel.Trace));
            var databaseName = Guid.NewGuid().ToString("N");
            services.AddDbContext<ApplicationDbContext>(options => options.UseInMemoryDatabase(databaseName));
            // Same Identity rules as MDMS.API/Program.cs.
            services.AddIdentityCore<ApplicationUser>(options =>
                {
                    options.User.RequireUniqueEmail = true;
                    options.Password.RequiredLength = 12;
                    options.Password.RequireDigit = true;
                    options.Password.RequireLowercase = true;
                    options.Password.RequireUppercase = true;
                    options.Password.RequireNonAlphanumeric = true;
                })
                .AddRoles<IdentityRole<int>>()
                .AddEntityFrameworkStores<ApplicationDbContext>();
            services.AddScoped<CustomerAccountProvisioningService>();

            var harness = new Harness(services.BuildServiceProvider(), logs);
            await harness.SeedAsync(arrange);
            return harness;
        }

        public Task<BulkCustomerProvisioningResult> ProvisionAsync()
        {
            using var scope = _provider.CreateScope();
            return scope.ServiceProvider.GetRequiredService<CustomerAccountProvisioningService>()
                .ProvisionActiveCustomersAsync("Enterprise Administrator", CancellationToken.None);
        }

        public async Task<ApplicationUser> ReloadUserAsync(int id)
        {
            Db.ChangeTracker.Clear();
            return (await Users.FindByIdAsync(id.ToString(System.Globalization.CultureInfo.InvariantCulture)))!;
        }

        private async Task SeedAsync(Func<UserManager<ApplicationUser>, ApplicationDbContext, Task>? arrange)
        {
            await Db.Database.EnsureCreatedAsync();
            Db.Zones.AddRange(
                new Zone { Id = 1, Name = "North", Code = "N", Region = "North" },
                new Zone { Id = 2, Name = "South", Code = "S", Region = "South" });
            Db.Customers.AddRange(
                NewCustomer(1, 1, "c1@mdms.example"),
                NewCustomer(2, 1, "c2@mdms.example"),
                NewCustomer(3, 2, "c3@mdms.example"),
                NewCustomer(4, 2, "not-an-email"),
                NewCustomer(5, 1, "c5@mdms.example", isActive: false));
            await Db.SaveChangesAsync();

            var roles = _scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<int>>>();
            foreach (var role in new[] { MdmsRoles.EnterpriseAdmin, MdmsRoles.ZoneAdmin, MdmsRoles.EndUser })
                await roles.CreateAsync(new IdentityRole<int>(role));

            // Customer 1 already has an End User login (like CUS-0001).
            var existing = new ApplicationUser
            {
                UserName = "c1@mdms.example", Email = "c1@mdms.example", EmailConfirmed = true,
                FullName = "Customer 1", CustomerId = 1, IsActive = true
            };
            Assert.True((await Users.CreateAsync(existing, ExistingPassword)).Succeeded);
            Assert.True((await Users.AddToRoleAsync(existing, MdmsRoles.EndUser)).Succeeded);

            if (arrange is not null) await arrange(Users, Db);
            Db.ChangeTracker.Clear();
        }

        private static Customer NewCustomer(int id, int zoneId, string email, bool isActive = true) => new()
        {
            Id = id, ZoneId = zoneId, CustomerNumber = $"CUS-{id:0000}", FullName = $"Customer {id}",
            Email = email, Phone = "+91-90000-0000", Address = "Main Road", CreatedAt = DateTimeOffset.UtcNow, IsActive = isActive
        };

        public async ValueTask DisposeAsync()
        {
            await _scope.DisposeAsync();
            await _provider.DisposeAsync();
        }
    }

    private sealed class NoEmailService : IEmailService
    {
        public bool IsConfigured => false;
        public Task SendAsync(string recipient, string subject, string plainTextBody, string htmlBody, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Email is not used by these tests.");
    }

    private sealed class CapturingLoggerProvider : ILoggerProvider
    {
        private readonly List<string> _messages = [];
        public IReadOnlyList<string> Messages { get { lock (_messages) return _messages.ToList(); } }
        public ILogger CreateLogger(string categoryName) => new CapturingLogger(this);
        public void Dispose() { }

        private sealed class CapturingLogger(CapturingLoggerProvider owner) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;
            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                var text = formatter(state, exception) + " " + exception;
                if (state is IEnumerable<KeyValuePair<string, object?>> values)
                    text += " " + string.Join(" ", values.Select(x => $"{x.Key}={x.Value}"));
                lock (owner._messages) owner._messages.Add(text);
            }
        }
    }

    private sealed class StubApiHandler : HttpMessageHandler
    {
        public Dictionary<string, string> Responses { get; } = [];
        public Dictionary<string, HttpStatusCode> Statuses { get; } = [];
        public List<string> Requests { get; } = [];
        public List<string> RequestUris { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var key = $"{request.Method} {request.RequestUri!.AbsolutePath}";
            Requests.Add(key);
            RequestUris.Add(request.RequestUri.PathAndQuery);
            if (Statuses.TryGetValue(key, out var status))
                return Task.FromResult(new HttpResponseMessage(status));
            return Task.FromResult(Responses.TryGetValue(key, out var json)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") }
                : new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }

    private sealed class StubHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false) { BaseAddress = new Uri("http://api.test/") };
    }
}
