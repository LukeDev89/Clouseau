using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Quorum.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261216014647_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "AbsenceTypes",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                IsPaid = table.Column<bool>(type: "boolean", nullable: false),
                RequiresAttachment = table.Column<bool>(type: "boolean", nullable: false),
                MaxConsecutiveDays = table.Column<int>(type: "integer", nullable: true),
                MaxDaysPerYear = table.Column<int>(type: "integer", nullable: true),
                AnnualAllowanceDays = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: true),
                AllowanceStartsMonth = table.Column<int>(type: "integer", nullable: true),
                CountsWorkingDaysOnly = table.Column<bool>(type: "boolean", nullable: false),
                AllowHalfDay = table.Column<bool>(type: "boolean", nullable: false),
                AllowPastDates = table.Column<bool>(type: "boolean", nullable: false),
                HelperMessage = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                Color = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AbsenceTypes", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ActivityTypes",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                RequiresComment = table.Column<bool>(type: "boolean", nullable: false),
                IsBillableDefault = table.Column<bool>(type: "boolean", nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                Color = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ActivityTypes", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Assets",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                Type = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                Brand = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                Model = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                SerialNumber = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                Specs = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                PurchaseDate = table.Column<DateOnly>(type: "date", nullable: true),
                PurchaseCost = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                UsefulLifeMonths = table.Column<int>(type: "integer", nullable: false),
                Status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                Notes = table.Column<string>(type: "text", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Assets", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "BoardConnections",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                Provider = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                BaseUrl = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                UserEmail = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                EncryptedToken = table.Column<string>(type: "text", nullable: true),
                SprintField = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                StoryPointsField = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                PushHoursBack = table.Column<bool>(type: "boolean", nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                LastSyncAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                LastSyncStatus = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                LastSyncErrorCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                LastSyncError = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BoardConnections", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Clients",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                TaxId = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                Industry = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                Notes = table.Column<string>(type: "text", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Clients", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "CurrencyRates",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Date = table.Column<DateOnly>(type: "date", nullable: false),
                FromCurrency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                ToCurrency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                Rate = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                Source = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CurrencyRates", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "FeedbackCategories",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                Order = table.Column<int>(type: "integer", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_FeedbackCategories", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "FeedbackCycles",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                Status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_FeedbackCycles", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Holidays",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Date = table.Column<DateOnly>(type: "date", nullable: false),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Province = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Holidays", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "JobRoles",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Hierarchy = table.Column<int>(type: "integer", nullable: false),
                Color = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_JobRoles", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "MailOutboxes",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                To = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                Subject = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                HtmlBody = table.Column<string>(type: "text", nullable: false),
                Status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                Attempts = table.Column<int>(type: "integer", nullable: false),
                LastError = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                SentAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                NextAttemptAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                Category = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MailOutboxes", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "MailSettings",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Provider = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                Host = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                Port = table.Column<int>(type: "integer", nullable: false),
                User = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                EncryptedPassword = table.Column<string>(type: "text", nullable: true),
                FromAddress = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                FromName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                UseTls = table.Column<bool>(type: "boolean", nullable: false),
                TenantId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                ClientId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MailSettings", x => x.Id);
            });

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

        migrationBuilder.CreateTable(
            name: "RagFactors",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                Description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                Kind = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                MetricCode = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                AmberThreshold = table.Column<decimal>(type: "numeric(10,4)", precision: 10, scale: 4, nullable: true),
                RedThreshold = table.Column<decimal>(type: "numeric(10,4)", precision: 10, scale: 4, nullable: true),
                Weight = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                Order = table.Column<int>(type: "integer", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RagFactors", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Roles",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                IsSystem = table.Column<bool>(type: "boolean", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Roles", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Seniorities",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Order = table.Column<int>(type: "integer", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Seniorities", x => x.Id);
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
            name: "StoredFiles",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false),
                ContentType = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Size = table.Column<long>(type: "bigint", nullable: false),
                Sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Content = table.Column<byte[]>(type: "bytea", nullable: true),
                Path = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StoredFiles", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "SystemSettings",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Value = table.Column<string>(type: "text", nullable: true),
                Type = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SystemSettings", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "SyncRuns",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ConnectionId = table.Column<Guid>(type: "uuid", nullable: false),
                StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                FinishedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                Status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                ItemsUpserted = table.Column<int>(type: "integer", nullable: false),
                ItemsDeactivated = table.Column<int>(type: "integer", nullable: false),
                Trigger = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                ErrorCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                Error = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SyncRuns", x => x.Id);
                table.ForeignKey(
                    name: "FK_SyncRuns_BoardConnections_ConnectionId",
                    column: x => x.ConnectionId,
                    principalTable: "BoardConnections",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ClientContacts",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ClientId = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Email = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                Phone = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                Role = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                ReceivesServiceReport = table.Column<bool>(type: "boolean", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ClientContacts", x => x.Id);
                table.ForeignKey(
                    name: "FK_ClientContacts_Clients_ClientId",
                    column: x => x.ClientId,
                    principalTable: "Clients",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Contracts",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ClientId = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                EndDate = table.Column<DateOnly>(type: "date", nullable: true),
                BillingMode = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                MonthlyHours = table.Column<decimal>(type: "numeric(8,2)", precision: 8, scale: 2, nullable: true),
                TotalHours = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                FixedAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                MonthlyFee = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Contracts", x => x.Id);
                table.ForeignKey(
                    name: "FK_Contracts_Clients_ClientId",
                    column: x => x.ClientId,
                    principalTable: "Clients",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "FeedbackCriteria",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                CategoryId = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                Order = table.Column<int>(type: "integer", nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_FeedbackCriteria", x => x.Id);
                table.ForeignKey(
                    name: "FK_FeedbackCriteria_FeedbackCategories_CategoryId",
                    column: x => x.CategoryId,
                    principalTable: "FeedbackCategories",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "MailOutboxAttachments",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                MailOutboxId = table.Column<Guid>(type: "uuid", nullable: false),
                FileName = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false),
                ContentType = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                Content = table.Column<byte[]>(type: "bytea", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MailOutboxAttachments", x => x.Id);
                table.ForeignKey(
                    name: "FK_MailOutboxAttachments_MailOutboxes_MailOutboxId",
                    column: x => x.MailOutboxId,
                    principalTable: "MailOutboxes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "RolePermissions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                RoleId = table.Column<Guid>(type: "uuid", nullable: false),
                Permission = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RolePermissions", x => x.Id);
                table.ForeignKey(
                    name: "FK_RolePermissions_Roles_RoleId",
                    column: x => x.RoleId,
                    principalTable: "Roles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "CompanyProfiles",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                LegalName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                TaxId = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                LogoFileId = table.Column<Guid>(type: "uuid", nullable: true),
                DefaultCurrency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                ReportingCurrency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                WorkdayHours = table.Column<decimal>(type: "numeric(4,2)", precision: 4, scale: 2, nullable: false),
                WorkWeek = table.Column<int>(type: "integer", maxLength: 40, nullable: false),
                WeekStartsOn = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                Timezone = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                TimeEntryRules_AllowFutureDays = table.Column<bool>(type: "boolean", nullable: false),
                TimeEntryRules_LockAfterApproval = table.Column<bool>(type: "boolean", nullable: false),
                TimeEntryRules_MaxHoursPerDay = table.Column<decimal>(type: "numeric(4,2)", precision: 4, scale: 2, nullable: false),
                TimeEntryRules_RequireCommentOnOvertime = table.Column<bool>(type: "boolean", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CompanyProfiles", x => x.Id);
                table.ForeignKey(
                    name: "FK_CompanyProfiles_StoredFiles_LogoFileId",
                    column: x => x.LogoFileId,
                    principalTable: "StoredFiles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateTable(
            name: "Persons",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                FirstName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                LastName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Email = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Phone = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                DocumentNumber = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                BirthDate = table.Column<DateOnly>(type: "date", nullable: true),
                HireDate = table.Column<DateOnly>(type: "date", nullable: false),
                TerminationDate = table.Column<DateOnly>(type: "date", nullable: true),
                IsExternal = table.Column<bool>(type: "boolean", nullable: false),
                ExternalCompany = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                Province = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                Location = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                JobRoleId = table.Column<Guid>(type: "uuid", nullable: false),
                SeniorityId = table.Column<Guid>(type: "uuid", nullable: true),
                ManagerId = table.Column<Guid>(type: "uuid", nullable: true),
                AvatarFileId = table.Column<Guid>(type: "uuid", nullable: true),
                WorkdayHours = table.Column<decimal>(type: "numeric(4,2)", precision: 4, scale: 2, nullable: true),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Persons", x => x.Id);
                table.ForeignKey(
                    name: "FK_Persons_JobRoles_JobRoleId",
                    column: x => x.JobRoleId,
                    principalTable: "JobRoles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Persons_Persons_ManagerId",
                    column: x => x.ManagerId,
                    principalTable: "Persons",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_Persons_Seniorities_SeniorityId",
                    column: x => x.SeniorityId,
                    principalTable: "Seniorities",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Persons_StoredFiles_AvatarFileId",
                    column: x => x.AvatarFileId,
                    principalTable: "StoredFiles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateTable(
            name: "ContractRates",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ContractId = table.Column<Guid>(type: "uuid", nullable: false),
                JobRoleId = table.Column<Guid>(type: "uuid", nullable: true),
                SeniorityId = table.Column<Guid>(type: "uuid", nullable: true),
                HourlyRate = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ContractRates", x => x.Id);
                table.ForeignKey(
                    name: "FK_ContractRates_Contracts_ContractId",
                    column: x => x.ContractId,
                    principalTable: "Contracts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_ContractRates_JobRoles_JobRoleId",
                    column: x => x.JobRoleId,
                    principalTable: "JobRoles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ContractRates_Seniorities_SeniorityId",
                    column: x => x.SeniorityId,
                    principalTable: "Seniorities",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "AbsenceBalances",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                PersonId = table.Column<Guid>(type: "uuid", nullable: false),
                AbsenceTypeId = table.Column<Guid>(type: "uuid", nullable: false),
                Year = table.Column<int>(type: "integer", nullable: false),
                AllowanceDays = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
                CarriedOverDays = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
                AdjustmentDays = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
                Notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AbsenceBalances", x => x.Id);
                table.ForeignKey(
                    name: "FK_AbsenceBalances_AbsenceTypes_AbsenceTypeId",
                    column: x => x.AbsenceTypeId,
                    principalTable: "AbsenceTypes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_AbsenceBalances_Persons_PersonId",
                    column: x => x.PersonId,
                    principalTable: "Persons",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AssetAssignments",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                AssetId = table.Column<Guid>(type: "uuid", nullable: false),
                PersonId = table.Column<Guid>(type: "uuid", nullable: false),
                From = table.Column<DateOnly>(type: "date", nullable: false),
                To = table.Column<DateOnly>(type: "date", nullable: true),
                Notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AssetAssignments", x => x.Id);
                table.ForeignKey(
                    name: "FK_AssetAssignments_Assets_AssetId",
                    column: x => x.AssetId,
                    principalTable: "Assets",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_AssetAssignments_Persons_PersonId",
                    column: x => x.PersonId,
                    principalTable: "Persons",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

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
            name: "FeedbackReviews",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                CycleId = table.Column<Guid>(type: "uuid", nullable: false),
                PersonId = table.Column<Guid>(type: "uuid", nullable: false),
                ReviewerPersonId = table.Column<Guid>(type: "uuid", nullable: false),
                Status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                Strengths = table.Column<string>(type: "text", nullable: true),
                Improvements = table.Column<string>(type: "text", nullable: true),
                Goals = table.Column<string>(type: "text", nullable: true),
                SharedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                AcknowledgedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_FeedbackReviews", x => x.Id);
                table.ForeignKey(
                    name: "FK_FeedbackReviews_FeedbackCycles_CycleId",
                    column: x => x.CycleId,
                    principalTable: "FeedbackCycles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_FeedbackReviews_Persons_PersonId",
                    column: x => x.PersonId,
                    principalTable: "Persons",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_FeedbackReviews_Persons_ReviewerPersonId",
                    column: x => x.ReviewerPersonId,
                    principalTable: "Persons",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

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
            name: "PersonCostRates",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                PersonId = table.Column<Guid>(type: "uuid", nullable: false),
                ValidFrom = table.Column<DateOnly>(type: "date", nullable: false),
                MonthlyCost = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                MonthlyHours = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
                HourlyCost = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PersonCostRates", x => x.Id);
                table.ForeignKey(
                    name: "FK_PersonCostRates_Persons_PersonId",
                    column: x => x.PersonId,
                    principalTable: "Persons",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "PersonExternalAccounts",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                PersonId = table.Column<Guid>(type: "uuid", nullable: false),
                Provider = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                ExternalId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                DisplayName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                Email = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PersonExternalAccounts", x => x.Id);
                table.ForeignKey(
                    name: "FK_PersonExternalAccounts_Persons_PersonId",
                    column: x => x.PersonId,
                    principalTable: "Persons",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Projects",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Description = table.Column<string>(type: "text", nullable: true),
                ClientId = table.Column<Guid>(type: "uuid", nullable: true),
                ContractId = table.Column<Guid>(type: "uuid", nullable: true),
                ManagerPersonId = table.Column<Guid>(type: "uuid", nullable: true),
                StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                EndDate = table.Column<DateOnly>(type: "date", nullable: true),
                Status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                IsInternal = table.Column<bool>(type: "boolean", nullable: false),
                IsBillable = table.Column<bool>(type: "boolean", nullable: false),
                BudgetHours = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                BudgetAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                Color = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Projects", x => x.Id);
                table.ForeignKey(
                    name: "FK_Projects_Clients_ClientId",
                    column: x => x.ClientId,
                    principalTable: "Clients",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Projects_Contracts_ContractId",
                    column: x => x.ContractId,
                    principalTable: "Contracts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Projects_Persons_ManagerPersonId",
                    column: x => x.ManagerPersonId,
                    principalTable: "Persons",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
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

        migrationBuilder.CreateTable(
            name: "Teams",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                Description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                LeadPersonId = table.Column<Guid>(type: "uuid", nullable: true),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Teams", x => x.Id);
                table.ForeignKey(
                    name: "FK_Teams_Persons_LeadPersonId",
                    column: x => x.LeadPersonId,
                    principalTable: "Persons",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateTable(
            name: "Users",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Email = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                DisplayName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                PasswordHash = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                MustChangePassword = table.Column<bool>(type: "boolean", nullable: false),
                LastLoginAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                FailedLoginAttempts = table.Column<int>(type: "integer", nullable: false),
                LockoutEnd = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                PersonId = table.Column<Guid>(type: "uuid", nullable: true),
                PreferredCulture = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Users", x => x.Id);
                table.ForeignKey(
                    name: "FK_Users_Persons_PersonId",
                    column: x => x.PersonId,
                    principalTable: "Persons",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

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

        migrationBuilder.CreateTable(
            name: "FeedbackScores",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ReviewId = table.Column<Guid>(type: "uuid", nullable: false),
                CriterionId = table.Column<Guid>(type: "uuid", nullable: false),
                Rating = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                Comment = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_FeedbackScores", x => x.Id);
                table.ForeignKey(
                    name: "FK_FeedbackScores_FeedbackCriteria_CriterionId",
                    column: x => x.CriterionId,
                    principalTable: "FeedbackCriteria",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_FeedbackScores_FeedbackReviews_ReviewId",
                    column: x => x.ReviewId,
                    principalTable: "FeedbackReviews",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "OverheadCosts",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Month = table.Column<DateOnly>(type: "date", nullable: false),
                Category = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                ProjectId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OverheadCosts", x => x.Id);
                table.ForeignKey(
                    name: "FK_OverheadCosts_Projects_ProjectId",
                    column: x => x.ProjectId,
                    principalTable: "Projects",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ProjectAssignments",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ProjectId = table.Column<Guid>(type: "uuid", nullable: false),
                PersonId = table.Column<Guid>(type: "uuid", nullable: false),
                JobRoleId = table.Column<Guid>(type: "uuid", nullable: true),
                From = table.Column<DateOnly>(type: "date", nullable: false),
                To = table.Column<DateOnly>(type: "date", nullable: true),
                SoldAllocationPercent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                PlannedAllocationPercent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                BillRateOverride = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ProjectAssignments", x => x.Id);
                table.ForeignKey(
                    name: "FK_ProjectAssignments_JobRoles_JobRoleId",
                    column: x => x.JobRoleId,
                    principalTable: "JobRoles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ProjectAssignments_Persons_PersonId",
                    column: x => x.PersonId,
                    principalTable: "Persons",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ProjectAssignments_Projects_ProjectId",
                    column: x => x.ProjectId,
                    principalTable: "Projects",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ProjectBoardLinks",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ProjectId = table.Column<Guid>(type: "uuid", nullable: false),
                BoardConnectionId = table.Column<Guid>(type: "uuid", nullable: false),
                ExternalProjectId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                ExternalProjectName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                Filter = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                ImportClosedDays = table.Column<int>(type: "integer", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ProjectBoardLinks", x => x.Id);
                table.ForeignKey(
                    name: "FK_ProjectBoardLinks_BoardConnections_BoardConnectionId",
                    column: x => x.BoardConnectionId,
                    principalTable: "BoardConnections",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ProjectBoardLinks_Projects_ProjectId",
                    column: x => x.ProjectId,
                    principalTable: "Projects",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Channels",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                TeamId = table.Column<Guid>(type: "uuid", nullable: true),
                ProjectId = table.Column<Guid>(type: "uuid", nullable: true),
                IsArchived = table.Column<bool>(type: "boolean", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Channels", x => x.Id);
                table.ForeignKey(
                    name: "FK_Channels_Projects_ProjectId",
                    column: x => x.ProjectId,
                    principalTable: "Projects",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_Channels_Teams_TeamId",
                    column: x => x.TeamId,
                    principalTable: "Teams",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateTable(
            name: "TeamMembers",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TeamId = table.Column<Guid>(type: "uuid", nullable: false),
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
                table.PrimaryKey("PK_TeamMembers", x => x.Id);
                table.ForeignKey(
                    name: "FK_TeamMembers_Persons_PersonId",
                    column: x => x.PersonId,
                    principalTable: "Persons",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_TeamMembers_Teams_TeamId",
                    column: x => x.TeamId,
                    principalTable: "Teams",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AbsenceRequests",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                PersonId = table.Column<Guid>(type: "uuid", nullable: false),
                AbsenceTypeId = table.Column<Guid>(type: "uuid", nullable: false),
                StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                HalfDay = table.Column<bool>(type: "boolean", nullable: false),
                Days = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
                Comment = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                AttachmentFileId = table.Column<Guid>(type: "uuid", nullable: true),
                Status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                DecidedById = table.Column<Guid>(type: "uuid", nullable: true),
                DecidedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                DecisionComment = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                CancelledAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AbsenceRequests", x => x.Id);
                table.ForeignKey(
                    name: "FK_AbsenceRequests_AbsenceTypes_AbsenceTypeId",
                    column: x => x.AbsenceTypeId,
                    principalTable: "AbsenceTypes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_AbsenceRequests_Persons_PersonId",
                    column: x => x.PersonId,
                    principalTable: "Persons",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_AbsenceRequests_StoredFiles_AttachmentFileId",
                    column: x => x.AttachmentFileId,
                    principalTable: "StoredFiles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_AbsenceRequests_Users_DecidedById",
                    column: x => x.DecidedById,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateTable(
            name: "AuditLogs",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: true),
                UserName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                Action = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                EntityType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                EntityId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                Data = table.Column<string>(type: "jsonb", nullable: true),
                At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                IpAddress = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AuditLogs", x => x.Id);
                table.ForeignKey(
                    name: "FK_AuditLogs_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateTable(
            name: "FeedbackComments",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ReviewId = table.Column<Guid>(type: "uuid", nullable: false),
                AuthorUserId = table.Column<Guid>(type: "uuid", nullable: false),
                Body = table.Column<string>(type: "text", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_FeedbackComments", x => x.Id);
                table.ForeignKey(
                    name: "FK_FeedbackComments_FeedbackReviews_ReviewId",
                    column: x => x.ReviewId,
                    principalTable: "FeedbackReviews",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_FeedbackComments_Users_AuthorUserId",
                    column: x => x.AuthorUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "HrIncidents",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                SubjectPersonId = table.Column<Guid>(type: "uuid", nullable: false),
                ReporterUserId = table.Column<Guid>(type: "uuid", nullable: false),
                Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Description = table.Column<string>(type: "text", nullable: false),
                Category = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                OccurredOn = table.Column<DateOnly>(type: "date", nullable: false),
                Severity = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                Status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                ResolvedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                IsConfidential = table.Column<bool>(type: "boolean", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_HrIncidents", x => x.Id);
                table.ForeignKey(
                    name: "FK_HrIncidents_Persons_SubjectPersonId",
                    column: x => x.SubjectPersonId,
                    principalTable: "Persons",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_HrIncidents_Users_ReporterUserId",
                    column: x => x.ReporterUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Mentions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TargetType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                TargetId = table.Column<Guid>(type: "uuid", nullable: false),
                MentionedUserId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Mentions", x => x.Id);
                table.ForeignKey(
                    name: "FK_Mentions_Users_MentionedUserId",
                    column: x => x.MentionedUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "NotificationDigestStates",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                LastSentAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_NotificationDigestStates", x => x.Id);
                table.ForeignKey(
                    name: "FK_NotificationDigestStates_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "NotificationPreferences",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                InApp = table.Column<bool>(type: "boolean", nullable: false),
                Email = table.Column<bool>(type: "boolean", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_NotificationPreferences", x => x.Id);
                table.ForeignKey(
                    name: "FK_NotificationPreferences_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Notifications",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Title = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                Body = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                Link = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                IsRead = table.Column<bool>(type: "boolean", nullable: false),
                ReadAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Notifications", x => x.Id);
                table.ForeignKey(
                    name: "FK_Notifications_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "PasswordResetTokens",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                TokenHash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UsedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PasswordResetTokens", x => x.Id);
                table.ForeignKey(
                    name: "FK_PasswordResetTokens_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "PeriodCloses",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Year = table.Column<int>(type: "integer", nullable: false),
                Month = table.Column<int>(type: "integer", nullable: false),
                ClosedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ClosedById = table.Column<Guid>(type: "uuid", nullable: true),
                ReopenedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PeriodCloses", x => x.Id);
                table.CheckConstraint("CK_PeriodCloses_Month", "\"Month\" BETWEEN 1 AND 12");
                table.ForeignKey(
                    name: "FK_PeriodCloses_Users_ClosedById",
                    column: x => x.ClosedById,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateTable(
            name: "Reactions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TargetType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                TargetId = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                Emoji = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Reactions", x => x.Id);
                table.ForeignKey(
                    name: "FK_Reactions_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Timesheets",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                PersonId = table.Column<Guid>(type: "uuid", nullable: false),
                WeekStart = table.Column<DateOnly>(type: "date", nullable: false),
                Status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                SubmittedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                DecidedById = table.Column<Guid>(type: "uuid", nullable: true),
                DecidedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                RejectionReason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Timesheets", x => x.Id);
                table.ForeignKey(
                    name: "FK_Timesheets_Persons_PersonId",
                    column: x => x.PersonId,
                    principalTable: "Persons",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Timesheets_Users_DecidedById",
                    column: x => x.DecidedById,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateTable(
            name: "UserRoles",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                RoleId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UserRoles", x => x.Id);
                table.ForeignKey(
                    name: "FK_UserRoles_Roles_RoleId",
                    column: x => x.RoleId,
                    principalTable: "Roles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_UserRoles_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "UserSessions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                RefreshTokenHash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                PreviousRefreshTokenHash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                LastUsedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                RevokedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                RevokedReason = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                RememberMe = table.Column<bool>(type: "boolean", nullable: false),
                UserAgent = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                IpAddress = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UserSessions", x => x.Id);
                table.ForeignKey(
                    name: "FK_UserSessions_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "WorkItems",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ProjectId = table.Column<Guid>(type: "uuid", nullable: false),
                Source = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                BoardConnectionId = table.Column<Guid>(type: "uuid", nullable: true),
                ProjectBoardLinkId = table.Column<Guid>(type: "uuid", nullable: true),
                ExternalId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                ExternalKey = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                Url = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                Title = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                Description = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                Type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                State = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                StateCategory = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                AssigneeName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                AssigneePersonId = table.Column<Guid>(type: "uuid", nullable: true),
                SprintName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                SprintStart = table.Column<DateOnly>(type: "date", nullable: true),
                SprintEnd = table.Column<DateOnly>(type: "date", nullable: true),
                OriginalEstimateHours = table.Column<decimal>(type: "numeric(8,2)", precision: 8, scale: 2, nullable: true),
                RemainingHours = table.Column<decimal>(type: "numeric(8,2)", precision: 8, scale: 2, nullable: true),
                CompletedHours = table.Column<decimal>(type: "numeric(8,2)", precision: 8, scale: 2, nullable: true),
                StoryPoints = table.Column<decimal>(type: "numeric(8,2)", precision: 8, scale: 2, nullable: true),
                Priority = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                ParentExternalId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                ExternalChangedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ClosedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WorkItems", x => x.Id);
                table.ForeignKey(
                    name: "FK_WorkItems_BoardConnections_BoardConnectionId",
                    column: x => x.BoardConnectionId,
                    principalTable: "BoardConnections",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WorkItems_Persons_AssigneePersonId",
                    column: x => x.AssigneePersonId,
                    principalTable: "Persons",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_WorkItems_ProjectBoardLinks_ProjectBoardLinkId",
                    column: x => x.ProjectBoardLinkId,
                    principalTable: "ProjectBoardLinks",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_WorkItems_Projects_ProjectId",
                    column: x => x.ProjectId,
                    principalTable: "Projects",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ChannelReadStates",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ChannelId = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                LastReadAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ChannelReadStates", x => x.Id);
                table.ForeignKey(
                    name: "FK_ChannelReadStates_Channels_ChannelId",
                    column: x => x.ChannelId,
                    principalTable: "Channels",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_ChannelReadStates_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Posts",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ChannelId = table.Column<Guid>(type: "uuid", nullable: false),
                AuthorUserId = table.Column<Guid>(type: "uuid", nullable: false),
                Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                Body = table.Column<string>(type: "text", nullable: false),
                IsPinned = table.Column<bool>(type: "boolean", nullable: false),
                IsAnnouncement = table.Column<bool>(type: "boolean", nullable: false),
                EditedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                RelatedType = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                RelatedId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Posts", x => x.Id);
                table.ForeignKey(
                    name: "FK_Posts_Channels_ChannelId",
                    column: x => x.ChannelId,
                    principalTable: "Channels",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Posts_Users_AuthorUserId",
                    column: x => x.AuthorUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "HrIncidentNotes",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                IncidentId = table.Column<Guid>(type: "uuid", nullable: false),
                AuthorUserId = table.Column<Guid>(type: "uuid", nullable: false),
                Body = table.Column<string>(type: "text", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_HrIncidentNotes", x => x.Id);
                table.ForeignKey(
                    name: "FK_HrIncidentNotes_HrIncidents_IncidentId",
                    column: x => x.IncidentId,
                    principalTable: "HrIncidents",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_HrIncidentNotes_Users_AuthorUserId",
                    column: x => x.AuthorUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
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
            name: "RunningTimers",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                PersonId = table.Column<Guid>(type: "uuid", nullable: false),
                ProjectId = table.Column<Guid>(type: "uuid", nullable: false),
                WorkItemId = table.Column<Guid>(type: "uuid", nullable: true),
                ActivityTypeId = table.Column<Guid>(type: "uuid", nullable: true),
                StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                AccumulatedSeconds = table.Column<long>(type: "bigint", nullable: false),
                PausedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                Comment = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RunningTimers", x => x.Id);
                table.ForeignKey(
                    name: "FK_RunningTimers_ActivityTypes_ActivityTypeId",
                    column: x => x.ActivityTypeId,
                    principalTable: "ActivityTypes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_RunningTimers_Persons_PersonId",
                    column: x => x.PersonId,
                    principalTable: "Persons",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_RunningTimers_Projects_ProjectId",
                    column: x => x.ProjectId,
                    principalTable: "Projects",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_RunningTimers_WorkItems_WorkItemId",
                    column: x => x.WorkItemId,
                    principalTable: "WorkItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateTable(
            name: "TimeEntries",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TimesheetId = table.Column<Guid>(type: "uuid", nullable: false),
                PersonId = table.Column<Guid>(type: "uuid", nullable: false),
                Date = table.Column<DateOnly>(type: "date", nullable: false),
                ProjectId = table.Column<Guid>(type: "uuid", nullable: false),
                WorkItemId = table.Column<Guid>(type: "uuid", nullable: true),
                ActivityTypeId = table.Column<Guid>(type: "uuid", nullable: true),
                Hours = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                Comment = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                IsBillable = table.Column<bool>(type: "boolean", nullable: false),
                ExternalSyncedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ExternalWorklogId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TimeEntries", x => x.Id);
                table.CheckConstraint("CK_TimeEntries_Hours", "\"Hours\" > 0");
                table.ForeignKey(
                    name: "FK_TimeEntries_ActivityTypes_ActivityTypeId",
                    column: x => x.ActivityTypeId,
                    principalTable: "ActivityTypes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_TimeEntries_Persons_PersonId",
                    column: x => x.PersonId,
                    principalTable: "Persons",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_TimeEntries_Projects_ProjectId",
                    column: x => x.ProjectId,
                    principalTable: "Projects",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_TimeEntries_Timesheets_TimesheetId",
                    column: x => x.TimesheetId,
                    principalTable: "Timesheets",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_TimeEntries_WorkItems_WorkItemId",
                    column: x => x.WorkItemId,
                    principalTable: "WorkItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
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

        migrationBuilder.CreateTable(
            name: "Comments",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                PostId = table.Column<Guid>(type: "uuid", nullable: false),
                ParentCommentId = table.Column<Guid>(type: "uuid", nullable: true),
                AuthorUserId = table.Column<Guid>(type: "uuid", nullable: false),
                Body = table.Column<string>(type: "text", nullable: false),
                EditedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Comments", x => x.Id);
                table.ForeignKey(
                    name: "FK_Comments_Comments_ParentCommentId",
                    column: x => x.ParentCommentId,
                    principalTable: "Comments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Comments_Posts_PostId",
                    column: x => x.PostId,
                    principalTable: "Posts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_Comments_Users_AuthorUserId",
                    column: x => x.AuthorUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "PostAttachments",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                PostId = table.Column<Guid>(type: "uuid", nullable: false),
                FileId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PostAttachments", x => x.Id);
                table.ForeignKey(
                    name: "FK_PostAttachments_Posts_PostId",
                    column: x => x.PostId,
                    principalTable: "Posts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_PostAttachments_StoredFiles_FileId",
                    column: x => x.FileId,
                    principalTable: "StoredFiles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "RagReports",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ProjectId = table.Column<Guid>(type: "uuid", nullable: false),
                WeekStart = table.Column<DateOnly>(type: "date", nullable: false),
                ComputedStatus = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                OverallStatus = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                OverrideReason = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                Summary = table.Column<string>(type: "text", nullable: true),
                Achievements = table.Column<string>(type: "text", nullable: true),
                Risks = table.Column<string>(type: "text", nullable: true),
                NextSteps = table.Column<string>(type: "text", nullable: true),
                AuthorUserId = table.Column<Guid>(type: "uuid", nullable: false),
                PublishedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                PostId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RagReports", x => x.Id);
                table.ForeignKey(
                    name: "FK_RagReports_Posts_PostId",
                    column: x => x.PostId,
                    principalTable: "Posts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_RagReports_Projects_ProjectId",
                    column: x => x.ProjectId,
                    principalTable: "Projects",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_RagReports_Users_AuthorUserId",
                    column: x => x.AuthorUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "RagReportItems",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                RagReportId = table.Column<Guid>(type: "uuid", nullable: false),
                RagFactorId = table.Column<Guid>(type: "uuid", nullable: false),
                Status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                Value = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                Comment = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RagReportItems", x => x.Id);
                table.ForeignKey(
                    name: "FK_RagReportItems_RagFactors_RagFactorId",
                    column: x => x.RagFactorId,
                    principalTable: "RagFactors",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_RagReportItems_RagReports_RagReportId",
                    column: x => x.RagReportId,
                    principalTable: "RagReports",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_AbsenceBalanceAdjustments_AbsenceBalanceId",
            table: "AbsenceBalanceAdjustments",
            column: "AbsenceBalanceId");

        migrationBuilder.CreateIndex(
            name: "IX_AbsenceBalances_AbsenceTypeId",
            table: "AbsenceBalances",
            column: "AbsenceTypeId");

        migrationBuilder.CreateIndex(
            name: "IX_AbsenceBalances_PersonId_AbsenceTypeId_Year",
            table: "AbsenceBalances",
            columns: new[] { "PersonId", "AbsenceTypeId", "Year" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AbsenceRequests_AbsenceTypeId",
            table: "AbsenceRequests",
            column: "AbsenceTypeId");

        migrationBuilder.CreateIndex(
            name: "IX_AbsenceRequests_AttachmentFileId",
            table: "AbsenceRequests",
            column: "AttachmentFileId");

        migrationBuilder.CreateIndex(
            name: "IX_AbsenceRequests_DecidedById",
            table: "AbsenceRequests",
            column: "DecidedById");

        migrationBuilder.CreateIndex(
            name: "IX_AbsenceRequests_PersonId_StartDate",
            table: "AbsenceRequests",
            columns: new[] { "PersonId", "StartDate" });

        migrationBuilder.CreateIndex(
            name: "IX_AbsenceRequests_Status",
            table: "AbsenceRequests",
            column: "Status");

        migrationBuilder.CreateIndex(
            name: "IX_AbsenceTypes_Name",
            table: "AbsenceTypes",
            column: "Name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ActivityTypes_Name",
            table: "ActivityTypes",
            column: "Name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AssetAssignments_AssetId",
            table: "AssetAssignments",
            column: "AssetId");

        migrationBuilder.CreateIndex(
            name: "IX_AssetAssignments_PersonId",
            table: "AssetAssignments",
            column: "PersonId");

        migrationBuilder.CreateIndex(
            name: "IX_AssetEvents_AssetId_At",
            table: "AssetEvents",
            columns: new[] { "AssetId", "At" });

        migrationBuilder.CreateIndex(
            name: "IX_AssetEvents_PersonId",
            table: "AssetEvents",
            column: "PersonId");

        migrationBuilder.CreateIndex(
            name: "IX_Assets_Code",
            table: "Assets",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Assets_SerialNumber",
            table: "Assets",
            column: "SerialNumber");

        migrationBuilder.CreateIndex(
            name: "IX_AuditLogs_Action",
            table: "AuditLogs",
            column: "Action");

        migrationBuilder.CreateIndex(
            name: "IX_AuditLogs_At",
            table: "AuditLogs",
            column: "At");

        migrationBuilder.CreateIndex(
            name: "IX_AuditLogs_EntityType_EntityId",
            table: "AuditLogs",
            columns: new[] { "EntityType", "EntityId" });

        migrationBuilder.CreateIndex(
            name: "IX_AuditLogs_UserId",
            table: "AuditLogs",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_BoardConnections_Name",
            table: "BoardConnections",
            column: "Name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ChannelReadStates_ChannelId_UserId",
            table: "ChannelReadStates",
            columns: new[] { "ChannelId", "UserId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ChannelReadStates_UserId",
            table: "ChannelReadStates",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_Channels_Kind",
            table: "Channels",
            column: "Kind");

        migrationBuilder.CreateIndex(
            name: "IX_Channels_ProjectId",
            table: "Channels",
            column: "ProjectId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Channels_TeamId",
            table: "Channels",
            column: "TeamId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ClientContacts_ClientId",
            table: "ClientContacts",
            column: "ClientId");

        migrationBuilder.CreateIndex(
            name: "IX_Clients_Name",
            table: "Clients",
            column: "Name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Comments_AuthorUserId",
            table: "Comments",
            column: "AuthorUserId");

        migrationBuilder.CreateIndex(
            name: "IX_Comments_ParentCommentId",
            table: "Comments",
            column: "ParentCommentId");

        migrationBuilder.CreateIndex(
            name: "IX_Comments_PostId_CreatedAt",
            table: "Comments",
            columns: new[] { "PostId", "CreatedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_CompanyProfiles_LogoFileId",
            table: "CompanyProfiles",
            column: "LogoFileId");

        migrationBuilder.CreateIndex(
            name: "IX_ContractRates_ContractId_JobRoleId_SeniorityId",
            table: "ContractRates",
            columns: new[] { "ContractId", "JobRoleId", "SeniorityId" });

        migrationBuilder.CreateIndex(
            name: "IX_ContractRates_JobRoleId",
            table: "ContractRates",
            column: "JobRoleId");

        migrationBuilder.CreateIndex(
            name: "IX_ContractRates_SeniorityId",
            table: "ContractRates",
            column: "SeniorityId");

        migrationBuilder.CreateIndex(
            name: "IX_Contracts_ClientId",
            table: "Contracts",
            column: "ClientId");

        migrationBuilder.CreateIndex(
            name: "IX_Contracts_Code",
            table: "Contracts",
            column: "Code");

        migrationBuilder.CreateIndex(
            name: "IX_CurrencyRates_Date_FromCurrency_ToCurrency",
            table: "CurrencyRates",
            columns: new[] { "Date", "FromCurrency", "ToCurrency" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_FeedbackCategories_Name",
            table: "FeedbackCategories",
            column: "Name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_FeedbackComments_AuthorUserId",
            table: "FeedbackComments",
            column: "AuthorUserId");

        migrationBuilder.CreateIndex(
            name: "IX_FeedbackComments_ReviewId",
            table: "FeedbackComments",
            column: "ReviewId");

        migrationBuilder.CreateIndex(
            name: "IX_FeedbackCriteria_CategoryId",
            table: "FeedbackCriteria",
            column: "CategoryId");

        migrationBuilder.CreateIndex(
            name: "IX_FeedbackReviews_CycleId_PersonId_ReviewerPersonId",
            table: "FeedbackReviews",
            columns: new[] { "CycleId", "PersonId", "ReviewerPersonId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_FeedbackReviews_PersonId",
            table: "FeedbackReviews",
            column: "PersonId");

        migrationBuilder.CreateIndex(
            name: "IX_FeedbackReviews_ReviewerPersonId",
            table: "FeedbackReviews",
            column: "ReviewerPersonId");

        migrationBuilder.CreateIndex(
            name: "IX_FeedbackScores_CriterionId",
            table: "FeedbackScores",
            column: "CriterionId");

        migrationBuilder.CreateIndex(
            name: "IX_FeedbackScores_ReviewId_CriterionId",
            table: "FeedbackScores",
            columns: new[] { "ReviewId", "CriterionId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Holidays_Date_Province",
            table: "Holidays",
            columns: new[] { "Date", "Province" },
            unique: true)
            .Annotation("Npgsql:NullsDistinct", false);

        migrationBuilder.CreateIndex(
            name: "IX_HoursReminderLogs_PersonId_Kind_ReferenceDate",
            table: "HoursReminderLogs",
            columns: new[] { "PersonId", "Kind", "ReferenceDate" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_HrIncidentNotes_AuthorUserId",
            table: "HrIncidentNotes",
            column: "AuthorUserId");

        migrationBuilder.CreateIndex(
            name: "IX_HrIncidentNotes_IncidentId",
            table: "HrIncidentNotes",
            column: "IncidentId");

        migrationBuilder.CreateIndex(
            name: "IX_HrIncidents_ReporterUserId",
            table: "HrIncidents",
            column: "ReporterUserId");

        migrationBuilder.CreateIndex(
            name: "IX_HrIncidents_Status",
            table: "HrIncidents",
            column: "Status");

        migrationBuilder.CreateIndex(
            name: "IX_HrIncidents_SubjectPersonId",
            table: "HrIncidents",
            column: "SubjectPersonId");

        migrationBuilder.CreateIndex(
            name: "IX_JobRoles_Name",
            table: "JobRoles",
            column: "Name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_MailOutboxAttachments_MailOutboxId",
            table: "MailOutboxAttachments",
            column: "MailOutboxId");

        migrationBuilder.CreateIndex(
            name: "IX_MailOutboxes_Status_NextAttemptAt",
            table: "MailOutboxes",
            columns: new[] { "Status", "NextAttemptAt" });

        migrationBuilder.CreateIndex(
            name: "IX_Mentions_MentionedUserId",
            table: "Mentions",
            column: "MentionedUserId");

        migrationBuilder.CreateIndex(
            name: "IX_Mentions_TargetType_TargetId",
            table: "Mentions",
            columns: new[] { "TargetType", "TargetId" });

        migrationBuilder.CreateIndex(
            name: "IX_NotificationDigestStates_UserId",
            table: "NotificationDigestStates",
            column: "UserId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_NotificationPreferences_UserId_Kind",
            table: "NotificationPreferences",
            columns: new[] { "UserId", "Kind" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Notifications_UserId_IsRead_CreatedAt",
            table: "Notifications",
            columns: new[] { "UserId", "IsRead", "CreatedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_OverheadCosts_Month",
            table: "OverheadCosts",
            column: "Month");

        migrationBuilder.CreateIndex(
            name: "IX_OverheadCosts_ProjectId",
            table: "OverheadCosts",
            column: "ProjectId");

        migrationBuilder.CreateIndex(
            name: "IX_PasswordResetTokens_TokenHash",
            table: "PasswordResetTokens",
            column: "TokenHash",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PasswordResetTokens_UserId",
            table: "PasswordResetTokens",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_PeriodCloses_ClosedById",
            table: "PeriodCloses",
            column: "ClosedById");

        migrationBuilder.CreateIndex(
            name: "IX_PeriodCloses_Year_Month",
            table: "PeriodCloses",
            columns: new[] { "Year", "Month" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PersonCostRates_PersonId_ValidFrom",
            table: "PersonCostRates",
            columns: new[] { "PersonId", "ValidFrom" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PersonExternalAccounts_PersonId",
            table: "PersonExternalAccounts",
            column: "PersonId");

        migrationBuilder.CreateIndex(
            name: "IX_PersonExternalAccounts_Provider_ExternalId",
            table: "PersonExternalAccounts",
            columns: new[] { "Provider", "ExternalId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Persons_AvatarFileId",
            table: "Persons",
            column: "AvatarFileId");

        migrationBuilder.CreateIndex(
            name: "IX_Persons_Email",
            table: "Persons",
            column: "Email");

        migrationBuilder.CreateIndex(
            name: "IX_Persons_JobRoleId",
            table: "Persons",
            column: "JobRoleId");

        migrationBuilder.CreateIndex(
            name: "IX_Persons_LastName_FirstName",
            table: "Persons",
            columns: new[] { "LastName", "FirstName" });

        migrationBuilder.CreateIndex(
            name: "IX_Persons_ManagerId",
            table: "Persons",
            column: "ManagerId");

        migrationBuilder.CreateIndex(
            name: "IX_Persons_SeniorityId",
            table: "Persons",
            column: "SeniorityId");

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
            name: "IX_PostAttachments_FileId",
            table: "PostAttachments",
            column: "FileId");

        migrationBuilder.CreateIndex(
            name: "IX_PostAttachments_PostId",
            table: "PostAttachments",
            column: "PostId");

        migrationBuilder.CreateIndex(
            name: "IX_Posts_AuthorUserId",
            table: "Posts",
            column: "AuthorUserId");

        migrationBuilder.CreateIndex(
            name: "IX_Posts_ChannelId_CreatedAt",
            table: "Posts",
            columns: new[] { "ChannelId", "CreatedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_Posts_CreatedAt",
            table: "Posts",
            column: "CreatedAt");

        migrationBuilder.CreateIndex(
            name: "IX_Posts_RelatedType_RelatedId",
            table: "Posts",
            columns: new[] { "RelatedType", "RelatedId" });

        migrationBuilder.CreateIndex(
            name: "IX_ProjectAssignments_JobRoleId",
            table: "ProjectAssignments",
            column: "JobRoleId");

        migrationBuilder.CreateIndex(
            name: "IX_ProjectAssignments_PersonId",
            table: "ProjectAssignments",
            column: "PersonId");

        migrationBuilder.CreateIndex(
            name: "IX_ProjectAssignments_ProjectId_PersonId",
            table: "ProjectAssignments",
            columns: new[] { "ProjectId", "PersonId" });

        migrationBuilder.CreateIndex(
            name: "IX_ProjectBoardLinks_BoardConnectionId",
            table: "ProjectBoardLinks",
            column: "BoardConnectionId");

        migrationBuilder.CreateIndex(
            name: "IX_ProjectBoardLinks_ProjectId",
            table: "ProjectBoardLinks",
            column: "ProjectId");

        migrationBuilder.CreateIndex(
            name: "IX_Projects_ClientId",
            table: "Projects",
            column: "ClientId");

        migrationBuilder.CreateIndex(
            name: "IX_Projects_Code",
            table: "Projects",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Projects_ContractId",
            table: "Projects",
            column: "ContractId");

        migrationBuilder.CreateIndex(
            name: "IX_Projects_ManagerPersonId",
            table: "Projects",
            column: "ManagerPersonId");

        migrationBuilder.CreateIndex(
            name: "IX_Projects_Status",
            table: "Projects",
            column: "Status");

        migrationBuilder.CreateIndex(
            name: "IX_PublishedWorklogs_TimeEntryId",
            table: "PublishedWorklogs",
            column: "TimeEntryId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PublishedWorklogs_WorkItemId",
            table: "PublishedWorklogs",
            column: "WorkItemId");

        migrationBuilder.CreateIndex(
            name: "IX_RagFactors_Name",
            table: "RagFactors",
            column: "Name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_RagReportItems_RagFactorId",
            table: "RagReportItems",
            column: "RagFactorId");

        migrationBuilder.CreateIndex(
            name: "IX_RagReportItems_RagReportId_RagFactorId",
            table: "RagReportItems",
            columns: new[] { "RagReportId", "RagFactorId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_RagReports_AuthorUserId",
            table: "RagReports",
            column: "AuthorUserId");

        migrationBuilder.CreateIndex(
            name: "IX_RagReports_PostId",
            table: "RagReports",
            column: "PostId");

        migrationBuilder.CreateIndex(
            name: "IX_RagReports_ProjectId_WeekStart",
            table: "RagReports",
            columns: new[] { "ProjectId", "WeekStart" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Reactions_TargetType_TargetId_UserId_Emoji",
            table: "Reactions",
            columns: new[] { "TargetType", "TargetId", "UserId", "Emoji" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Reactions_UserId",
            table: "Reactions",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_RolePermissions_RoleId_Permission",
            table: "RolePermissions",
            columns: new[] { "RoleId", "Permission" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Roles_Name",
            table: "Roles",
            column: "Name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_RunningTimers_ActivityTypeId",
            table: "RunningTimers",
            column: "ActivityTypeId");

        migrationBuilder.CreateIndex(
            name: "IX_RunningTimers_PersonId",
            table: "RunningTimers",
            column: "PersonId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_RunningTimers_ProjectId",
            table: "RunningTimers",
            column: "ProjectId");

        migrationBuilder.CreateIndex(
            name: "IX_RunningTimers_WorkItemId",
            table: "RunningTimers",
            column: "WorkItemId");

        migrationBuilder.CreateIndex(
            name: "IX_Seniorities_Name",
            table: "Seniorities",
            column: "Name",
            unique: true);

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

        migrationBuilder.CreateIndex(
            name: "IX_StoredFiles_Sha256",
            table: "StoredFiles",
            column: "Sha256");

        migrationBuilder.CreateIndex(
            name: "IX_SyncRuns_ConnectionId_StartedAt",
            table: "SyncRuns",
            columns: new[] { "ConnectionId", "StartedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_SystemSettings_Key",
            table: "SystemSettings",
            column: "Key",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_TeamMembers_PersonId",
            table: "TeamMembers",
            column: "PersonId");

        migrationBuilder.CreateIndex(
            name: "IX_TeamMembers_TeamId_PersonId",
            table: "TeamMembers",
            columns: new[] { "TeamId", "PersonId" });

        migrationBuilder.CreateIndex(
            name: "IX_Teams_LeadPersonId",
            table: "Teams",
            column: "LeadPersonId");

        migrationBuilder.CreateIndex(
            name: "IX_Teams_Name",
            table: "Teams",
            column: "Name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_TimeEntries_ActivityTypeId",
            table: "TimeEntries",
            column: "ActivityTypeId");

        migrationBuilder.CreateIndex(
            name: "IX_TimeEntries_PersonId_Date",
            table: "TimeEntries",
            columns: new[] { "PersonId", "Date" });

        migrationBuilder.CreateIndex(
            name: "IX_TimeEntries_ProjectId_Date",
            table: "TimeEntries",
            columns: new[] { "ProjectId", "Date" });

        migrationBuilder.CreateIndex(
            name: "IX_TimeEntries_TimesheetId",
            table: "TimeEntries",
            column: "TimesheetId");

        migrationBuilder.CreateIndex(
            name: "IX_TimeEntries_WorkItemId",
            table: "TimeEntries",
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

        migrationBuilder.CreateIndex(
            name: "IX_Timesheets_DecidedById",
            table: "Timesheets",
            column: "DecidedById");

        migrationBuilder.CreateIndex(
            name: "IX_Timesheets_PersonId_WeekStart",
            table: "Timesheets",
            columns: new[] { "PersonId", "WeekStart" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Timesheets_Status",
            table: "Timesheets",
            column: "Status");

        migrationBuilder.CreateIndex(
            name: "IX_UserRoles_RoleId",
            table: "UserRoles",
            column: "RoleId");

        migrationBuilder.CreateIndex(
            name: "IX_UserRoles_UserId_RoleId",
            table: "UserRoles",
            columns: new[] { "UserId", "RoleId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Users_Email",
            table: "Users",
            column: "Email");

        migrationBuilder.CreateIndex(
            name: "IX_Users_PersonId",
            table: "Users",
            column: "PersonId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Users_UserName",
            table: "Users",
            column: "UserName",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_UserSessions_PreviousRefreshTokenHash",
            table: "UserSessions",
            column: "PreviousRefreshTokenHash");

        migrationBuilder.CreateIndex(
            name: "IX_UserSessions_RefreshTokenHash",
            table: "UserSessions",
            column: "RefreshTokenHash",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_UserSessions_UserId_RevokedAt",
            table: "UserSessions",
            columns: new[] { "UserId", "RevokedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_WorkItems_AssigneePersonId_IsActive",
            table: "WorkItems",
            columns: new[] { "AssigneePersonId", "IsActive" });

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
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "AbsenceBalanceAdjustments");

        migrationBuilder.DropTable(
            name: "AbsenceRequests");

        migrationBuilder.DropTable(
            name: "AssetAssignments");

        migrationBuilder.DropTable(
            name: "AssetEvents");

        migrationBuilder.DropTable(
            name: "AuditLogs");

        migrationBuilder.DropTable(
            name: "ChannelReadStates");

        migrationBuilder.DropTable(
            name: "ClientContacts");

        migrationBuilder.DropTable(
            name: "Comments");

        migrationBuilder.DropTable(
            name: "CompanyProfiles");

        migrationBuilder.DropTable(
            name: "ContractRates");

        migrationBuilder.DropTable(
            name: "CurrencyRates");

        migrationBuilder.DropTable(
            name: "FeedbackComments");

        migrationBuilder.DropTable(
            name: "FeedbackScores");

        migrationBuilder.DropTable(
            name: "Holidays");

        migrationBuilder.DropTable(
            name: "HoursReminderLogs");

        migrationBuilder.DropTable(
            name: "HrIncidentNotes");

        migrationBuilder.DropTable(
            name: "MailOutboxAttachments");

        migrationBuilder.DropTable(
            name: "MailSettings");

        migrationBuilder.DropTable(
            name: "Mentions");

        migrationBuilder.DropTable(
            name: "NotificationDigestStates");

        migrationBuilder.DropTable(
            name: "NotificationPreferences");

        migrationBuilder.DropTable(
            name: "Notifications");

        migrationBuilder.DropTable(
            name: "OverheadCosts");

        migrationBuilder.DropTable(
            name: "PasswordResetTokens");

        migrationBuilder.DropTable(
            name: "PeriodCloses");

        migrationBuilder.DropTable(
            name: "PersonCostRates");

        migrationBuilder.DropTable(
            name: "PersonExternalAccounts");

        migrationBuilder.DropTable(
            name: "PinnedTimeRows");

        migrationBuilder.DropTable(
            name: "PostAttachments");

        migrationBuilder.DropTable(
            name: "ProjectAssignments");

        migrationBuilder.DropTable(
            name: "PublishedWorklogs");

        migrationBuilder.DropTable(
            name: "RagReportItems");

        migrationBuilder.DropTable(
            name: "Reactions");

        migrationBuilder.DropTable(
            name: "RolePermissions");

        migrationBuilder.DropTable(
            name: "RunningTimers");

        migrationBuilder.DropTable(
            name: "SoftwareSubscriptionAssignments");

        migrationBuilder.DropTable(
            name: "SyncRuns");

        migrationBuilder.DropTable(
            name: "SystemSettings");

        migrationBuilder.DropTable(
            name: "TeamMembers");

        migrationBuilder.DropTable(
            name: "TimeEntries");

        migrationBuilder.DropTable(
            name: "TimesheetRows");

        migrationBuilder.DropTable(
            name: "UserRoles");

        migrationBuilder.DropTable(
            name: "UserSessions");

        migrationBuilder.DropTable(
            name: "AbsenceBalances");

        migrationBuilder.DropTable(
            name: "Assets");

        migrationBuilder.DropTable(
            name: "FeedbackCriteria");

        migrationBuilder.DropTable(
            name: "FeedbackReviews");

        migrationBuilder.DropTable(
            name: "HrIncidents");

        migrationBuilder.DropTable(
            name: "MailOutboxes");

        migrationBuilder.DropTable(
            name: "RagFactors");

        migrationBuilder.DropTable(
            name: "RagReports");

        migrationBuilder.DropTable(
            name: "SoftwareSubscriptions");

        migrationBuilder.DropTable(
            name: "ActivityTypes");

        migrationBuilder.DropTable(
            name: "Timesheets");

        migrationBuilder.DropTable(
            name: "WorkItems");

        migrationBuilder.DropTable(
            name: "Roles");

        migrationBuilder.DropTable(
            name: "AbsenceTypes");

        migrationBuilder.DropTable(
            name: "FeedbackCategories");

        migrationBuilder.DropTable(
            name: "FeedbackCycles");

        migrationBuilder.DropTable(
            name: "Posts");

        migrationBuilder.DropTable(
            name: "ProjectBoardLinks");

        migrationBuilder.DropTable(
            name: "Channels");

        migrationBuilder.DropTable(
            name: "Users");

        migrationBuilder.DropTable(
            name: "BoardConnections");

        migrationBuilder.DropTable(
            name: "Projects");

        migrationBuilder.DropTable(
            name: "Teams");

        migrationBuilder.DropTable(
            name: "Contracts");

        migrationBuilder.DropTable(
            name: "Persons");

        migrationBuilder.DropTable(
            name: "Clients");

        migrationBuilder.DropTable(
            name: "JobRoles");

        migrationBuilder.DropTable(
            name: "Seniorities");

        migrationBuilder.DropTable(
            name: "StoredFiles");
    }
}
