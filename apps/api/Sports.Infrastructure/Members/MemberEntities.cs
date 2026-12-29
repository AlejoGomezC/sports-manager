using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Sports.Core.Members;

namespace Sports.Infrastructure.Members;

internal sealed class Athlete
{
    public Guid Id { get; init; }
    public Guid Revision { get; set; }
    [MaxLength(100)] public string FirstNames { get; set; } = string.Empty;
    [MaxLength(100)] public string LastNames { get; set; } = string.Empty;
    [MaxLength(30)] public string DocumentType { get; set; } = string.Empty;
    [MaxLength(40)] public string DocumentNumber { get; set; } = string.Empty;
    public DateOnly DateOfBirth { get; set; }
    public DateOnly EnrollmentDate { get; set; }
    [MaxLength(8)] public string Status { get; set; } = string.Empty;
    [MaxLength(30)] public string? Sex { get; set; }
    [MaxLength(254)] public string? Email { get; set; }
    [MaxLength(40)] public string? Phone { get; set; }
    [MaxLength(250)] public string? Address { get; set; }
    [MaxLength(30)] public string? DominantHand { get; set; }
    [MaxLength(2000)] public string? Notes { get; set; }
    [MaxLength(200)] public string? EmergencyName { get; set; }
    [MaxLength(40)] public string? EmergencyPhone { get; set; }
    [MaxLength(60)] public string? EmergencyRelationship { get; set; }
    public List<AthleteGuardian> Guardians { get; } = [];
    public AthletePhoto? Photo { get; set; }

    internal void Apply(AthleteInput input)
    {
        Revision = Guid.NewGuid();
        FirstNames = input.FirstNames!.Trim();
        LastNames = input.LastNames!.Trim();
        DocumentType = input.DocumentType!.Trim().ToUpperInvariant();
        DocumentNumber = input.DocumentNumber!.Trim().ToUpperInvariant();
        DateOfBirth = input.DateOfBirth!.Value;
        EnrollmentDate = input.EnrollmentDate!.Value;
        Status = input.Status!;
        Sex = MemberRules.OptionalText(input.Sex);
        Email = MemberRules.OptionalText(input.Email);
        Phone = MemberRules.OptionalText(input.Phone);
        Address = MemberRules.OptionalText(input.Address);
        DominantHand = MemberRules.OptionalText(input.DominantHand);
        Notes = MemberRules.OptionalText(input.Notes);
        EmergencyName = MemberRules.OptionalText(input.EmergencyContact?.Name);
        EmergencyPhone = MemberRules.OptionalText(input.EmergencyContact?.Phone);
        EmergencyRelationship = MemberRules.OptionalText(input.EmergencyContact?.Relationship);
    }
}

internal sealed class Guardian
{
    public Guid Id { get; init; }
    [MaxLength(100)] public string FirstNames { get; set; } = string.Empty;
    [MaxLength(100)] public string LastNames { get; set; } = string.Empty;
    [MaxLength(30)] public string DocumentType { get; set; } = string.Empty;
    [MaxLength(40)] public string DocumentNumber { get; set; } = string.Empty;
    [MaxLength(40)] public string Phone { get; set; } = string.Empty;
    [MaxLength(254)] public string? Email { get; set; }

    internal void Apply(GuardianInput input)
    {
        FirstNames = input.FirstNames!.Trim();
        LastNames = input.LastNames!.Trim();
        DocumentType = input.DocumentType!.Trim().ToUpperInvariant();
        DocumentNumber = input.DocumentNumber!.Trim().ToUpperInvariant();
        Phone = input.Phone!.Trim();
        Email = MemberRules.OptionalText(input.Email);
    }
}

internal sealed class AthleteGuardian
{
    public Guid AthleteId { get; init; }
    public Guid GuardianId { get; init; }
    public required Guardian Guardian { get; init; }
    [MaxLength(60)] public string Relationship { get; set; } = string.Empty;
    public bool IsPrimaryContact { get; set; }
    public bool IsResponsibleForPayment { get; set; }

    internal void Apply(GuardianLinkInput input)
    {
        Relationship = input.Relationship!.Trim();
        IsPrimaryContact = input.IsPrimaryContact;
        IsResponsibleForPayment = input.IsResponsibleForPayment;
    }
}

internal sealed class AthletePhoto
{
    public Guid AthleteId { get; init; }
    public required byte[] Bytes { get; set; }
    [MaxLength(10)] public required string MediaType { get; set; }
}

internal static class MemberModel
{
    internal static void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Athlete>(entity =>
        {
            entity.ToTable("Athletes", table =>
            {
                table.HasCheckConstraint("CK_Athletes_Status", "\"Status\" IN ('active', 'inactive')");
                table.HasCheckConstraint("CK_Athletes_Enrollment", "\"EnrollmentDate\" >= \"DateOfBirth\"");
                table.HasCheckConstraint("CK_Athletes_Emergency",
                    "(\"EmergencyName\" IS NULL AND \"EmergencyPhone\" IS NULL AND \"EmergencyRelationship\" IS NULL) OR (\"EmergencyName\" IS NOT NULL AND \"EmergencyPhone\" IS NOT NULL)");
            });
            entity.Property(athlete => athlete.Id).ValueGeneratedNever();
            entity.Property(athlete => athlete.Revision).IsConcurrencyToken();
            entity.HasIndex(athlete => new { athlete.DocumentType, athlete.DocumentNumber }).IsUnique();
            entity.HasMany(athlete => athlete.Guardians).WithOne().HasForeignKey(link => link.AthleteId);
            entity.HasOne(athlete => athlete.Photo).WithOne().HasForeignKey<AthletePhoto>(photo => photo.AthleteId);
        });

        modelBuilder.Entity<Guardian>(entity =>
        {
            entity.ToTable("Guardians");
            entity.Property(guardian => guardian.Id).ValueGeneratedNever();
            entity.HasIndex(guardian => new { guardian.DocumentType, guardian.DocumentNumber }).IsUnique();
        });

        modelBuilder.Entity<AthleteGuardian>(entity =>
        {
            entity.ToTable("AthleteGuardians");
            entity.HasKey(link => new { link.AthleteId, link.GuardianId });
            entity.HasOne(link => link.Guardian).WithMany().HasForeignKey(link => link.GuardianId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AthletePhoto>(entity =>
        {
            entity.ToTable("AthletePhotos", table => table.HasCheckConstraint("CK_AthletePhotos_Payload",
                "\"MediaType\" IN ('image/jpeg', 'image/png') AND octet_length(\"Bytes\") BETWEEN 1 AND 2097152"));
            entity.HasKey(photo => photo.AthleteId);
            entity.Property(photo => photo.AthleteId).ValueGeneratedNever();
        });
    }
}
