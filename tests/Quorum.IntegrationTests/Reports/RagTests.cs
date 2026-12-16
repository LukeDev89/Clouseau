using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Quorum.Contracts.Errors;
using Quorum.Contracts.Reports;
using Quorum.Contracts.Security;
using Quorum.IntegrationTests.Infrastructure;
using Quorum.Model.Communication;
using Quorum.Model.Projects;
using Quorum.Model.Reports;
using Quorum.Model.Boards;
using Quorum.Services.Common;
using Quorum.Testing;

namespace Quorum.IntegrationTests.Reports;

[Collection(ApiCollection.Name)]
public class RagTests(ApiFixture fixture)
{
	private readonly QuorumApiFactory _api = fixture.Api;

	/// <summary>Week of 2 November 2026 (Monday) with reference date the 8th (the week is over).</summary>
	private const string Week = "2026-11-02";

	/// <summary>
	/// Project with a budget of 100 h and 60 h charged; items: 40 h Done and 60 h open in a sprint that ended on 30 October.
	/// HoursDeviation = 60 % - 40 % = 20 points (amber); OverdueItems = 1 (amber).
	/// </summary>
	private async Task<(Project Project, Guid ManagerUserId, string ManagerUser, Guid MemberUserId)> SeedProjectAsync()
	{
		return await _api.WithDbAsync(async db =>
		{
			var (manager, managerUser) = await TestData.PersonWithUserAsync(db, roles: QuorumPermissions.Roles.ProjectManager);
			var (member, memberUser) = await TestData.PersonWithUserAsync(db);
			var project = await TestData.ProjectAsync(db, manager.Id, member.Id);
			await ReportsSeed.LinkAsync(db, project.Id, null, null, budgetHours: 100m);
			await ReportsSeed.WorkItemAsync(db, project.Id, 40m, StateCategory.Done);
			await ReportsSeed.WorkItemAsync(db, project.Id, 60m, StateCategory.InProgress, new DateOnly(2026, 10, 19), new DateOnly(2026, 10, 30));
			await ReportsSeed.EntryAsync(db, member.Id, project.Id, new DateOnly(2026, 11, 3), 60m);
			return (project, managerUser.Id, managerUser.UserName, memberUser.Id);
		});
	}

	[Fact]
	public async Task The_draft_computes_the_automatic_factors()
	{
		var (project, _, managerUser, _) = await SeedProjectAsync();
		var (client, _) = await _api.LoginAsync(managerUser, TestData.DefaultPassword);

		var report = (await client.GetFromJsonAsync<RagReportDto>($"/api/reports/rag/projects/{project.Id}/weeks/2026-11-05"))!;

		Assert.False(report.IsSaved);
		Assert.True(report.CanEdit);
		Assert.Equal(new DateOnly(2026, 11, 2), report.WeekStart);
		Assert.Equal(new DateOnly(2026, 11, 8), report.ReferenceDate);
		var deviation = report.Items.Single(i => i.MetricCode == "HoursDeviation");
		Assert.Equal(20m, deviation.Value);
		Assert.Equal("Amber", deviation.Status);
		var overdue = report.Items.Single(i => i.MetricCode == "OverdueItems");
		Assert.Equal(1m, overdue.Value);
		Assert.Equal("Amber", overdue.Status);
		Assert.False(report.Items.Single(i => i.MetricCode == "ContractConsumption").HasData);
		Assert.False(report.Items.Single(i => i.MetricCode == "Margin").HasData);
		Assert.Equal("Amber", report.ComputedStatus);
		Assert.Equal("Amber", report.OverallStatus);
	}

