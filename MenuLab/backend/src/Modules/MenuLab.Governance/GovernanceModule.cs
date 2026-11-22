using MenuLab.Governance.Persistence;
using MenuLab.SharedKernel.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace MenuLab.Governance;

public static class GovernanceModule
{
    public static IServiceCollection AddGovernanceModule(this IServiceCollection services)
    {
        services.AddModuleDbContext<GovernanceDbContext>();
        services.AddScoped<Services.ICapabilityResolution, Services.CapabilityResolution>();
        services.AddScoped<Services.ICapabilitySettings, Services.CapabilitySettings>();
        return services;
    }
}
