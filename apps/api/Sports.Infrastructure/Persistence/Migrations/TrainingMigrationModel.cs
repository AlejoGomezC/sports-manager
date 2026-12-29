using Microsoft.EntityFrameworkCore;

namespace Sports.Infrastructure.Persistence.Migrations;

// Immutable schedule baseline used by the directory migration.
internal static class TrainingMigrationModel
{
    internal static void Build(ModelBuilder modelBuilder)
    {
        UnifiedContactsMigrationModel.Build(modelBuilder);

        modelBuilder.Entity("Sports.Infrastructure.Members.AthleteTrainingSlot", entity =>
        {
            entity.Property<Guid>("AthleteId").HasColumnType("uuid");
            entity.Property<int>("Day").HasColumnType("integer");
            entity.Property<int>("Start").HasColumnType("integer");
            entity.Property<int>("End").HasColumnType("integer");
            entity.HasKey("AthleteId", "Day", "Start");
            entity.ToTable("AthleteTrainingSlots", table =>
            {
                table.HasCheckConstraint("CK_AthleteTrainingSlots_Day", "\"Day\" BETWEEN 1 AND 7");
                table.HasCheckConstraint("CK_AthleteTrainingSlots_Time", "\"Start\" >= 0 AND \"End\" <= 1440 AND \"Start\" < \"End\"");
            });
            entity.HasOne("Sports.Infrastructure.Members.Athlete").WithMany().HasForeignKey("AthleteId")
                .OnDelete(DeleteBehavior.Cascade).IsRequired();
        });
    }
}
