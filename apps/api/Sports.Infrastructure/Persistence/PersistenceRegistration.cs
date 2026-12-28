using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Sports.Infrastructure.Persistence;

/// <summary>Registers the application's PostgreSQL persistence services.</summary>
public static class PersistenceRegistration
{
    /// <summary>Registers the scoped context and its readiness check.</summary>
    /// <param name="services">The application's service collection.</param>
    /// <param name="connectionString">The PostgreSQL connection string, if configured.</param>
    public static void AddPersistence(this IServiceCollection services, string? connectionString)
    {
        services.AddDbContext<SportsDbContext>(options => options.UseNpgsql(connectionString));
        services.AddHealthChecks().AddDbContextCheck<SportsDbContext>(
            name: "postgres",
            tags: ["ready"]);
    }
}
