using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Quorum.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261216005634_ModuloHoras_GridTimerReminders : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<long>(
            name: "AccumulatedSeconds",
            table: "RunningTimers",
            type: "bigint",
            nullable: false,
            defaultValue: 0L);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "PausedAt",
            table: "RunningTimers",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "HoursReminderLogs",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                PersonId = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                ReferenceDate = table.Column<DateOnly>(type: "date", nullable: false),
                SentAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_HoursReminderLogs", x => x.Id);
                table.ForeignKey(
                    name: "FK_HoursReminderLogs_Persons_PersonId",
                    column: x => x.PersonId,
                    principalTable: "Persons",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "PinnedTimeRows",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                PersonId = table.Column<Guid>(type: "uuid", nullable: false),
                ProjectId = table.Column<Guid>(type: "uuid", nullable: false),
                WorkItemId = table.Column<Guid>(type: "uuid", nullable: true),
                ActivityTypeId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PinnedTimeRows", x => x.Id);
                table.ForeignKey(
                    name: "FK_PinnedTimeRows_ActivityTypes_ActivityTypeId",
                    column: x => x.ActivityTypeId,
                    principalTable: "ActivityTypes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_PinnedTimeRows_Persons_PersonId",
                    column: x => x.PersonId,
                    principalTable: "Persons",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_PinnedTimeRows_Projects_ProjectId",
                    column: x => x.ProjectId,
                    principalTable: "Projects",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_PinnedTimeRows_WorkItems_WorkItemId",
                    column: x => x.WorkItemId,
                    principalTable: "WorkItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "TimesheetRows",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TimesheetId = table.Column<Guid>(type: "uuid", nullable: false),
                ProjectId = table.Column<Guid>(type: "uuid", nullable: false),
                WorkItemId = table.Column<Guid>(type: "uuid", nullable: true),
                ActivityTypeId = table.Column<Guid>(type: "uuid", nullable: true),
                Order = table.Column<int>(type: "integer", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TimesheetRows", x => x.Id);
                table.ForeignKey(
                    name: "FK_TimesheetRows_ActivityTypes_ActivityTypeId",
                    column: x => x.ActivityTypeId,
                    principalTable: "ActivityTypes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_TimesheetRows_Projects_ProjectId",
                    column: x => x.ProjectId,
                    principalTable: "Projects",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_TimesheetRows_Timesheets_TimesheetId",
                    column: x => x.TimesheetId,
                    principalTable: "Timesheets",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_TimesheetRows_WorkItems_WorkItemId",
                    column: x => x.WorkItemId,
                    principalTable: "WorkItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_HoursReminderLogs_PersonId_Kind_ReferenceDate",
            table: "HoursReminderLogs",
            columns: new[] { "PersonId", "Kind", "ReferenceDate" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PinnedTimeRows_ActivityTypeId",
            table: "PinnedTimeRows",
            column: "ActivityTypeId");

        migrationBuilder.CreateIndex(
            name: "IX_PinnedTimeRows_PersonId",
            table: "PinnedTimeRows",
            column: "PersonId");

        migrationBuilder.CreateIndex(
            name: "IX_PinnedTimeRows_ProjectId",
            table: "PinnedTimeRows",
            column: "ProjectId");

        migrationBuilder.CreateIndex(
            name: "IX_PinnedTimeRows_WorkItemId",
            table: "PinnedTimeRows",
            column: "WorkItemId");

        migrationBuilder.CreateIndex(
            name: "IX_TimesheetRows_ActivityTypeId",
            table: "TimesheetRows",
            column: "ActivityTypeId");

        migrationBuilder.CreateIndex(
            name: "IX_TimesheetRows_ProjectId",
            table: "TimesheetRows",
            column: "ProjectId");

        migrationBuilder.CreateIndex(
            name: "IX_TimesheetRows_TimesheetId",
            table: "TimesheetRows",
            column: "TimesheetId");

        migrationBuilder.CreateIndex(
            name: "IX_TimesheetRows_WorkItemId",
            table: "TimesheetRows",
            column: "WorkItemId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "HoursReminderLogs");

        migrationBuilder.DropTable(
            name: "PinnedTimeRows");

        migrationBuilder.DropTable(
            name: "TimesheetRows");

        migrationBuilder.DropColumn(
            name: "AccumulatedSeconds",
            table: "RunningTimers");

        migrationBuilder.DropColumn(
            name: "PausedAt",
            table: "RunningTimers");
    }
}
