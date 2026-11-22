using MenuLab.SharedKernel.Persistence;
using MenuLab.Tenancy.Persistence;
using MenuLab.Tenancy.Services;
using Microsoft.Extensions.DependencyInjection;

namespace MenuLab.Tenancy;

public static class TenancyModule
{
    public static IServiceCollection AddTenancyModule(this IServiceCollection services)
    {
        services.AddModuleDbContext<TenancyDbContext>();
        services.AddScoped<IOrganizationStructure, OrganizationStructure>();
        services.AddScoped<IPlatformOrganizations, PlatformOrganizations>();
        services.AddScoped<IGuestDirectory, GuestDirectory>();
        services.AddScoped<IOrganizationOnboarding, OrganizationOnboarding>();
        return services;
    }
}
