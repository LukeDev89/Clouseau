using Microsoft.EntityFrameworkCore;
using Quorum.Model.Clients;
using Quorum.Model.TimeTracking;
using Quorum.Model.People;
using Quorum.Model.Projects;
using Quorum.Model.Reports;
using Quorum.Model.Settings;
using Quorum.Model.Boards;
using Quorum.Persistence.Context;
using Quorum.Testing;

namespace Quorum.IntegrationTests.Reports;

/// <summary>Data of the reports tests written straight to the database (no dependency on the endpoints of other modules).</summary>
internal static class ReportsSeed
{
	public static async Task<TimeEntry> EntryAsync(QuorumDbContext db, Guid personId, Guid projectId, DateOnly date, decimal hours, bool billable = true, Guid? activityTypeId = null)
	{
		var weekStart = date.AddDays(-(((int)date.DayOfWeek + 6) % 7));
		var sheet = await db.Set<Timesheet>().FirstOrDefaultAsync(t => t.PersonId == personId && t.WeekStart == weekStart);
		if (sheet is null)
		{
			sheet = new Timesheet { PersonId = personId, WeekStart = weekStart, Status = TimesheetStatus.Approved };
			db.Add(sheet);
		}
		var entry = new TimeEntry
		{
			TimesheetId = sheet.Id,
			PersonId = personId,
			ProjectId = projectId,
			Date = date,
			Hours = hours,
			IsBillable = billable,
			ActivityTypeId = activityTypeId,
		};
		db.Add(entry);
		await db.SaveChangesAsync();
		return entry;
	}

	public static async Task<Client> ClientAsync(QuorumDbContext db, params (string Name, string? Email, bool Receives)[] contacts)
	{
		var client = new Client { Name = TestData.Unique("Cliente") };
		foreach (var (name, email, receives) in contacts)
			client.Contacts.Add(new ClientContact { Name = name, Email = email, ReceivesServiceReport = receives });
		db.Add(client);
		await db.SaveChangesAsync();
		return client;
	}

	public static async Task<Contract> ContractAsync(QuorumDbContext db, Guid clientId, BillingMode mode, string currency = "ARS", decimal? monthlyHours = null,
		decimal? monthlyFee = null, decimal? fixedAmount = null, DateOnly? start = null, DateOnly? end = null, params (Guid? Role, Guid? Seniority, decimal Rate)[] rates)
	{
		var contract = new Contract
		{
			ClientId = clientId,
			Name = TestData.Unique("Contrato"),
			Code = TestData.Unique("C"),
			BillingMode = mode,
			Currency = currency,
			MonthlyHours = monthlyHours,
			MonthlyFee = monthlyFee,
			FixedAmount = fixedAmount,
			StartDate = start ?? new DateOnly(2018, 1, 1),
			EndDate = end,
		};
		foreach (var (role, seniority, rate) in rates)
			contract.Rates.Add(new ContractRate { JobRoleId = role, SeniorityId = seniority, HourlyRate = rate });
		db.Add(contract);
		await db.SaveChangesAsync();
		return contract;
	}

	public static async Task LinkAsync(QuorumDbContext db, Guid projectId, Guid? clientId, Guid? contractId, decimal? budgetHours = null, bool internalProject = false)
	{
		var project = await db.Set<Project>().FirstAsync(p => p.Id == projectId);
		project.ClientId = clientId;
		project.ContractId = contractId;
		project.BudgetHours = budgetHours;
		project.IsInternal = internalProject;
		project.IsBillable = !internalProject;
		await db.SaveChangesAsync();
	}

	public static async Task CostAsync(QuorumDbContext db, Guid personId, decimal monthlyCost, decimal monthlyHours = 160m, string currency = "ARS", DateOnly? from = null)
	{
		db.Add(new PersonCostRate
		{
			PersonId = personId,
			ValidFrom = from ?? new DateOnly(2018, 1, 1),
			MonthlyCost = monthlyCost,
			MonthlyHours = monthlyHours,
			HourlyCost = monthlyCost / monthlyHours,
			Currency = currency,
		});
		await db.SaveChangesAsync();
	}

	public static async Task OverheadAsync(QuorumDbContext db, DateOnly month, decimal amount, Guid? projectId = null, string currency = "ARS")
	{
		db.Add(new OverheadCost { Month = month, Category = "Prueba", Amount = amount, Currency = currency, ProjectId = projectId });
		await db.SaveChangesAsync();
	}

	public static async Task RateAsync(QuorumDbContext db, DateOnly date, string from, decimal rate)
	{
		db.Add(new CurrencyRate { Date = date, FromCurrency = from, ToCurrency = "ARS", Rate = rate });
		await db.SaveChangesAsync();
	}

	public static async Task WorkItemAsync(QuorumDbContext db, Guid projectId, decimal estimate, StateCategory state, DateOnly? sprintStart = null, DateOnly? sprintEnd = null, DateTimeOffset? closedAt = null)
	{
		db.Add(new WorkItem
		{
			ProjectId = projectId,
			Source = WorkItemSource.Internal,
			Title = TestData.Unique("Item"),
			ExternalId = Guid.NewGuid().ToString("N"),
			StateCategory = state,
			OriginalEstimateHours = estimate,
			SprintStart = sprintStart,
			SprintEnd = sprintEnd,
			ClosedAt = closedAt,
		});
		await db.SaveChangesAsync();
	}

	public static async Task<Seniority> SeniorityAsync(QuorumDbContext db)
	{
		var seniority = new Seniority { Name = TestData.Unique("Senior") };
		db.Add(seniority);
		await db.SaveChangesAsync();
		return seniority;
	}

	public static async Task SetSeniorityAsync(QuorumDbContext db, Guid personId, Guid seniorityId)
	{
		var person = await db.Set<Person>().FirstAsync(p => p.Id == personId);
		person.SeniorityId = seniorityId;
		await db.SaveChangesAsync();
	}
}
