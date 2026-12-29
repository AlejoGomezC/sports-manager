using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Sports.Infrastructure.Persistence.Migrations;

[DbContext(typeof(SportsDbContext))]
internal sealed class SportsDbContextModelSnapshot : ModelSnapshot
{
    protected override void BuildModel(ModelBuilder modelBuilder) => FinancialFoundationsMigrationModel.Build(modelBuilder);
}

// Baseline model for the initial migration. Future migrations update the snapshot, not this model.
internal static class AdministratorAuthenticationModel
{
    internal static void Build(ModelBuilder modelBuilder)
    {
        const string administrator = "Sports.Infrastructure.Persistence.Administrator";
        modelBuilder.HasAnnotation("ProductVersion", "10.0.16").HasAnnotation("Relational:MaxIdentifierLength", 63);
        modelBuilder.UseIdentityByDefaultColumns();

        modelBuilder.Entity(administrator, entity =>
        {
            entity.Property<int>("Id").ValueGeneratedNever().HasColumnType("integer");
            entity.Property<string>("Email").IsRequired().HasMaxLength(254).HasColumnType("character varying(254)");
            entity.Property<string>("PasswordHash").IsRequired().HasColumnType("text");
            entity.HasKey("Id");
            entity.ToTable("Administrators", table => table.HasCheckConstraint(
                "CK_Administrators_Singleton", "\"Id\" = 1"));
        });

        modelBuilder.Entity("Sports.Infrastructure.Persistence.AdministratorSession", entity =>
        {
            entity.Property<Guid>("Id").ValueGeneratedNever().HasColumnType("uuid");
            entity.Property<int>("AdministratorId").HasColumnType("integer");
            entity.Property<DateTimeOffset>("ExpiresAt").HasColumnType("timestamp with time zone");
            entity.HasKey("Id");
            entity.HasIndex("AdministratorId");
            entity.HasIndex("ExpiresAt");
            entity.ToTable("AdministratorSessions");
            entity.HasOne(administrator).WithMany().HasForeignKey("AdministratorId")
                .OnDelete(DeleteBehavior.Cascade).IsRequired();
        });
    }
}
