using InsureSure.Core.Interfaces;
using InsureSure.Infrastructure.Seed;
using InsureSure.Infrastructure.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace InsureSure.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInsureSureInfrastructure(this IServiceCollection services, IConfiguration configuration, string contentRootPath)
    {
        var uploadRoot = Path.Combine(contentRootPath, configuration["Storage:UploadRoot"] ?? Path.Combine("App_Data", "uploads"));
        services.AddSingleton<IFileStorageService>(_ => new LocalFileStorageService(uploadRoot));

        services.AddSingleton(new SeedOptions { SampleDocumentsDirectory = Path.Combine(contentRootPath, "App_Data", "sample-documents") });
        services.AddScoped<DbSeeder>();
        services.AddScoped<IRuleSettingsProvider, Services.RuleSettingsProvider>();
        services.AddScoped<IPolicyService, Services.PolicyService>();
        services.AddScoped<IClaimWorkflowService, Services.ClaimWorkflowService>();

        // Section 7 engines (pure C# in Core)
        services.AddSingleton<IEligibilityService, Core.Rules.EligibilityService>();
        services.AddSingleton<IDocumentCheckService, Core.Rules.DocumentCheckService>();
        services.AddSingleton<IPayoutService, Core.Rules.PayoutService>();
        services.AddSingleton<IScoreService, Core.Rules.ScoreService>();
        services.AddSingleton<IClaimAssessmentService>(sp => new Core.Rules.ClaimAssessmentService(
            sp.GetRequiredService<IEligibilityService>(), sp.GetRequiredService<IDocumentCheckService>(),
            sp.GetRequiredService<IPayoutService>(), sp.GetRequiredService<IScoreService>()));
        services.AddSingleton<IImageQualityService, Imaging.ImageQualityService>();
        services.AddScoped<Services.IDocumentQualityRefresher, Imaging.DocumentQualityRefresher>();
        services.AddSingleton<IReportService, Reports.QuestPdfReportService>();
        services.AddScoped<Reports.ReadinessReportLoader>();
        services.AddScoped<IClaimDecisionService, Services.ClaimDecisionService>();
        services.AddScoped<IClaimReadinessService>(sp => new Services.ClaimReadinessService(
            sp.GetRequiredService<Data.AppDbContext>(), sp.GetRequiredService<IClaimAssessmentService>(), sp.GetRequiredService<IClaimWorkflowService>(),
            sp.GetRequiredService<IPolicyService>(), sp.GetRequiredService<IRuleSettingsProvider>(), sp.GetService<Services.IDocumentQualityRefresher>()));
        return services;
    }
}
