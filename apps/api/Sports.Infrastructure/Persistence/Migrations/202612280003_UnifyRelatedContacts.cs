using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Sports.Infrastructure.Persistence.Migrations;

[DbContext(typeof(SportsDbContext))]
[Migration("20261228000300_UnifyRelatedContacts")]
internal sealed class UnifyRelatedContacts : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            ALTER TABLE "Guardians" RENAME TO "RelatedContacts";
            ALTER TABLE "RelatedContacts" RENAME CONSTRAINT "PK_Guardians" TO "PK_RelatedContacts";
            ALTER TABLE "AthleteGuardians" RENAME TO "AthleteContacts";
            ALTER TABLE "AthleteContacts" RENAME COLUMN "GuardianId" TO "ContactId";
            ALTER TABLE "AthleteContacts" RENAME CONSTRAINT "PK_AthleteGuardians" TO "PK_AthleteContacts";
            ALTER TABLE "AthleteContacts" RENAME CONSTRAINT "FK_AthleteGuardians_Athletes_AthleteId" TO "FK_AthleteContacts_Athletes_AthleteId";
            ALTER TABLE "AthleteContacts" RENAME CONSTRAINT "FK_AthleteGuardians_Guardians_GuardianId" TO "FK_AthleteContacts_RelatedContacts_ContactId";
            ALTER INDEX "IX_AthleteGuardians_GuardianId" RENAME TO "IX_AthleteContacts_ContactId";

            ALTER TABLE "RelatedContacts"
                ALTER COLUMN "FirstNames" TYPE varchar(200),
                ALTER COLUMN "LastNames" DROP NOT NULL,
                ALTER COLUMN "DocumentType" DROP NOT NULL,
                ALTER COLUMN "DocumentNumber" DROP NOT NULL,
                ADD COLUMN "LegacyDocumentType" varchar(30);
            ALTER TABLE "Athletes"
                ALTER COLUMN "DocumentType" DROP NOT NULL,
                ADD COLUMN "LegacyDocumentType" varchar(30);

            DROP INDEX "IX_Athletes_DocumentType_DocumentNumber";
            DROP INDEX "IX_Guardians_DocumentType_DocumentNumber";

            CREATE FUNCTION pg_temp.sports_document_type(value text) RETURNS text LANGUAGE sql IMMUTABLE AS $$
                SELECT CASE translate(upper(btrim(value)), 'ÁÉÍÓÚÜ', 'AEIOUU')
                    WHEN 'RC' THEN 'RC' WHEN 'REGISTRO CIVIL' THEN 'RC' WHEN 'REGISTRO CIVIL DE NACIMIENTO' THEN 'RC'
                    WHEN 'TI' THEN 'TI' WHEN 'TARJETA DE IDENTIDAD' THEN 'TI'
                    WHEN 'CC' THEN 'CC' WHEN 'CEDULA DE CIUDADANIA' THEN 'CC'
                    WHEN 'TE' THEN 'TE' WHEN 'TARJETA DE EXTRANJERIA' THEN 'TE'
                    WHEN 'CE' THEN 'CE' WHEN 'CEDULA DE EXTRANJERIA' THEN 'CE'
                    WHEN 'PP' THEN 'PP' WHEN 'PASAPORTE' THEN 'PP' WHEN 'PASSPORT' THEN 'PP'
                END;
            $$;
            """);
        ClassifyDocuments(migrationBuilder, "Athletes");
        ClassifyDocuments(migrationBuilder, "RelatedContacts");

        migrationBuilder.Sql("""
            ALTER TABLE "AthleteContacts"
                ALTER COLUMN "Relationship" DROP NOT NULL,
                ADD COLUMN "LegacyEmergencyRelationship" varchar(60),
                ADD COLUMN "IsGuardian" boolean,
                ADD COLUMN "IsEmergencyContact" boolean;
            UPDATE "AthleteContacts" SET "IsGuardian" = true, "IsEmergencyContact" = false;
            ALTER TABLE "AthleteContacts"
                ALTER COLUMN "IsGuardian" SET NOT NULL,
                ALTER COLUMN "IsEmergencyContact" SET NOT NULL,
                ADD CONSTRAINT "CK_AthleteContacts_Role" CHECK ("IsGuardian" OR "IsPrimaryContact" OR "IsResponsibleForPayment" OR "IsEmergencyContact");

            -- A matching guardian must have the same full name and phone, and be unambiguous.
            -- Prefer the existing relationship to this athlete. Never infer a match from name alone.
            CREATE TEMP TABLE sports_emergency_links ON COMMIT DROP AS
            SELECT a."Id" AS athlete_id, a."EmergencyName" AS name, a."EmergencyPhone" AS phone,
                a."EmergencyRelationship" AS relationship, matches.contact_id,
                matches.candidate_count
            FROM "Athletes" a
            CROSS JOIN LATERAL (
                SELECT (
                    array_agg(c."Id" ORDER BY (l."ContactId" IS NOT NULL) DESC, c."Id")
                )[1] AS contact_id, count(*) AS candidate_count, count(l."ContactId") AS local_count
                FROM "RelatedContacts" c
                LEFT JOIN "AthleteContacts" l ON l."ContactId" = c."Id" AND l."AthleteId" = a."Id"
                WHERE lower(btrim(concat_ws(' ', c."FirstNames", c."LastNames"))) = lower(btrim(a."EmergencyName"))
                  AND btrim(c."Phone") = btrim(a."EmergencyPhone")
            ) matches
            WHERE a."EmergencyName" IS NOT NULL;

            UPDATE sports_emergency_links e
            SET contact_id = NULL
            WHERE candidate_count > 1
              AND (SELECT count(*) FROM "AthleteContacts" l
                   JOIN "RelatedContacts" c ON c."Id" = l."ContactId"
                   WHERE l."AthleteId" = e.athlete_id
                     AND lower(btrim(concat_ws(' ', c."FirstNames", c."LastNames"))) = lower(btrim(e.name))
                     AND btrim(c."Phone") = btrim(e.phone)) <> 1;

            -- Exact repeated emergency-only person details can share a single record.
            -- Ambiguous matches each keep a distinct record for later review.
            CREATE TEMP TABLE sports_emergency_created ON COMMIT DROP AS
            SELECT DISTINCT name, phone, CASE WHEN candidate_count > 1 THEN athlete_id END AS ambiguous_for
            FROM sports_emergency_links WHERE contact_id IS NULL;
            ALTER TABLE sports_emergency_created ADD COLUMN id uuid DEFAULT gen_random_uuid() NOT NULL;
            INSERT INTO "RelatedContacts" ("Id", "FirstNames", "Phone")
                SELECT id, name, phone FROM sports_emergency_created;
            UPDATE sports_emergency_links e SET contact_id = c.id
            FROM sports_emergency_created c
            WHERE e.contact_id IS NULL AND e.name = c.name AND e.phone = c.phone
              AND c.ambiguous_for IS NOT DISTINCT FROM (CASE WHEN e.candidate_count > 1 THEN e.athlete_id END);

            INSERT INTO "AthleteContacts" ("AthleteId", "ContactId", "Relationship", "IsGuardian",
                "IsPrimaryContact", "IsResponsibleForPayment", "IsEmergencyContact")
            SELECT athlete_id, contact_id, relationship, false, false, false, true
            FROM sports_emergency_links
            ON CONFLICT ("AthleteId", "ContactId") DO UPDATE SET
                "IsEmergencyContact" = true,
                "LegacyEmergencyRelationship" = CASE WHEN "AthleteContacts"."Relationship"
                    IS DISTINCT FROM EXCLUDED."Relationship" THEN EXCLUDED."Relationship" END;

            ALTER TABLE "Athletes" DROP CONSTRAINT "CK_Athletes_Emergency",
                DROP COLUMN "EmergencyName", DROP COLUMN "EmergencyPhone", DROP COLUMN "EmergencyRelationship";
            """);
    }

    // Multiple emergency contacts and roles cannot be faithfully represented in the old schema.
    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Restore the pre-upgrade database backup to roll back unified related contacts.");

    protected override void BuildTargetModel(ModelBuilder modelBuilder) => UnifiedContactsMigrationModel.Build(modelBuilder);

    private static void ClassifyDocuments(MigrationBuilder migrationBuilder, string table)
    {
        // Table names are the two trusted constants supplied by Up. Prefer existing canonical codes
        // and leave any unknown or colliding alias intact in the legacy column.
        migrationBuilder.Sql($"""
            WITH normalized AS (
                SELECT "Id", "DocumentType" AS old_type, pg_temp.sports_document_type("DocumentType") AS code,
                    row_number() OVER (PARTITION BY pg_temp.sports_document_type("DocumentType"), "DocumentNumber"
                        ORDER BY ("DocumentType" = pg_temp.sports_document_type("DocumentType")) DESC, "Id") AS position
                FROM "{table}"
            )
            UPDATE "{table}" d
            SET "DocumentType" = CASE WHEN n.position = 1 THEN n.code END,
                "LegacyDocumentType" = CASE WHEN n.position <> 1 OR n.code IS DISTINCT FROM n.old_type THEN n.old_type END
            FROM normalized n WHERE n."Id" = d."Id";

            ALTER TABLE "{table}" ALTER COLUMN "DocumentType" TYPE varchar(2),
                ADD CONSTRAINT "CK_{table}_DocumentType"
                    CHECK ("DocumentType" IS NULL OR "DocumentType" IN ('RC','TI','CC','TE','CE','PP'));
            CREATE UNIQUE INDEX "IX_{table}_DocumentType_DocumentNumber" ON "{table}" ("DocumentType", "DocumentNumber");
            """);
    }
}
