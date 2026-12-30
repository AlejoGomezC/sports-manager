using Microsoft.EntityFrameworkCore;
using Sports.Infrastructure.Finances;
using Sports.Infrastructure.Members;

namespace Sports.Infrastructure.Persistence;

internal sealed class SportsDbContext(DbContextOptions<SportsDbContext> options) : DbContext(options)
{
    internal DbSet<Administrator> Administrators => Set<Administrator>();
    internal DbSet<AdministratorSession> AdministratorSessions => Set<AdministratorSession>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) => ConfigureModel(modelBuilder);

    internal static void ConfigureModel(ModelBuilder modelBuilder)
    {
        MemberModel.Configure(modelBuilder);
        TrainingModel.Configure(modelBuilder);
        MemberLifecycleStore.Configure(modelBuilder);
        FinanceModel.Configure(modelBuilder);
        BillingModel.Configure(modelBuilder);

        modelBuilder.Entity<Administrator>(entity =>
        {
            entity.ToTable("Administrators", table => table.HasCheckConstraint(
                "CK_Administrators_Singleton", "\"Id\" = 1"));
            entity.Property(admin => admin.Id).ValueGeneratedNever();
            entity.Property(admin => admin.Email).HasMaxLength(254);
        });

        modelBuilder.Entity<AdministratorSession>(entity =>
        {
            entity.ToTable("AdministratorSessions");
            entity.Property(session => session.Id).ValueGeneratedNever();
            entity.HasOne<Administrator>().WithMany().HasForeignKey(session => session.AdministratorId);
            entity.HasIndex(session => session.ExpiresAt);
        });
    }
}

internal sealed class Administrator
{
    public int Id { get; init; }
    public required string Email { get; init; }
    public required string PasswordHash { get; set; }
}

internal sealed class AdministratorSession
{
    public Guid Id { get; init; }
    public int AdministratorId { get; init; }
    public DateTimeOffset ExpiresAt { get; init; }
}
