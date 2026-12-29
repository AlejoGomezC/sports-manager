using Microsoft.EntityFrameworkCore;

namespace Sports.Infrastructure.Persistence.Migrations;

// Immutable members baseline used by the initial member management migration.
internal static class MemberManagementModel
{
    internal static void Build(ModelBuilder modelBuilder)
    {
        AdministratorAuthenticationModel.Build(modelBuilder);

        modelBuilder.Entity("Sports.Infrastructure.Members.Athlete", entity =>
        {
            entity.Property<Guid>("Id").ValueGeneratedNever().HasColumnType("uuid");
            entity.Property<Guid>("Revision").IsConcurrencyToken().HasColumnType("uuid");
            entity.Property<string>("FirstNames").IsRequired().HasMaxLength(100).HasColumnType("character varying(100)");
            entity.Property<string>("LastNames").IsRequired().HasMaxLength(100).HasColumnType("character varying(100)");
            entity.Property<string>("DocumentType").IsRequired().HasMaxLength(30).HasColumnType("character varying(30)");
            entity.Property<string>("DocumentNumber").IsRequired().HasMaxLength(40).HasColumnType("character varying(40)");
            entity.Property<DateOnly>("DateOfBirth").HasColumnType("date");
            entity.Property<DateOnly>("EnrollmentDate").HasColumnType("date");
            entity.Property<string>("Status").IsRequired().HasMaxLength(8).HasColumnType("character varying(8)");
            entity.Property<string>("Sex").HasMaxLength(30).HasColumnType("character varying(30)");
            entity.Property<string>("Email").HasMaxLength(254).HasColumnType("character varying(254)");
            entity.Property<string>("Phone").HasMaxLength(40).HasColumnType("character varying(40)");
            entity.Property<string>("Address").HasMaxLength(250).HasColumnType("character varying(250)");
            entity.Property<string>("DominantHand").HasMaxLength(30).HasColumnType("character varying(30)");
            entity.Property<string>("Notes").HasMaxLength(2000).HasColumnType("character varying(2000)");
            entity.Property<string>("EmergencyName").HasMaxLength(200).HasColumnType("character varying(200)");
            entity.Property<string>("EmergencyPhone").HasMaxLength(40).HasColumnType("character varying(40)");
            entity.Property<string>("EmergencyRelationship").HasMaxLength(60).HasColumnType("character varying(60)");
            entity.HasKey("Id");
            entity.HasIndex("DocumentType", "DocumentNumber").IsUnique();
            entity.ToTable("Athletes", table =>
            {
                table.HasCheckConstraint("CK_Athletes_Status", "\"Status\" IN ('active', 'inactive')");
                table.HasCheckConstraint("CK_Athletes_Enrollment", "\"EnrollmentDate\" >= \"DateOfBirth\"");
                table.HasCheckConstraint("CK_Athletes_Emergency", "(\"EmergencyName\" IS NULL AND \"EmergencyPhone\" IS NULL AND \"EmergencyRelationship\" IS NULL) OR (\"EmergencyName\" IS NOT NULL AND \"EmergencyPhone\" IS NOT NULL)");
            });
        });

        modelBuilder.Entity("Sports.Infrastructure.Members.Guardian", entity =>
        {
            entity.Property<Guid>("Id").ValueGeneratedNever().HasColumnType("uuid");
            entity.Property<string>("FirstNames").IsRequired().HasMaxLength(100).HasColumnType("character varying(100)");
            entity.Property<string>("LastNames").IsRequired().HasMaxLength(100).HasColumnType("character varying(100)");
            entity.Property<string>("DocumentType").IsRequired().HasMaxLength(30).HasColumnType("character varying(30)");
            entity.Property<string>("DocumentNumber").IsRequired().HasMaxLength(40).HasColumnType("character varying(40)");
            entity.Property<string>("Phone").IsRequired().HasMaxLength(40).HasColumnType("character varying(40)");
            entity.Property<string>("Email").HasMaxLength(254).HasColumnType("character varying(254)");
            entity.HasKey("Id");
            entity.HasIndex("DocumentType", "DocumentNumber").IsUnique();
            entity.ToTable("Guardians");
        });

        modelBuilder.Entity("Sports.Infrastructure.Members.AthleteGuardian", entity =>
        {
            entity.Property<Guid>("AthleteId").HasColumnType("uuid");
            entity.Property<Guid>("GuardianId").HasColumnType("uuid");
            entity.Property<string>("Relationship").IsRequired().HasMaxLength(60).HasColumnType("character varying(60)");
            entity.Property<bool>("IsPrimaryContact").HasColumnType("boolean");
            entity.Property<bool>("IsResponsibleForPayment").HasColumnType("boolean");
            entity.HasKey("AthleteId", "GuardianId");
            entity.HasIndex("GuardianId");
            entity.ToTable("AthleteGuardians");
        });

        modelBuilder.Entity("Sports.Infrastructure.Members.AthletePhoto", entity =>
        {
            entity.Property<Guid>("AthleteId").ValueGeneratedNever().HasColumnType("uuid");
            entity.Property<byte[]>("Bytes").IsRequired().HasColumnType("bytea");
            entity.Property<string>("MediaType").IsRequired().HasMaxLength(10).HasColumnType("character varying(10)");
            entity.HasKey("AthleteId");
            entity.ToTable("AthletePhotos", table =>
            {
                table.HasCheckConstraint("CK_AthletePhotos_Payload", "\"MediaType\" IN ('image/jpeg', 'image/png') AND octet_length(\"Bytes\") BETWEEN 1 AND 2097152");
            });
        });

        modelBuilder.Entity("Sports.Infrastructure.Members.AthleteGuardian", entity =>
        {
            entity.HasOne("Sports.Infrastructure.Members.Athlete").WithMany("Guardians").HasForeignKey("AthleteId")
                .OnDelete(DeleteBehavior.Cascade).IsRequired();
            entity.HasOne("Sports.Infrastructure.Members.Guardian", "Guardian").WithMany().HasForeignKey("GuardianId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.Navigation("Guardian");
        });

        modelBuilder.Entity("Sports.Infrastructure.Members.AthletePhoto", entity =>
        {
            entity.HasOne("Sports.Infrastructure.Members.Athlete").WithOne("Photo").HasForeignKey("Sports.Infrastructure.Members.AthletePhoto", "AthleteId")
                .OnDelete(DeleteBehavior.Cascade).IsRequired();
        });

        modelBuilder.Entity("Sports.Infrastructure.Members.Athlete", entity =>
        {
            entity.Navigation("Guardians");
            entity.Navigation("Photo");
        });
    }
}