	[Fact]
	public async Task Override_needs_a_reason_and_publishing_notifies_the_team()
	{
		var (project, _, managerUser, memberUserId) = await SeedProjectAsync();
		var (client, _) = await _api.LoginAsync(managerUser, TestData.DefaultPassword);
		var draft = (await client.GetFromJsonAsync<RagReportDto>($"/api/reports/rag/projects/{project.Id}/weeks/{Week}"))!;
		var team = draft.Items.First(i => i.Kind == "Manual");

		var request = new SaveRagReportRequest
		{
			Summary = "Semana con desvío de horas.",
			Risks = "Sprint atrasado.",
			OverrideStatus = "Amber",
			Items = [new SaveRagItemRequest { FactorId = team.FactorId, Status = "Red", Comment = "Dos bajas." }],
		};
		var withoutReason = await client.PutAsJsonAsync($"/api/reports/rag/projects/{project.Id}/weeks/{Week}", request);
		await Problems.AssertProblemAsync(withoutReason, HttpStatusCode.BadRequest, ErrorCodes.Reports.OverrideReasonRequired);

		request.OverrideReason = "Las bajas ya están cubiertas desde el lunes.";
		var saved = (await (await client.PutAsJsonAsync($"/api/reports/rag/projects/{project.Id}/weeks/{Week}", request)).Content.ReadFromJsonAsync<RagReportDto>())!;
		Assert.True(saved.IsSaved);
		Assert.Equal("Red", saved.ComputedStatus); // manual red with weight 1
		Assert.Equal("Amber", saved.OverallStatus);
		Assert.True(saved.IsOverridden);
		Assert.Equal("Dos bajas.", saved.Items.Single(i => i.FactorId == team.FactorId).Comment);

		var published = (await (await client.PostAsync($"/api/reports/rag/projects/{project.Id}/weeks/{Week}/publish", null)).Content.ReadFromJsonAsync<RagPublishResultDto>())!;
		Assert.Equal(1, published.NotifiedUsers);
		Assert.NotNull(published.PostId); // the real wall publisher (Communication) creates the post in the project channel
		var post = await _api.WithDbAsync(db => db.Set<Post>().Include(p => p.Channel).SingleAsync(p => p.Id == published.PostId));
		Assert.Equal(ChannelKind.Project, post.Channel.Kind);
		Assert.Equal(project.Id, post.Channel.ProjectId);

		var notification = await _api.WithDbAsync(db => db.Set<Notification>().SingleAsync(n => n.UserId == memberUserId && n.Kind == "rag.published"));
		Assert.Contains(project.Code, notification.Title);
		Assert.Contains(project.Id.ToString(), notification.Link);

		var history = (await client.GetFromJsonAsync<List<RagHistoryPointDto>>($"/api/reports/rag/projects/{project.Id}/history?weeks=104"))!;
		var point = Assert.Single(history);
		Assert.True(point.IsPublished);
		Assert.True(point.IsOverridden);
		Assert.Equal("Amber", point.OverallStatus);

		var portfolio = (await client.GetFromJsonAsync<RagPortfolioDto>("/api/reports/rag/portfolio"))!;
		var item = Assert.Single(portfolio.Items, i => i.ProjectId == project.Id);
		Assert.Equal("Amber", item.CurrentStatus);
		Assert.Equal("New", item.Trend);
		Assert.True(item.IsPublished);

		var audit = await _api.WithDbAsync(db => db.Set<Quorum.Model.Security.AuditLog>().AnyAsync(a => a.Action == "rag.override" && a.EntityId == saved.Id.ToString()));
		Assert.True(audit);
	}

