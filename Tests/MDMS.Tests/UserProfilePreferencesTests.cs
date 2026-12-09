using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Text;
using System.Text.Json;
using MDMS.Web.Controllers;
using MDMS.Web.Services.ApiClient;
using MDMS.Web.ViewModels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;

namespace MDMS.Tests;

public sealed class UserProfilePreferencesTests
{
    [Fact]
    public async Task UpdatePreferences_ReloadsCompleteProfileAndBindsOnlyPreferenceFields()
    {
        var calls = new List<string>();
        string? preferencesRequest = null;
        var handler = new StubHandler(async (request, cancellationToken) =>
        {
            var path = request.RequestUri!.AbsolutePath;
            calls.Add($"{request.Method} {path}");

            if (request.Method == HttpMethod.Put && path == "/api/settings/preferences")
            {
                preferencesRequest = await request.Content!.ReadAsStringAsync(cancellationToken);
                return new HttpResponseMessage(HttpStatusCode.NoContent);
            }

            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal("/api/settings/profile", path);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """{"user":{"fullName":"Ada Lovelace","email":"ada@example.test"},"phone":"+1234567890","address":"42 Main Street","emailNotificationsEnabled":false,"smsNotificationsEnabled":true}""",
                    Encoding.UTF8,
                    "application/json")
            };
        });
        using var httpClient = new HttpClient(handler) { BaseAddress = new Uri("http://mdms.test/") };
        var accessor = new HttpContextAccessor { HttpContext = new DefaultHttpContext() };
        var api = new MdmsApiClient(new SingleClientFactory(httpClient), NullLogger<MdmsApiClient>.Instance, accessor);
        var controller = new UserController(api)
        {
            ControllerContext = new ControllerContext { HttpContext = accessor.HttpContext! }
        };

        var preferences = new NotificationPreferencesViewModel
        {
            EmailNotificationsEnabled = false,
            SmsNotificationsEnabled = true
        };
        var validationResults = new List<ValidationResult>();
        Assert.True(Validator.TryValidateObject(
            preferences,
            new ValidationContext(preferences),
            validationResults,
            validateAllProperties: true));

        var result = await controller.UpdatePreferences(preferences, CancellationToken.None);

        var view = Assert.IsType<ViewResult>(result);
        Assert.Equal("ProfileSettings", view.ViewName);
        var profile = Assert.IsType<ProfileSettingsViewModel>(view.Model);
        Assert.Equal("Ada Lovelace", profile.FullName);
        Assert.Equal("ada@example.test", profile.Email);
        Assert.Equal("+1234567890", profile.Phone);
        Assert.Equal("42 Main Street", profile.Address);
        Assert.False(profile.EmailNotificationsEnabled);
        Assert.True(profile.SmsNotificationsEnabled);
        Assert.Equal("Notification preferences updated.", profile.Message);
        Assert.Equal(new[] { "PUT /api/settings/preferences", "GET /api/settings/profile" }, calls);
        Assert.NotNull(preferencesRequest);

        using var requestDocument = JsonDocument.Parse(preferencesRequest!);
        var preferenceFields = requestDocument.RootElement.EnumerateObject().Select(property => property.Name).ToArray();
        Assert.Equal(2, preferenceFields.Length);
        Assert.Contains("emailNotificationsEnabled", preferenceFields);
        Assert.Contains("smsNotificationsEnabled", preferenceFields);
        Assert.DoesNotContain(nameof(ProfileSettingsViewModel.FullName), controller.ModelState.Keys);
        Assert.DoesNotContain(nameof(ProfileSettingsViewModel.Phone), controller.ModelState.Keys);
    }

    private sealed class SingleClientFactory(HttpClient client) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => client;
    }

    private sealed class StubHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) => send(request, cancellationToken);
    }
}
