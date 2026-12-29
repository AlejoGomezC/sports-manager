using Microsoft.EntityFrameworkCore;

namespace Sports.Infrastructure.Persistence.Migrations;

// Immutable baseline for the unified related-contact migration.
internal static class UnifiedContactsMigrationModel
{
    internal static void Build(ModelBuilder modelBuilder)
    {
        AdministratorAuthenticationModel.Build(modelBuilder);
        const string documentCheck = "\"DocumentType\" IS NULL OR \"DocumentType\" IN ('RC','TI','CC','TE','CE','PP')";

        modelBuilder.Entity("Sports.Infrastructure.Members.Athlete", entity =>
        {
            entity.Property<Guid>("Id").ValueGeneratedNever().HasColumnType("uuid");
            entity.Property<Guid>("Revision").IsConcurrencyToken().HasColumnType("uuid");
            entity.Property<string>("FirstNames").IsRequired().HasMaxLength(100).HasColumnType("character varying(100)");
            entity.Property<string>("LastNames").IsRequired().HasMaxLength(100).HasColumnType("character varying(100)");
            entity.Property<string>("DocumentType").HasMaxLength(2).HasColumnType("character varying(2)");
            entity.Property<string>("LegacyDocumentType").HasMaxLength(30).HasColumnType("character varying(30)");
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
            entity.HasKey("Id");
            entity.HasIndex("DocumentType", "DocumentNumber").IsUnique();
            entity.ToTable("Athletes", table =>
            {
                table.HasCheckConstraint("CK_Athletes_DocumentType", documentCheck);
                table.HasCheckConstraint("CK_Athletes_Status", "\"Status\" IN ('active', 'inactive')");
                table.HasCheckConstraint("CK_Athletes_Enrollment", "\"EnrollmentDate\" >= \"DateOfBirth\"");
            });
        });

        modelBuilder.Entity("Sports.Infrastructure.Members.RelatedContact", entity =>
        {
            entity.Property<Guid>("Id").ValueGeneratedNever().HasColumnType("uuid");
            entity.Property<string>("FirstNames").IsRequired().HasMaxLength(200).HasColumnType("character varying(200)");
            entity.Property<string>("LastNames").HasMaxLength(100).HasColumnType("character varying(100)");
            entity.Property<string>("DocumentType").HasMaxLength(2).HasColumnType("character varying(2)");
            entity.Property<string>("LegacyDocumentType").HasMaxLength(30).HasColumnType("character varying(30)");
            entity.Property<string>("DocumentNumber").HasMaxLength(40).HasColumnType("character varying(40)");
            entity.Property<string>("Phone").IsRequired().HasMaxLength(40).HasColumnType("character varying(40)");
            entity.Property<string>("Email").HasMaxLength(254).HasColumnType("character varying(254)");
            entity.HasKey("Id");
            entity.HasIndex("DocumentType", "DocumentNumber").IsUnique();
            entity.ToTable("RelatedContacts", table => table.HasCheckConstraint("CK_RelatedContacts_DocumentType", documentCheck));
        });

        modelBuilder.Entity("Sports.Infrastructure.Members.AthleteContact", entity =>
        {
            entity.Property<Guid>("AthleteId").HasColumnType("uuid");
            entity.Property<Guid>("ContactId").HasColumnType("uuid");
            entity.Property<string>("Relationship").HasMaxLength(60).HasColumnType("character varying(60)");
            entity.Property<string>("LegacyEmergencyRelationship").HasMaxLength(60).HasColumnType("character varying(60)");
            entity.Property<bool>("IsGuardian").HasColumnType("boolean");
            entity.Property<bool>("IsEmergencyContact").HasColumnType("boolean");
            entity.Property<bool>("IsPrimaryContact").HasColumnType("boolean");
            entity.Property<bool>("IsResponsibleForPayment").HasColumnType("boolean");
            entity.HasKey("AthleteId", "ContactId");
            entity.HasIndex("ContactId");
            entity.ToTable("AthleteContacts", table => table.HasCheckConstraint("CK_AthleteContacts_Role",
                "\"IsGuardian\" OR \"IsPrimaryContact\" OR \"IsResponsibleForPayment\" OR \"IsEmergencyContact\""));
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

        modelBuilder.Entity("Sports.Infrastructure.Members.AthleteContact", entity =>
        {
            entity.HasOne("Sports.Infrastructure.Members.Athlete").WithMany("Contacts").HasForeignKey("AthleteId")
                .OnDelete(DeleteBehavior.Cascade).IsRequired();
            entity.HasOne("Sports.Infrastructure.Members.RelatedContact", "Contact").WithMany("AthleteLinks").HasForeignKey("ContactId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.Navigation("Contact");
        });

        modelBuilder.Entity("Sports.Infrastructure.Members.AthletePhoto", entity =>
        {
            entity.HasOne("Sports.Infrastructure.Members.Athlete").WithOne("Photo").HasForeignKey("Sports.Infrastructure.Members.AthletePhoto", "AthleteId")
                .OnDelete(DeleteBehavior.Cascade).IsRequired();
        });

        modelBuilder.Entity("Sports.Infrastructure.Members.Athlete", entity =>
        {
            entity.Navigation("Contacts");
            entity.Navigation("Photo");
        });
    }
}
