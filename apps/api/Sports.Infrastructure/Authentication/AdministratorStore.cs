using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Sports.Infrastructure.Persistence;

namespace Sports.Infrastructure.Authentication;

/// <summary>Authentication persistence without exposing database entities.</summary>
public sealed class AdministratorStore
{
    private const int InitialId = 1;
    private readonly SportsDbContext db;
    private readonly IPasswordHasher<Administrator> hasher;

    internal AdministratorStore(SportsDbContext db, IPasswordHasher<Administrator> hasher)
    {
        this.db = db;
        this.hasher = hasher;
    }

    /// <summary>Registers the store and built-in Identity password hasher.</summary>
    public static void Register(IServiceCollection services)
    {
        services.Configure<PasswordHasherOptions>(options => options.IterationCount = 210_000);
        services.AddSingleton<IPasswordHasher<Administrator>, PasswordHasher<Administrator>>();
        services.AddScoped(provider => new AdministratorStore(
            provider.GetRequiredService<SportsDbContext>(),
            provider.GetRequiredService<IPasswordHasher<Administrator>>()));
    }

    /// <summary>Applies versioned migrations explicitly.</summary>
    public Task MigrateAsync(CancellationToken cancellationToken) => db.Database.MigrateAsync(cancellationToken);

    /// <summary>Creates the initial administrator without replacing existing credentials.</summary>
    public async Task<bool> ProvisionAsync(string email, string password, CancellationToken cancellationToken)
    {
        if (await db.Administrators.AnyAsync(cancellationToken))
        {
            return false;
        }

        var admin = new Administrator { Id = InitialId, Email = email, PasswordHash = string.Empty };
        var hash = hasher.HashPassword(admin, password);
        return await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO "Administrators" ("Id", "Email", "PasswordHash")
            VALUES ({InitialId}, {email}, {hash})
            ON CONFLICT ("Id") DO NOTHING
            """, cancellationToken) == 1;
    }

    /// <summary>Verifies credentials and records a revocable session.</summary>
    public async Task<Guid?> SignInAsync(
        string email, string password, DateTimeOffset now, DateTimeOffset expiresAt, CancellationToken cancellationToken)
    {
        var admin = await db.Administrators.SingleOrDefaultAsync(cancellationToken);
        if (admin is null)
        {
            return null;
        }

        // Both incorrect passwords and unknown addresses incur the password verification cost.
        var result = hasher.VerifyHashedPassword(admin, admin.PasswordHash, password);
        if (result == PasswordVerificationResult.Failed ||
            !string.Equals(email, admin.Email, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (result == PasswordVerificationResult.SuccessRehashNeeded)
        {
            admin.PasswordHash = hasher.HashPassword(admin, password);
        }

        await db.AdministratorSessions.Where(session => session.ExpiresAt <= now)
            .ExecuteDeleteAsync(cancellationToken);
        var id = Guid.NewGuid();
        db.AdministratorSessions.Add(new AdministratorSession
        {
            Id = id,
            AdministratorId = admin.Id,
            ExpiresAt = expiresAt,
        });
        await db.SaveChangesAsync(cancellationToken);
        return id;
    }

    /// <summary>Finds the account associated with an unexpired session.</summary>
    public Task<string?> FindSessionAsync(Guid id, DateTimeOffset now, CancellationToken cancellationToken) =>
        (from session in db.AdministratorSessions
         join admin in db.Administrators on session.AdministratorId equals admin.Id
         where session.Id == id && session.ExpiresAt > now
         select admin.Email).SingleOrDefaultAsync(cancellationToken);

    /// <summary>Revokes the session, including for any copies of its cookie.</summary>
    public async Task RevokeAsync(Guid id, CancellationToken cancellationToken) =>
        await db.AdministratorSessions.Where(session => session.Id == id).ExecuteDeleteAsync(cancellationToken);
}
