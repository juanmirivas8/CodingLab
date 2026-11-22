using MenuLab.SharedKernel.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace MenuLab.SharedKernel.Persistence;

public static class PersistenceServiceCollectionExtensions
{
    public const string ConnectionStringName = "MenuLab";

    /// <summary>Registers the per-request tenant context, shared connection and tenant write guard.</summary>
    public static IServiceCollection AddMenuLabPersistence(this IServiceCollection services)
    {
        services.TryAddScoped<TenantContext>();
        services.TryAddScoped<ITenantContext>(sp => sp.GetRequiredService<TenantContext>());
        services.TryAddScoped(sp => new MenuLabConnection(
            sp.GetRequiredService<IConfiguration>().GetConnectionString(ConnectionStringName)
            ?? throw new InvalidOperationException($"Connection string '{ConnectionStringName}' is missing.")));
        services.TryAddScoped<TenantGuardInterceptor>();
        return services;
    }

    /// <summary>
    /// Registers a module DbContext on the shared connection with the tenant guard. The context is attached to
    /// <see cref="MenuLabConnection"/> so shared transactions enlist it automatically.
    /// </summary>
    public static IServiceCollection AddModuleDbContext<TContext>(this IServiceCollection services)
        where TContext : DbContext
    {
        services.AddMenuLabPersistence();
        services.AddDbContext<TContext>((sp, options) => options
            .UseSqlServer(sp.GetRequiredService<MenuLabConnection>().Connection)
            .AddInterceptors(sp.GetRequiredService<TenantGuardInterceptor>()));

        services.Replace(ServiceDescriptor.Scoped<TContext>(sp =>
        {
            var context = ActivatorUtilities.CreateInstance<TContext>(sp);
            sp.GetRequiredService<MenuLabConnection>().Attach(context);
            return context;
        }));
        return services;
    }
}
