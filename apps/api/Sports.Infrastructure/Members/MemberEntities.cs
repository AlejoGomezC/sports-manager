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
    [MaxLength(2)] public string? DocumentType { get; set; }
    [MaxLength(30)] public string? LegacyDocumentType { get; set; }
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
    public List<AthleteContact> Contacts { get; } = [];
    public AthletePhoto? Photo { get; set; }

    internal void Apply(AthleteInput input)
    {
        Revision = Guid.NewGuid();
        FirstNames = input.FirstNames!.Trim();
        LastNames = input.LastNames!.Trim();
        DocumentType = MemberRules.OptionalText(input.DocumentType)?.ToUpperInvariant();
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
    }
}

internal sealed class RelatedContact
{
    public Guid Id { get; init; }
    [MaxLength(200)] public string FirstNames { get; set; } = string.Empty;
    [MaxLength(100)] public string? LastNames { get; set; }
    [MaxLength(2)] public string? DocumentType { get; set; }
    [MaxLength(30)] public string? LegacyDocumentType { get; set; }
    [MaxLength(40)] public string? DocumentNumber { get; set; }
    [MaxLength(40)] public string Phone { get; set; } = string.Empty;
    [MaxLength(254)] public string? Email { get; set; }

    public List<AthleteContact> AthleteLinks { get; } = [];

    internal void Apply(RelatedContactInput input)
    {
        FirstNames = input.FirstNames!.Trim();
        LastNames = MemberRules.OptionalText(input.LastNames);
        DocumentType = MemberRules.OptionalText(input.DocumentType)?.ToUpperInvariant();
        DocumentNumber = MemberRules.OptionalText(input.DocumentNumber)?.ToUpperInvariant();
        Phone = input.Phone!.Trim();
        Email = MemberRules.OptionalText(input.Email);
    }
}

internal sealed class AthleteContact
{
    public Guid AthleteId { get; init; }
    public Guid ContactId { get; init; }
    public required RelatedContact Contact { get; init; }
    [MaxLength(60)] public string? Relationship { get; set; }
    [MaxLength(60)] public string? LegacyEmergencyRelationship { get; set; }
    public bool IsGuardian { get; set; }
    public bool IsEmergencyContact { get; set; }
    public bool IsPrimaryContact { get; set; }
    public bool IsResponsibleForPayment { get; set; }

    internal void Apply(ContactLinkInput input)
    {
        Relationship = MemberRules.OptionalText(input.Relationship);
        IsGuardian = input.IsGuardian;
        IsEmergencyContact = input.IsEmergencyContact;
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
        const string documentCheck = "\"DocumentType\" IS NULL OR \"DocumentType\" IN ('RC','TI','CC','TE','CE','PP')";
        modelBuilder.Entity<Athlete>(entity =>
        {
            entity.ToTable("Athletes", table =>
            {
                table.HasCheckConstraint("CK_Athletes_DocumentType", documentCheck);
                table.HasCheckConstraint("CK_Athletes_Status", "\"Status\" IN ('active', 'inactive')");
                table.HasCheckConstraint("CK_Athletes_Enrollment", "\"EnrollmentDate\" >= \"DateOfBirth\"");
            });
            entity.Property(athlete => athlete.Id).ValueGeneratedNever();
            entity.Property(athlete => athlete.Revision).IsConcurrencyToken();
            entity.HasIndex(athlete => new { athlete.DocumentType, athlete.DocumentNumber }).IsUnique();
            entity.HasMany(athlete => athlete.Contacts).WithOne().HasForeignKey(link => link.AthleteId);
            entity.HasOne(athlete => athlete.Photo).WithOne().HasForeignKey<AthletePhoto>(photo => photo.AthleteId);
        });

        modelBuilder.Entity<RelatedContact>(entity =>
        {
            entity.ToTable("RelatedContacts", table => table.HasCheckConstraint("CK_RelatedContacts_DocumentType", documentCheck));
            entity.Property(guardian => guardian.Id).ValueGeneratedNever();
            entity.HasIndex(guardian => new { guardian.DocumentType, guardian.DocumentNumber }).IsUnique();
        });

        modelBuilder.Entity<AthleteContact>(entity =>
        {
            entity.ToTable("AthleteContacts", table => table.HasCheckConstraint("CK_AthleteContacts_Role",
                "\"IsGuardian\" OR \"IsPrimaryContact\" OR \"IsResponsibleForPayment\" OR \"IsEmergencyContact\""));
            entity.HasKey(link => new { link.AthleteId, link.ContactId });
            entity.HasOne(link => link.Contact).WithMany(contact => contact.AthleteLinks).HasForeignKey(link => link.ContactId)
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
