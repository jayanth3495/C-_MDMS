using MDMS.Infrastructure;
using MDMS.Application;
using MDMS.Infrastructure.Identity;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using System.Text.Json.Serialization;
using MDMS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using MDMS.API.Authentication;
using MDMS.API.Services;

var builder = WebApplication.CreateBuilder(args);
// Keep local API diagnostics in the VS Code terminal. The Windows Event Log
// provider can throw when a non-elevated developer process writes warnings.
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.AddDebug();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddOptions<MDMS.Application.BillingOptions>()
    .Bind(builder.Configuration.GetSection(MDMS.Application.BillingOptions.SectionName))
    .Validate(options => options.TariffPerKwh is > 0 and <= 99999999.9999m,
        "Billing:TariffPerKwh must be positive and fit the configured numeric precision.")
    .ValidateOnStart();
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<CustomerImportStagingStore>();
builder.Services.AddSingleton<MeterImportStagingStore>();
var jwtSection = builder.Configuration.GetSection(JwtOptions.SectionName);
builder.Services.AddOptions<JwtOptions>()
    .Bind(jwtSection)
    .Validate(options => !string.IsNullOrWhiteSpace(options.Issuer) &&
        !string.IsNullOrWhiteSpace(options.Audience) &&
        Encoding.UTF8.GetByteCount(options.SigningKey) >= 32 &&
        options.AccessTokenMinutes is >= 5 and <= 60,
        "JWT configuration requires Issuer, Audience, a signing key of at least 32 bytes, and a 5–60 minute lifetime.")
    .ValidateOnStart();
builder.Services.AddScoped<AccessTokenIssuer>();
builder.Services.AddIdentityCore<ApplicationUser>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 12;
        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireNonAlphanumeric = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        options.Lockout.AllowedForNewUsers = true;
    })
    .AddRoles<IdentityRole<int>>()
    .AddSignInManager()
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();
builder.Services.Configure<DataProtectionTokenProviderOptions>(options => options.TokenLifespan = TimeSpan.FromHours(2));
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtSection["Issuer"],
            ValidateAudience = true,
            ValidAudience = jwtSection["Audience"],
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSection["SigningKey"] ?? string.Empty)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = "name",
            RoleClaimType = "role"
        };
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var subject = context.Principal?.FindFirst("sub")?.Value;
                if (!int.TryParse(subject, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var userId))
                {
                    context.Fail("The access token subject is invalid.");
                    return;
                }

                var users = context.HttpContext.RequestServices.GetRequiredService<UserManager<ApplicationUser>>();
                var user = await users.FindByIdAsync(userId.ToString(System.Globalization.CultureInfo.InvariantCulture));
                var db = context.HttpContext.RequestServices.GetRequiredService<ApplicationDbContext>();
                var roleClaim = context.Principal?.FindFirst("role")?.Value;
                var roles = user is null ? [] : await users.GetRolesAsync(user);
                if (user is null || !user.IsActive || roleClaim is null || !roles.Contains(roleClaim, StringComparer.Ordinal) ||
                    !string.Equals(context.Principal?.FindFirst("zone_id")?.Value, user.ZoneId?.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal) ||
                    !string.Equals(context.Principal?.FindFirst("customer_id")?.Value, user.CustomerId?.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal))
                {
                    context.Fail("The account is inactive or its access scope has changed.");
                    return;
                }
                if (user.ZoneId is int zoneId && !await db.Zones.AnyAsync(x => x.Id == zoneId && x.IsActive) ||
                    user.CustomerId is int customerId && !await db.Customers.AnyAsync(x => x.Id == customerId && x.IsActive && x.Zone!.IsActive))
                    context.Fail("The account's assigned zone or customer is inactive.");
            }
        };
    });
builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser().Build();
    options.AddPolicy("EnterpriseAdmin", policy => policy.RequireRole(MdmsRoles.EnterpriseAdmin));
    options.AddPolicy("ZoneAdmin", policy => policy.RequireRole(MdmsRoles.ZoneAdmin));
    options.AddPolicy("EndUser", policy => policy.RequireRole(MdmsRoles.EndUser));
    options.AddPolicy("Administrators", policy => policy.RequireRole(MdmsRoles.EnterpriseAdmin, MdmsRoles.ZoneAdmin));
});
var corsOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
if (corsOrigins.Length > 0)
{
    builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
        policy.WithOrigins(corsOrigins).AllowAnyHeader().AllowAnyMethod()));
}
builder.Services.AddControllers().AddJsonOptions(options =>
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();

var app = builder.Build();

if (app.Configuration.GetValue<bool>("Database:SeedOnStartup"))
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    await db.Database.MigrateAsync();
    await DatabaseSeeder.SeedAsync(db);
    if (app.Environment.IsDevelopment())
        await DatabaseSeeder.SeedHistoricalPaymentTransactionsAsync(db);
    await IdentitySeeder.SeedAsync(app.Services, app.Configuration, app.Environment.IsDevelopment());
}

app.UseExceptionHandler();
app.UseStatusCodePages();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
    app.MapOpenApi("/swagger/{documentName}/swagger.json").AllowAnonymous();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "MDMS API v1");
        options.RoutePrefix = "swagger";
    });
}

app.UseHttpsRedirection();
if (corsOrigins.Length > 0) app.UseCors();

app.UseAuthentication();
app.UseAuthorization();
app.Use(async (context, next) =>
{
    if (context.User.Identity?.IsAuthenticated == true &&
        string.Equals(context.User.FindFirst("must_change_password")?.Value, "true", StringComparison.OrdinalIgnoreCase) &&
        !context.Request.Path.Equals("/api/auth/change-password", StringComparison.OrdinalIgnoreCase))
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        await context.Response.WriteAsJsonAsync(new Microsoft.AspNetCore.Mvc.ProblemDetails
        {
            Title = "Password change is required on first login.",
            Status = StatusCodes.Status403Forbidden
        });
        return;
    }

    await next();
});

app.MapControllers();

app.Run();

public partial class Program { }
