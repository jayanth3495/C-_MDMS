using System.IdentityModel.Tokens.Jwt;
using System.Reflection;
using System.Security.Claims;
using MDMS.API.Authentication;
using MDMS.API.Controllers;
using MDMS.Application;
using MDMS.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace MDMS.Tests;

public sealed class CustomerAccountProvisioningTests
{
    private const string SigningKey = "test-only-signing-key-that-is-at-least-32-bytes-long";

    [Fact]
    public void GenerateTemporaryPassword_MeetsIdentityPolicyAndIsUnique()
    {
        var passwords = Enumerable.Range(0, 25)
            .Select(_ => CustomerAccountProvisioningService.GenerateTemporaryPassword())
            .ToList();

        Assert.Equal(25, passwords.Distinct(StringComparer.Ordinal).Count());
        foreach (var password in passwords)
        {
            Assert.True(password.Length >= 12);
            Assert.Contains(password, char.IsUpper);
            Assert.Contains(password, char.IsLower);
            Assert.Contains(password, char.IsDigit);
            Assert.Contains(password, ch => !char.IsLetterOrDigit(ch));
        }
    }

    [Theory]
    [InlineData("customer002@mdms.example", true)]
    [InlineData("user.name+1@domain.co.in", true)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData("not-an-email", false)]
    [InlineData("user@localhost", false)]
    [InlineData("user@.example", false)]
    [InlineData("user@example.", false)]
    public void IsValidEmail_AcceptsValidAddressesAndRejectsInvalidOnes(string email, bool expected)
    {
        Assert.Equal(expected, CustomerAccountProvisioningService.IsValidEmail(email));
    }

    [Fact]
    public void AccessTokenIssuer_IncludesMustChangePasswordClaimOnlyWhenRequired()
    {
        var issuer = new AccessTokenIssuer(Options.Create(new JwtOptions
        {
            Issuer = "mdms-test",
            Audience = "mdms-client-test",
            SigningKey = SigningKey,
            AccessTokenMinutes = 15
        }));

        var (firstLoginToken, _) = issuer.Issue(
            new AuthenticatedUser(5, "Aditi North", "customer002@mdms.example", MdmsRoles.EndUser, 1, 2, MustChangePassword: true));
        var firstLoginClaims = new JwtSecurityTokenHandler().ReadJwtToken(firstLoginToken).Claims.ToList();

        Assert.Equal("true", firstLoginClaims.Single(x => x.Type == MdmsUserClaims.MustChangePassword).Value);
        Assert.Equal("2", firstLoginClaims.Single(x => x.Type == "customer_id").Value);
        Assert.Equal("1", firstLoginClaims.Single(x => x.Type == "zone_id").Value);

        var (normalToken, _) = issuer.Issue(
            new AuthenticatedUser(2, "Aarav North", "customer001@mdms.example", MdmsRoles.EndUser, null, 1, MustChangePassword: false));
        var normalClaims = new JwtSecurityTokenHandler().ReadJwtToken(normalToken).Claims.ToList();

        Assert.DoesNotContain(normalClaims, x => x.Type == MdmsUserClaims.MustChangePassword);
    }

    [Fact]
    public void UsersController_ProvisionCustomers_IsRestrictedToEnterpriseAdmin()
    {
        var method = typeof(UsersController).GetMethod(nameof(UsersController.ProvisionCustomers))!;
        var authorize = method.GetCustomAttribute<AuthorizeAttribute>();

        Assert.NotNull(authorize);
        Assert.Equal(MdmsRoles.EnterpriseAdmin, authorize!.Roles);
    }

    [Fact]
    public async Task UsersController_ProvisionCustomers_ReturnsNotFoundOutsideDevelopment()
    {
        var controller = CreateUsersController("Enterprise Admin");
        var proxy = DispatchProxy.Create<ICustomerAccountProvisioningService, RecordingProvisioningProxy>();
        var env = new TestHostEnvironment(Environments.Production);

        var result = await controller.ProvisionCustomers(proxy, env, CancellationToken.None);

        Assert.IsType<NotFoundResult>(result.Result);
        Assert.False(((RecordingProvisioningProxy)(object)proxy).WasCalled);
    }

    [Fact]
    public async Task UsersController_ProvisionCustomers_InvokesServiceInDevelopment()
    {
        var controller = CreateUsersController("MDMS Administrator");
        var proxy = DispatchProxy.Create<ICustomerAccountProvisioningService, RecordingProvisioningProxy>();
        var recording = (RecordingProvisioningProxy)(object)proxy;
        var env = new TestHostEnvironment(Environments.Development);

        var result = await controller.ProvisionCustomers(proxy, env, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var payload = Assert.IsType<BulkCustomerProvisioningResult>(ok.Value);
        Assert.Equal(48, payload.TotalCustomers);
        Assert.Equal(47, payload.AccountsCreated);
        Assert.Equal(1, payload.ExistingAccountsSkipped);
        Assert.True(recording.WasCalled);
        Assert.Equal("MDMS Administrator", recording.Actor);
    }

    private static UsersController CreateUsersController(string actorName)
    {
        var controller = new UsersController(readService: null!, management: null!);
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim("name", actorName),
                    new Claim(ClaimTypes.Role, MdmsRoles.EnterpriseAdmin)
                ], "unit-test"))
            }
        };
        return controller;
    }

    private sealed class TestHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "MDMS.API";
        public string ContentRootPath { get; set; } = ".";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    public class RecordingProvisioningProxy : DispatchProxy
    {
        public bool WasCalled { get; private set; }
        public string? Actor { get; private set; }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod?.Name != nameof(ICustomerAccountProvisioningService.ProvisionActiveCustomersAsync) || args is null)
                throw new NotSupportedException($"Unexpected call: {targetMethod?.Name}");

            WasCalled = true;
            Actor = (string?)args[0];
            return Task.FromResult(new BulkCustomerProvisioningResult(
                TotalCustomers: 48,
                AccountsCreated: 47,
                ExistingAccountsSkipped: 1,
                InvalidEmailsSkipped: 0,
                Failures: 0,
                MustChangePasswordOnFirstLogin: true,
                EmailDeliveryWarning: "Warning: .example addresses cannot receive real email.",
                CreatedCredentials: [],
                Issues: []));
        }
    }
}
