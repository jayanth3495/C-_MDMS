using System.Net;
using System.Text;
using System.Text.Json;
using MDMS.Application;
using MDMS.Domain;
using MDMS.Infrastructure.Identity;
using MDMS.Infrastructure.Persistence;
using MDMS.Web.Controllers;
using MDMS.Web.Services.ApiClient;
using MDMS.Web.ViewModels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace MDMS.Tests;

/// <summary>End User profile: full name, email and phone are read-only; address stays editable.</summary>
public sealed class EndUserProfileReadOnlyTests
{
    private const string StoredName = "Customer One";
    private const string StoredPhone = "+91 90000 00001";
    private const string StoredAddress = "Main Road";

    [Fact]
    public async Task EndUser_CannotChangeFullName()
    {
        await using var h = await Harness.CreateAsync();

        var result = await h.Service.UpdateProfileAsync(h.EndUserId, new ProfileWriteRequest("Someone Else", StoredPhone, "New Street"), "c1", CancellationToken.None);

        Assert.True(result.Forbidden);
        await h.AssertCustomerUnchangedAsync();
    }

    [Fact]
    public async Task EndUser_CannotChangePhone()
    {
        await using var h = await Harness.CreateAsync();

        var result = await h.Service.UpdateProfileAsync(h.EndUserId, new ProfileWriteRequest(StoredName, "+91 99999 99999", "New Street"), "c1", CancellationToken.None);

        Assert.True(result.Forbidden);
        await h.AssertCustomerUnchangedAsync();
    }

    [Theory]
    [InlineData(StoredPhone)]
    [InlineData(null)]
    public async Task EndUser_CanStillChangeAddress(string? phone)
    {
        await using var h = await Harness.CreateAsync();

        var result = await h.Service.UpdateProfileAsync(h.EndUserId, new ProfileWriteRequest(StoredName, phone, "  42 New Street  "), "c1", CancellationToken.None);

        Assert.True(result.Succeeded);
        h.Db.ChangeTracker.Clear();
        var customer = await h.Db.Customers.SingleAsync(x => x.Id == 1);
        Assert.Equal("42 New Street", customer.Address);
        Assert.Equal(StoredName, customer.FullName);
        Assert.Equal(StoredPhone, customer.Phone);
        Assert.Equal(StoredName, (await h.Db.Users.SingleAsync(x => x.Id == h.EndUserId)).FullName);
    }

    [Fact]
    public async Task Admin_CanStillChangeOwnFullName()
    {
        await using var h = await Harness.CreateAsync();

        var result = await h.Service.UpdateProfileAsync(h.AdminId, new ProfileWriteRequest("Renamed Admin", null, null), "admin", CancellationToken.None);

        Assert.True(result.Succeeded);
        h.Db.ChangeTracker.Clear();
        Assert.Equal("Renamed Admin", (await h.Db.Users.SingleAsync(x => x.Id == h.AdminId)).FullName);
    }

    [Fact]
    public async Task WebUpdateProfile_SendsStoredNameAndPhone_IgnoringPostedValues()
    {
        var api = new RecordingApiHandler();
        var controller = CreateUserController(api);
        var posted = new ProfileSettingsViewModel { FullName = "Tampered Name", Phone = "000", Address = "42 New Street" };

        var view = Assert.IsType<ViewResult>(await controller.UpdateProfile(posted, CancellationToken.None));

        using var body = JsonDocument.Parse(api.ProfilePutBody!);
        Assert.Equal(StoredName, body.RootElement.GetProperty("fullName").GetString());
        Assert.Equal(StoredPhone, body.RootElement.GetProperty("phone").GetString());
        Assert.Equal("42 New Street", body.RootElement.GetProperty("address").GetString());
        var model = Assert.IsType<ProfileSettingsViewModel>(view.Model);
        Assert.Equal(StoredName, model.FullName);
        Assert.Equal(StoredPhone, model.Phone);
        Assert.Equal("c1@mdms.example", model.Email);
        Assert.Equal("Profile updated.", model.Message);
    }

    private static UserController CreateUserController(RecordingApiHandler handler)
    {
        var httpContext = new DefaultHttpContext();
        var client = new MdmsApiClient(new SingleClientFactory(handler), NullLogger<MdmsApiClient>.Instance,
            new HttpContextAccessor { HttpContext = httpContext });
        return new UserController(client) { ControllerContext = new ControllerContext { HttpContext = httpContext } };
    }

