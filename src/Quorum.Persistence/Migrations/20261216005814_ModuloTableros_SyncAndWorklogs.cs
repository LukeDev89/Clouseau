using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Quorum.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261216005814_ModuloTableros_SyncAndWorklogs : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_WorkItems_ProjectId_Source_ExternalId",
            table: "WorkItems");

        migrationBuilder.AddColumn<Guid>(
            name: "BoardConnectionId",
            table: "WorkItems",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Description",
            table: "WorkItems",
            type: "character varying(4000)",
            maxLength: 4000,
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "ProjectBoardLinkId",
            table: "WorkItems",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "ErrorCode",
            table: "SyncRuns",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ItemsDeactivated",
            table: "SyncRuns",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<string>(
            name: "Trigger",
            table: "SyncRuns",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "LastSyncErrorCode",
            table: "BoardConnections",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.CreateTable(
            name: "PublishedWorklogs",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TimeEntryId = table.Column<Guid>(type: "uuid", nullable: false),
                WorkItemId = table.Column<Guid>(type: "uuid", nullable: false),
                ConnectionId = table.Column<Guid>(type: "uuid", nullable: false),
                Provider = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                ExternalWorklogId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                Hours = table.Column<decimal>(type: "numeric(8,2)", precision: 8, scale: 2, nullable: false),
                RemainingSubtracted = table.Column<decimal>(type: "numeric(8,2)", precision: 8, scale: 2, nullable: false),
                PublishedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                LastError = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                Attempts = table.Column<int>(type: "integer", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PublishedWorklogs", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_WorkItems_BoardConnectionId",
            table: "WorkItems",
            column: "BoardConnectionId");

        migrationBuilder.CreateIndex(
            name: "IX_WorkItems_ProjectBoardLinkId",
            table: "WorkItems",
            column: "ProjectBoardLinkId");

        migrationBuilder.CreateIndex(
            name: "IX_WorkItems_ProjectId_BoardConnectionId_ExternalId",
            table: "WorkItems",
            columns: new[] { "ProjectId", "BoardConnectionId", "ExternalId" },
            unique: true,
            filter: "\"ExternalId\" IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_PublishedWorklogs_TimeEntryId",
            table: "PublishedWorklogs",
            column: "TimeEntryId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PublishedWorklogs_WorkItemId",
            table: "PublishedWorklogs",
            column: "WorkItemId");

        migrationBuilder.AddForeignKey(
            name: "FK_WorkItems_BoardConnections_BoardConnectionId",
            table: "WorkItems",
            column: "BoardConnectionId",
            principalTable: "BoardConnections",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_WorkItems_ProjectBoardLinks_ProjectBoardLinkId",
            table: "WorkItems",
            column: "ProjectBoardLinkId",
            principalTable: "ProjectBoardLinks",
            principalColumn: "Id",
            onDelete: ReferentialAction.SetNull);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_WorkItems_BoardConnections_BoardConnectionId",
            table: "WorkItems");

        migrationBuilder.DropForeignKey(
            name: "FK_WorkItems_ProjectBoardLinks_ProjectBoardLinkId",
            table: "WorkItems");

        migrationBuilder.DropTable(
            name: "PublishedWorklogs");

        migrationBuilder.DropIndex(
            name: "IX_WorkItems_BoardConnectionId",
            table: "WorkItems");

        migrationBuilder.DropIndex(
            name: "IX_WorkItems_ProjectBoardLinkId",
            table: "WorkItems");

        migrationBuilder.DropIndex(
            name: "IX_WorkItems_ProjectId_BoardConnectionId_ExternalId",
            table: "WorkItems");

        migrationBuilder.DropColumn(
            name: "BoardConnectionId",
            table: "WorkItems");

        migrationBuilder.DropColumn(
            name: "Description",
            table: "WorkItems");

        migrationBuilder.DropColumn(
            name: "ProjectBoardLinkId",
            table: "WorkItems");

        migrationBuilder.DropColumn(
            name: "ErrorCode",
            table: "SyncRuns");

        migrationBuilder.DropColumn(
            name: "ItemsDeactivated",
            table: "SyncRuns");

        migrationBuilder.DropColumn(
            name: "Trigger",
            table: "SyncRuns");

        migrationBuilder.DropColumn(
            name: "LastSyncErrorCode",
            table: "BoardConnections");

        migrationBuilder.CreateIndex(
            name: "IX_WorkItems_ProjectId_Source_ExternalId",
            table: "WorkItems",
            columns: new[] { "ProjectId", "Source", "ExternalId" },
            unique: true)
            .Annotation("Npgsql:NullsDistinct", false);
    }
}
