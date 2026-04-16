using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SupportSphere.Application.Abstractions.Persistence;
using SupportSphere.Application.Abstractions.Services;
using SupportSphere.Infrastructure.Data;
using SupportSphere.Infrastructure.Identity;
using SupportSphere.Infrastructure.Options;
using SupportSphere.Infrastructure.Repositories;
using SupportSphere.Infrastructure.Services;

namespace SupportSphere.Infrastructure.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddSupportSphereInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

        services.AddDbContext<SupportSphereDbContext>(options =>
            options.UseSqlServer(connectionString, sql =>
                sql.MigrationsAssembly(typeof(SupportSphereDbContext).Assembly.FullName)));

        services.AddIdentity<ApplicationUser, ApplicationRole>(options =>
            {
                options.SignIn.RequireConfirmedEmail = false;
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireNonAlphanumeric = true;
            })
            .AddEntityFrameworkStores<SupportSphereDbContext>()
            .AddDefaultTokenProviders()
            .AddDefaultUI();

        services.AddTransient<Microsoft.AspNetCore.Identity.UI.Services.IEmailSender, IdentityUiNoOpEmailSender>();

        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.Configure<FileStorageOptions>(configuration.GetSection(FileStorageOptions.SectionName));
        services.Configure<GroqAiOptions>(configuration.GetSection(GroqAiOptions.SectionName));
        services.Configure<GoogleAiOptions>(configuration.GetSection(GoogleAiOptions.SectionName));
        services.Configure<BrevoEmailOptions>(configuration.GetSection(BrevoEmailOptions.SectionName));

        services.AddHttpClient();

        services.AddScoped<ITicketRepository, TicketRepository>();
        services.AddScoped<IKnowledgeBaseRepository, KnowledgeBaseRepository>();
        services.AddScoped<IAutomationRuleRepository, AutomationRuleRepository>();
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddScoped<IActivityLogRepository, ActivityLogRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        services.AddScoped<IEmailSender, BrevoEmailSender>();
        services.AddScoped<IFileStorageService, LocalFileStorageService>();
        services.AddScoped<IWebhookDispatcher, WebhookDispatcher>();

        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<IAutomationService, AutomationService>();
        services.AddScoped<IAiAssistService, AiAssistService>();
        services.AddScoped<ITicketService, TicketService>();
        services.AddScoped<IKnowledgeBaseService, KnowledgeBaseService>();
        services.AddScoped<IAnalyticsService, AnalyticsService>();
        services.AddScoped<ISlaPolicyService, SlaPolicyService>();
        services.AddScoped<ISlaEscalationService, SlaEscalationService>();
        services.AddScoped<IApiKeyService, ApiKeyService>();
        services.AddScoped<IUserService, UserService>();

        services.AddHostedService<AutomationReminderBackgroundService>();
        services.AddHostedService<SlaEscalationBackgroundService>();

        return services;
    }

    public static async Task SeedSupportSphereAsync(this IServiceProvider serviceProvider)
    {
        await SupportSphereDbSeeder.SeedAsync(serviceProvider);
    }
}