    private sealed class RecordingApiHandler : HttpMessageHandler
    {
        public string? ProfilePutBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Method == HttpMethod.Put && request.RequestUri!.AbsolutePath == "/api/settings/profile")
            {
                ProfilePutBody = await request.Content!.ReadAsStringAsync(cancellationToken);
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}", Encoding.UTF8, "application/json") };
            }
            var profile = JsonSerializer.Serialize(new
            {
                user = new { id = 2, fullName = StoredName, email = "c1@mdms.example", role = "End-user", customerId = 1 },
                phone = StoredPhone,
                address = StoredAddress,
                emailNotificationsEnabled = true,
                smsNotificationsEnabled = false
            });
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(profile, Encoding.UTF8, "application/json") };
        }
    }

    private sealed class SingleClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false) { BaseAddress = new Uri("http://api.test/") };
    }

    private sealed class Harness : IAsyncDisposable
    {
        private readonly ServiceProvider _provider;
        private readonly AsyncServiceScope _scope;

        private Harness(ServiceProvider provider)
        {
            _provider = provider;
            _scope = provider.CreateAsyncScope();
            // ManagementService is internal to MDMS.Infrastructure; create it through its public interface.
            var type = typeof(ApplicationDbContext).Assembly.GetType("MDMS.Infrastructure.Services.ManagementService", throwOnError: true)!;
            Service = (IManagementService)ActivatorUtilities.CreateInstance(_scope.ServiceProvider, type);
        }

        public IManagementService Service { get; }
        public ApplicationDbContext Db => _scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        public int EndUserId { get; private set; }
        public int AdminId { get; private set; }

        public static async Task<Harness> CreateAsync()
        {
            var services = new ServiceCollection();
            services.AddLogging();
            var databaseName = Guid.NewGuid().ToString("N");
            services.AddDbContext<ApplicationDbContext>(options => options.UseInMemoryDatabase(databaseName));
            services.AddIdentityCore<ApplicationUser>(options => options.User.RequireUniqueEmail = true)
                .AddRoles<IdentityRole<int>>()
                .AddEntityFrameworkStores<ApplicationDbContext>();
            var harness = new Harness(services.BuildServiceProvider());
            await harness.SeedAsync();
            return harness;
        }

        public async Task AssertCustomerUnchangedAsync()
        {
            Db.ChangeTracker.Clear();
            var customer = await Db.Customers.SingleAsync(x => x.Id == 1);
            Assert.Equal(StoredName, customer.FullName);
            Assert.Equal(StoredPhone, customer.Phone);
            Assert.Equal(StoredAddress, customer.Address);
            Assert.Equal(StoredName, (await Db.Users.SingleAsync(x => x.Id == EndUserId)).FullName);
            Assert.Empty(await Db.AuditLogs.ToListAsync());
        }

        private async Task SeedAsync()
        {
            Db.Zones.Add(new Zone { Id = 1, Name = "North", Code = "N", Region = "North" });
            Db.Customers.Add(new Customer
            {
                Id = 1, ZoneId = 1, CustomerNumber = "CUS-0001", FullName = StoredName, Email = "c1@mdms.example",
                Phone = StoredPhone, Address = StoredAddress, CreatedAt = DateTimeOffset.UtcNow
            });
            await Db.SaveChangesAsync();
            var users = _scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var endUser = new ApplicationUser { UserName = "c1@mdms.example", Email = "c1@mdms.example", FullName = StoredName, CustomerId = 1, IsActive = true };
            var admin = new ApplicationUser { UserName = "admin@mdms.example", Email = "admin@mdms.example", FullName = "Enterprise Admin", IsActive = true };
            Assert.True((await users.CreateAsync(endUser)).Succeeded);
            Assert.True((await users.CreateAsync(admin)).Succeeded);
            EndUserId = endUser.Id;
            AdminId = admin.Id;
            Db.ChangeTracker.Clear();
        }

        public async ValueTask DisposeAsync()
        {
            await _scope.DisposeAsync();
            await _provider.DisposeAsync();
        }
    }
}
