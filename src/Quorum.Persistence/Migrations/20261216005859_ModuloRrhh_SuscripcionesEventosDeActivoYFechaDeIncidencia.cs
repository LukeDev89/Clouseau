using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Quorum.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261216005859_ModuloRrhh_SuscripcionesEventosDeActivoYFechaDeIncidencia : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "SoftwareLicenseAssignments");

        migrationBuilder.DropTable(
            name: "SoftwareLicenses");

        migrationBuilder.AddColumn<DateOnly>(
            name: "OccurredOn",
            table: "HrIncidents",
            type: "date",
            nullable: false,
            defaultValue: new DateOnly(1, 1, 1));

        migrationBuilder.AddColumn<int>(
            name: "UsefulLifeMonths",
            table: "Assets",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.CreateTable(
            name: "AssetEvents",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                AssetId = table.Column<Guid>(type: "uuid", nullable: false),
                At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                Kind = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                PersonId = table.Column<Guid>(type: "uuid", nullable: true),
                Status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                Notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                UserId = table.Column<Guid>(type: "uuid", nullable: true),
                UserName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AssetEvents", x => x.Id);
                table.ForeignKey(
                    name: "FK_AssetEvents_Assets_AssetId",
                    column: x => x.AssetId,
                    principalTable: "Assets",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_AssetEvents_Persons_PersonId",
                    column: x => x.PersonId,
                    principalTable: "Persons",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "SoftwareSubscriptions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Vendor = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                Seats = table.Column<int>(type: "integer", nullable: false),
                Cost = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                BillingPeriod = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                EndDate = table.Column<DateOnly>(type: "date", nullable: true),
                RenewalDate = table.Column<DateOnly>(type: "date", nullable: true),
                RenewalNotifiedFor = table.Column<DateOnly>(type: "date", nullable: true),
                Notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SoftwareSubscriptions", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "SoftwareSubscriptionAssignments",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                SubscriptionId = table.Column<Guid>(type: "uuid", nullable: false),
                PersonId = table.Column<Guid>(type: "uuid", nullable: false),
                From = table.Column<DateOnly>(type: "date", nullable: false),
                To = table.Column<DateOnly>(type: "date", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SoftwareSubscriptionAssignments", x => x.Id);
                table.ForeignKey(
                    name: "FK_SoftwareSubscriptionAssignments_Persons_PersonId",
                    column: x => x.PersonId,
                    principalTable: "Persons",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_SoftwareSubscriptionAssignments_SoftwareSubscriptions_Subsc~",
                    column: x => x.SubscriptionId,
                    principalTable: "SoftwareSubscriptions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_AssetEvents_AssetId_At",
            table: "AssetEvents",
            columns: new[] { "AssetId", "At" });

        migrationBuilder.CreateIndex(
            name: "IX_AssetEvents_PersonId",
            table: "AssetEvents",
            column: "PersonId");

        migrationBuilder.CreateIndex(
            name: "IX_SoftwareSubscriptionAssignments_PersonId",
            table: "SoftwareSubscriptionAssignments",
            column: "PersonId");

        migrationBuilder.CreateIndex(
            name: "IX_SoftwareSubscriptionAssignments_SubscriptionId",
            table: "SoftwareSubscriptionAssignments",
            column: "SubscriptionId");

        migrationBuilder.CreateIndex(
            name: "IX_SoftwareSubscriptions_RenewalDate",
            table: "SoftwareSubscriptions",
            column: "RenewalDate");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "AssetEvents");

        migrationBuilder.DropTable(
            name: "SoftwareSubscriptionAssignments");

        migrationBuilder.DropTable(
            name: "SoftwareSubscriptions");

        migrationBuilder.DropColumn(
            name: "OccurredOn",
            table: "HrIncidents");

        migrationBuilder.DropColumn(
            name: "UsefulLifeMonths",
            table: "Assets");

        migrationBuilder.CreateTable(
            name: "SoftwareLicenses",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                BillingPeriod = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                Cost = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Notes = table.Column<string>(type: "text", nullable: true),
                RenewalDate = table.Column<DateOnly>(type: "date", nullable: true),
                Seats = table.Column<int>(type: "integer", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                Vendor = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SoftwareLicenses", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "SoftwareLicenseAssignments",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                LicenseId = table.Column<Guid>(type: "uuid", nullable: false),
                PersonId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                From = table.Column<DateOnly>(type: "date", nullable: false),
                To = table.Column<DateOnly>(type: "date", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SoftwareLicenseAssignments", x => x.Id);
                table.ForeignKey(
                    name: "FK_SoftwareLicenseAssignments_Persons_PersonId",
                    column: x => x.PersonId,
                    principalTable: "Persons",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_SoftwareLicenseAssignments_SoftwareLicenses_LicenseId",
                    column: x => x.LicenseId,
                    principalTable: "SoftwareLicenses",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_SoftwareLicenseAssignments_LicenseId",
            table: "SoftwareLicenseAssignments",
            column: "LicenseId");

        migrationBuilder.CreateIndex(
            name: "IX_SoftwareLicenseAssignments_PersonId",
            table: "SoftwareLicenseAssignments",
            column: "PersonId");
    }
}
