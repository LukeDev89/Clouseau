using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Quorum.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261216005412_ModuloAusencias_PastDatesCancellationAdjustments : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "AllowPastDates",
            table: "AbsenceTypes",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "CancelledAt",
            table: "AbsenceRequests",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "AbsenceBalanceAdjustments",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                AbsenceBalanceId = table.Column<Guid>(type: "uuid", nullable: false),
                Days = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
                Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AbsenceBalanceAdjustments", x => x.Id);
                table.ForeignKey(
                    name: "FK_AbsenceBalanceAdjustments_AbsenceBalances_AbsenceBalanceId",
                    column: x => x.AbsenceBalanceId,
                    principalTable: "AbsenceBalances",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_AbsenceBalanceAdjustments_AbsenceBalanceId",
            table: "AbsenceBalanceAdjustments",
            column: "AbsenceBalanceId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "AbsenceBalanceAdjustments");

        migrationBuilder.DropColumn(
            name: "AllowPastDates",
            table: "AbsenceTypes");

        migrationBuilder.DropColumn(
            name: "CancelledAt",
            table: "AbsenceRequests");
    }
}
