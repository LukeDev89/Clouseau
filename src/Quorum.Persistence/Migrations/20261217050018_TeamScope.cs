using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Quorum.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261217050018_TeamScope : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_BoardConnections_Name",
            table: "BoardConnections");

        migrationBuilder.AddColumn<Guid>(
            name: "TeamId",
            table: "Projects",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "TeamId",
            table: "BoardConnections",
            type: "uuid",
            nullable: true);

        // Existing projects go to the team their manager leads or, failing that, to the team of most of their current assignees; existing board
        // connections, to the team of most of their linked projects. Whatever stays without a team is only seen by Projects.ViewAll /
        // Boards.ConfigureAll until someone assigns one.
        migrationBuilder.Sql("""
            UPDATE "Projects" p SET "TeamId" = (
                SELECT t."Id" FROM "Teams" t
                WHERE t."IsActive" AND t."LeadPersonId" = p."ManagerPersonId"
                ORDER BY t."Name" LIMIT 1)
            WHERE p."TeamId" IS NULL AND p."ManagerPersonId" IS NOT NULL;

            UPDATE "Projects" p SET "TeamId" = (
                SELECT m."TeamId" FROM "ProjectAssignments" a
                JOIN "TeamMembers" m ON m."PersonId" = a."PersonId"
                JOIN "Teams" t ON t."Id" = m."TeamId"
                WHERE a."ProjectId" = p."Id" AND t."IsActive"
                    AND m."From" <= CURRENT_DATE AND (m."To" IS NULL OR m."To" >= CURRENT_DATE)
                GROUP BY m."TeamId" ORDER BY COUNT(*) DESC, m."TeamId" LIMIT 1)
            WHERE p."TeamId" IS NULL;

            UPDATE "BoardConnections" c SET "TeamId" = (
                SELECT p."TeamId" FROM "ProjectBoardLinks" l
                JOIN "Projects" p ON p."Id" = l."ProjectId"
                WHERE l."BoardConnectionId" = c."Id" AND p."TeamId" IS NOT NULL
                GROUP BY p."TeamId" ORDER BY COUNT(*) DESC, p."TeamId" LIMIT 1)
            WHERE c."TeamId" IS NULL;
            """);

        migrationBuilder.CreateIndex(
            name: "IX_Projects_TeamId",
            table: "Projects",
            column: "TeamId");

        migrationBuilder.CreateIndex(
            name: "IX_BoardConnections_TeamId_Name",
            table: "BoardConnections",
            columns: new[] { "TeamId", "Name" },
            unique: true);

        migrationBuilder.AddForeignKey(
            name: "FK_BoardConnections_Teams_TeamId",
            table: "BoardConnections",
            column: "TeamId",
            principalTable: "Teams",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_Projects_Teams_TeamId",
            table: "Projects",
            column: "TeamId",
            principalTable: "Teams",
            principalColumn: "Id",
            onDelete: ReferentialAction.SetNull);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_BoardConnections_Teams_TeamId",
            table: "BoardConnections");

        migrationBuilder.DropForeignKey(
            name: "FK_Projects_Teams_TeamId",
            table: "Projects");

        migrationBuilder.DropIndex(
            name: "IX_Projects_TeamId",
            table: "Projects");

        migrationBuilder.DropIndex(
            name: "IX_BoardConnections_TeamId_Name",
            table: "BoardConnections");

        migrationBuilder.DropColumn(
            name: "TeamId",
            table: "Projects");

        migrationBuilder.DropColumn(
            name: "TeamId",
            table: "BoardConnections");

        migrationBuilder.CreateIndex(
            name: "IX_BoardConnections_Name",
            table: "BoardConnections",
            column: "Name",
            unique: true);
    }
}
