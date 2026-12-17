using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Quorum.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261217040043_WallAnnouncementsAndTeams : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // The wall keeps only the HR announcements and the team walls: the General and project channels go away with their content.
        migrationBuilder.Sql("""
            UPDATE "RagReports" SET "PostId" = NULL WHERE "PostId" IS NOT NULL;
            DELETE FROM "Reactions" r USING "Posts" p, "Channels" c
                WHERE c."Kind" IN ('General', 'Project') AND p."ChannelId" = c."Id"
                AND (r."TargetId" = p."Id" OR r."TargetId" IN (SELECT "Id" FROM "Comments" WHERE "PostId" = p."Id"));
            DELETE FROM "Mentions" m USING "Posts" p, "Channels" c
                WHERE c."Kind" IN ('General', 'Project') AND p."ChannelId" = c."Id"
                AND (m."TargetId" = p."Id" OR m."TargetId" IN (SELECT "Id" FROM "Comments" WHERE "PostId" = p."Id"));
            DELETE FROM "Comments" WHERE "ParentCommentId" IS NOT NULL AND "PostId" IN
                (SELECT p."Id" FROM "Posts" p JOIN "Channels" c ON c."Id" = p."ChannelId" WHERE c."Kind" IN ('General', 'Project'));
            DELETE FROM "Comments" WHERE "PostId" IN
                (SELECT p."Id" FROM "Posts" p JOIN "Channels" c ON c."Id" = p."ChannelId" WHERE c."Kind" IN ('General', 'Project'));
            DELETE FROM "PostAttachments" WHERE "PostId" IN
                (SELECT p."Id" FROM "Posts" p JOIN "Channels" c ON c."Id" = p."ChannelId" WHERE c."Kind" IN ('General', 'Project'));
            DELETE FROM "Posts" WHERE "ChannelId" IN (SELECT "Id" FROM "Channels" WHERE "Kind" IN ('General', 'Project'));
            DELETE FROM "ChannelReadStates" WHERE "ChannelId" IN (SELECT "Id" FROM "Channels" WHERE "Kind" IN ('General', 'Project'));
            DELETE FROM "Channels" WHERE "Kind" IN ('General', 'Project');
            UPDATE "Posts" SET "IsPinned" = FALSE WHERE "IsPinned" AND NOT "IsAnnouncement";
            """);

        migrationBuilder.DropForeignKey(
            name: "FK_Channels_Projects_ProjectId",
            table: "Channels");

        migrationBuilder.DropForeignKey(
            name: "FK_RagReports_Posts_PostId",
            table: "RagReports");

        migrationBuilder.DropIndex(
            name: "IX_RagReports_PostId",
            table: "RagReports");

        migrationBuilder.DropIndex(
            name: "IX_Posts_RelatedType_RelatedId",
            table: "Posts");

        migrationBuilder.DropIndex(
            name: "IX_Channels_ProjectId",
            table: "Channels");

        migrationBuilder.DropColumn(
            name: "PostId",
            table: "RagReports");

        migrationBuilder.DropColumn(
            name: "RelatedId",
            table: "Posts");

        migrationBuilder.DropColumn(
            name: "RelatedType",
            table: "Posts");

        migrationBuilder.DropColumn(
            name: "ProjectId",
            table: "Channels");

        migrationBuilder.CreateTable(
            name: "PostFormResponses",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                PostId = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                EditedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PostFormResponses", x => x.Id);
                table.ForeignKey(
                    name: "FK_PostFormResponses_Posts_PostId",
                    column: x => x.PostId,
                    principalTable: "Posts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_PostFormResponses_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "PostQuestions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                PostId = table.Column<Guid>(type: "uuid", nullable: false),
                Position = table.Column<int>(type: "integer", nullable: false),
                Text = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                Kind = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                Options = table.Column<List<string>>(type: "text[]", nullable: false),
                IsRequired = table.Column<bool>(type: "boolean", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PostQuestions", x => x.Id);
                table.ForeignKey(
                    name: "FK_PostQuestions_Posts_PostId",
                    column: x => x.PostId,
                    principalTable: "Posts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "PostFormAnswers",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ResponseId = table.Column<Guid>(type: "uuid", nullable: false),
                QuestionId = table.Column<Guid>(type: "uuid", nullable: false),
                Text = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                Options = table.Column<List<string>>(type: "text[]", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PostFormAnswers", x => x.Id);
                table.ForeignKey(
                    name: "FK_PostFormAnswers_PostFormResponses_ResponseId",
                    column: x => x.ResponseId,
                    principalTable: "PostFormResponses",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_PostFormAnswers_PostQuestions_QuestionId",
                    column: x => x.QuestionId,
                    principalTable: "PostQuestions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_PostFormAnswers_QuestionId",
            table: "PostFormAnswers",
            column: "QuestionId");

        migrationBuilder.CreateIndex(
            name: "IX_PostFormAnswers_ResponseId_QuestionId",
            table: "PostFormAnswers",
            columns: new[] { "ResponseId", "QuestionId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PostFormResponses_PostId_UserId",
            table: "PostFormResponses",
            columns: new[] { "PostId", "UserId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PostFormResponses_UserId",
            table: "PostFormResponses",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_PostQuestions_PostId_Position",
            table: "PostQuestions",
            columns: new[] { "PostId", "Position" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "PostFormAnswers");

        migrationBuilder.DropTable(
            name: "PostFormResponses");

        migrationBuilder.DropTable(
            name: "PostQuestions");

        migrationBuilder.AddColumn<Guid>(
            name: "PostId",
            table: "RagReports",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "RelatedId",
            table: "Posts",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "RelatedType",
            table: "Posts",
            type: "character varying(50)",
            maxLength: 50,
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "ProjectId",
            table: "Channels",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_RagReports_PostId",
            table: "RagReports",
            column: "PostId");

        migrationBuilder.CreateIndex(
            name: "IX_Posts_RelatedType_RelatedId",
            table: "Posts",
            columns: new[] { "RelatedType", "RelatedId" });

        migrationBuilder.CreateIndex(
            name: "IX_Channels_ProjectId",
            table: "Channels",
            column: "ProjectId",
            unique: true);

        migrationBuilder.AddForeignKey(
            name: "FK_Channels_Projects_ProjectId",
            table: "Channels",
            column: "ProjectId",
            principalTable: "Projects",
            principalColumn: "Id",
            onDelete: ReferentialAction.SetNull);

        migrationBuilder.AddForeignKey(
            name: "FK_RagReports_Posts_PostId",
            table: "RagReports",
            column: "PostId",
            principalTable: "Posts",
            principalColumn: "Id",
            onDelete: ReferentialAction.SetNull);
    }
}