	[Fact]
	public async Task Another_manager_cannot_see_or_edit_the_project_rag()
	{
		var (project, _, _, _) = await SeedProjectAsync();
		var (_, otherManager) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db, roles: QuorumPermissions.Roles.ProjectManager));
		var (client, _) = await _api.LoginAsync(otherManager.UserName, TestData.DefaultPassword);

		var get = await client.GetAsync($"/api/reports/rag/projects/{project.Id}/weeks/{Week}");
		await Problems.AssertProblemAsync(get, HttpStatusCode.Forbidden, ErrorCodes.Reports.ProjectNotVisible);
		var save = await client.PutAsJsonAsync($"/api/reports/rag/projects/{project.Id}/weeks/{Week}", new SaveRagReportRequest());
		Assert.Equal(HttpStatusCode.Forbidden, save.StatusCode);

		var portfolio = (await client.GetFromJsonAsync<RagPortfolioDto>("/api/reports/rag/portfolio"))!;
		Assert.DoesNotContain(portfolio.Items, i => i.ProjectId == project.Id);

		// Finance sees every project but cannot edit (no Rag.Edit).
		var (_, financeUser) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db, roles: QuorumPermissions.Roles.Finance));
		var (finance, _) = await _api.LoginAsync(financeUser.UserName, TestData.DefaultPassword);
		var view = (await finance.GetFromJsonAsync<RagReportDto>($"/api/reports/rag/projects/{project.Id}/weeks/{Week}"))!;
		Assert.False(view.CanEdit);
		Assert.Equal(HttpStatusCode.Forbidden, (await finance.PostAsync($"/api/reports/rag/projects/{project.Id}/weeks/{Week}/publish", null)).StatusCode);
	}

	[Fact]
	public async Task Portfolio_trend_compares_the_last_two_weeks()
	{
		var (project, _, managerUser, _) = await SeedProjectAsync();
		var (client, _) = await _api.LoginAsync(managerUser, TestData.DefaultPassword);
		// Week of 26 October: overall red by override; week of 2 November: amber (computed). Trend: improving.
		await client.PutAsJsonAsync($"/api/reports/rag/projects/{project.Id}/weeks/2026-10-26",
			new SaveRagReportRequest { OverrideStatus = "Red", OverrideReason = "Cliente disconforme." });
		await client.PutAsJsonAsync($"/api/reports/rag/projects/{project.Id}/weeks/{Week}", new SaveRagReportRequest());

		var portfolio = (await client.GetFromJsonAsync<RagPortfolioDto>("/api/reports/rag/portfolio?ragStatus=Amber"))!;
		var item = Assert.Single(portfolio.Items, i => i.ProjectId == project.Id);
		Assert.Equal("Red", item.PreviousStatus);
		Assert.Equal("Improving", item.Trend);

		var excel = await client.GetAsync("/api/reports/rag/portfolio/excel");
		Assert.Equal(HttpStatusCode.OK, excel.StatusCode);
	}

	[Fact]
	public async Task Factor_configuration_requires_permission_and_protects_used_factors()
	{
		var (_, manager) = await _api.WithDbAsync(db => TestData.PersonWithUserAsync(db, roles: QuorumPermissions.Roles.ProjectManager));
		var (managerClient, _) = await _api.LoginAsync(manager.UserName, TestData.DefaultPassword);
		var forbidden = await managerClient.PostAsJsonAsync("/api/reports/rag/factors", new SaveRagFactorRequest { Name = "X" });
		Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

		var admin = await _api.AdminAsync();
		var noMetric = await admin.PostAsJsonAsync("/api/reports/rag/factors", new SaveRagFactorRequest { Name = TestData.Unique("Auto"), Kind = "Automatic" });
		await Problems.AssertProblemAsync(noMetric, HttpStatusCode.BadRequest, ErrorCodes.Reports.RagFactorMetricRequired);

		var created = (await (await admin.PostAsJsonAsync("/api/reports/rag/factors",
			new SaveRagFactorRequest { Name = TestData.Unique("Desvío"), Kind = "Automatic", MetricCode = "HoursDeviation", IsActive = false, Order = 99 }))
			.Content.ReadFromJsonAsync<RagFactorDto>())!;
		Assert.Equal(10m, created.AmberThreshold); // defaults
		Assert.Equal(25m, created.RedThreshold);

		var duplicate = await admin.PostAsJsonAsync("/api/reports/rag/factors", new SaveRagFactorRequest { Name = created.Name });
		await Problems.AssertProblemAsync(duplicate, HttpStatusCode.Conflict, ErrorCodes.Reports.RagFactorDuplicateName);

		var updated = (await (await admin.PutAsJsonAsync($"/api/reports/rag/factors/{created.Id}",
			new SaveRagFactorRequest { Name = created.Name, Kind = "Automatic", MetricCode = "HoursDeviation", AmberThreshold = 5, RedThreshold = 15, Weight = 2, IsActive = false }))
			.Content.ReadFromJsonAsync<RagFactorDto>())!;
		Assert.Equal(5m, updated.AmberThreshold);
		Assert.Equal(2m, updated.Weight);
		Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/reports/rag/factors/{created.Id}")).StatusCode);

		// A factor used by a saved report cannot be deleted.
		var used = await _api.WithDbAsync(db => db.Set<RagReportItem>().Select(i => i.RagFactorId).FirstOrDefaultAsync());
		if (used != Guid.Empty)
			await Problems.AssertProblemAsync(await admin.DeleteAsync($"/api/reports/rag/factors/{used}"), HttpStatusCode.Conflict, ErrorCodes.Reports.RagFactorInUse);
	}

	[Fact]
	public async Task Publishing_creates_the_post_through_the_wall_publisher()
	{
		var wall = new FakeWallPublisher();
		var connection = await PostgresServer.CreateDatabaseAsync("quorum_it_rag");
		await using var api = new QuorumApiFactory(connection) { ConfigureServices = s => { s.RemoveAll<IWallPublisher>(); s.AddSingleton<IWallPublisher>(wall); } };
		try
		{
			await api.StartAsync();
			var (project, managerUser) = await api.WithDbAsync(async db =>
			{
				var (manager, user) = await TestData.PersonWithUserAsync(db, roles: QuorumPermissions.Roles.ProjectManager);
				var project = await TestData.ProjectAsync(db, manager.Id);
				// The real publisher (Communication) creates the post; the fake returns one that already exists (RagReport.PostId has a FK).
				var channel = new Channel { Kind = ChannelKind.Project, Name = project.Name, ProjectId = project.Id };
				var post = new Post { ChannelId = channel.Id, AuthorUserId = user.Id, Body = "RAG" };
				db.AddRange(channel, post);
				await db.SaveChangesAsync();
				wall.PostId = post.Id;
				return (project, user.UserName);
			});
			var (client, _) = await api.LoginAsync(managerUser, TestData.DefaultPassword);

			var result = (await (await client.PostAsync($"/api/reports/rag/projects/{project.Id}/weeks/{Week}/publish", null)).Content.ReadFromJsonAsync<RagPublishResultDto>())!;

			Assert.Equal(wall.PostId, result.PostId);
			var post = Assert.Single(wall.Published);
			Assert.Equal("Project", post.Kind);
			Assert.Equal(project.Id, post.ProjectId);
			Assert.Equal("RagReport", post.RelatedType);
			Assert.Contains(project.Code, post.Body);
			Assert.DoesNotContain("\u2014", post.Body);
		}
		finally
		{
			await PostgresServer.DropDatabaseAsync(connection);
		}
	}

	private sealed class FakeWallPublisher : IWallPublisher
	{
		public Guid PostId { get; set; }
		public List<SystemPost> Published { get; } = [];

		public Task<Guid> PublishAsync(SystemPost post, CancellationToken cancellationToken = default)
		{
			Published.Add(post);
			return Task.FromResult(PostId);
		}
	}
}
