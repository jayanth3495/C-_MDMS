
using MDMS.Infrastructure.Persistence;
using MDMS.Application;
using MDMS.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MDMS.Infrastructure.Identity;

namespace MDMS.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString =
            configuration.GetConnectionString("DefaultConnection");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Database connection string 'DefaultConnection' was not found.");
        }

        services.AddDbContext<ApplicationDbContext>(options =>
            options.UseNpgsql(connectionString));

        services.AddScoped<IReadRepository, EfReadRepository>();
        services.AddScoped<IReadService, MDMS.Application.ReadService>();
        services.AddScoped<IAuthenticationService, IdentityAuthenticationService>();
        services.AddScoped<IEmailService, SmtpEmailService>();
        services.AddScoped<IAccountWorkflowService, AccountWorkflowService>();
        services.AddScoped<ICustomerAccountProvisioningService, CustomerAccountProvisioningService>();
        services.AddScoped<IManagementService, ManagementService>();
        services.AddScoped<IReportingService, ReportingService>();
        services.AddScoped<IBillingService, BillingService>();
        services.AddOptions<HighConsumptionAlertOptions>()
            .BindConfiguration(HighConsumptionAlertOptions.SectionName)
            .Validate(options => options.HighConsumptionThresholdKwh is > 0 and <= 9999999999.99m,
                "Alerts:HighConsumptionThresholdKwh must be positive and fit the configured numeric precision.")
            .ValidateOnStart();
        services.AddScoped<IHighConsumptionAlertService, HighConsumptionAlertService>();

        // Phase 3 - Dummy Payment Management
        services.AddScoped<IPaymentService, MockPaymentService>();

        // Phase 3 - Zone operations and bulk meter commands (RabbitMQ)
        services.AddScoped<IPhase3Service, Phase3Service>();
        services.AddSingleton<IMeterCommandPublisher, RabbitMeterCommandPublisher>();

        return services;
    }
}
