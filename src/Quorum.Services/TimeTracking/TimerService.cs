using Quorum.Contracts.Errors;
using Quorum.Contracts.TimeTracking;
using Quorum.Model.TimeTracking;

namespace Quorum.Services.TimeTracking;

/// <summary>Timer of the current user: start, pause, resume and stop (turned into an entry rounded to a quarter of an hour).</summary>
public interface ITimerService
{
	Task<TimerStateDto> GetAsync(CancellationToken cancellationToken = default);
	Task<TimerDto> StartAsync(StartTimerRequest request, CancellationToken cancellationToken = default);
	Task<TimerDto> PauseAsync(CancellationToken cancellationToken = default);
	Task<TimerDto> ResumeAsync(CancellationToken cancellationToken = default);
	Task<StopTimerResponse> StopAsync(StopTimerRequest request, CancellationToken cancellationToken = default);
}

public sealed class TimerService(QuorumDbContext db, ICurrentUser currentUser, TimeEntryEngine engine, TimeProvider clock) : ITimerService
{
	private Guid Me => currentUser.PersonId ?? throw new QuorumException(ErrorCodes.Timesheets.NoPerson, "The user has no person.", 409);

	public async Task<TimerStateDto> GetAsync(CancellationToken cancellationToken = default)
	{
		var timer = await LoadAsync(Me, cancellationToken);
		return new TimerStateDto(timer is null ? null : ToDto(timer));
	}

	public async Task<TimerDto> StartAsync(StartTimerRequest request, CancellationToken cancellationToken = default)
	{
		var me = Me;
		if (await db.Set<RunningTimer>().AnyAsync(t => t.PersonId == me, cancellationToken))
			throw new QuorumException(ErrorCodes.Timesheets.TimerRunning, "There is already a timer.", 409);
		await engine.EnsureRowUsableAsync(me, request, await engine.TodayAsync(cancellationToken), cancellationToken);
		db.Set<RunningTimer>().Add(new RunningTimer
		{
			PersonId = me,
			ProjectId = request.ProjectId,
			WorkItemId = request.WorkItemId,
			ActivityTypeId = request.ActivityTypeId,
			StartedAt = clock.GetUtcNow(),
			Comment = string.IsNullOrWhiteSpace(request.Comment) ? null : request.Comment.Trim(),
		});
		await db.SaveChangesAsync(cancellationToken);
		return ToDto((await LoadAsync(me, cancellationToken))!);
	}

	public async Task<TimerDto> PauseAsync(CancellationToken cancellationToken = default)
	{
		var timer = await LoadAsync(Me, cancellationToken) ?? throw NotRunning();
		if (timer.PausedAt is null)
		{
			var now = clock.GetUtcNow();
			timer.AccumulatedSeconds = HoursRules.Elapsed(timer, now);
			timer.PausedAt = now;
			await db.SaveChangesAsync(cancellationToken);
		}
		return ToDto(timer);
	}

	public async Task<TimerDto> ResumeAsync(CancellationToken cancellationToken = default)
	{
		var timer = await LoadAsync(Me, cancellationToken) ?? throw NotRunning();
		if (timer.PausedAt is not null)
		{
			timer.StartedAt = clock.GetUtcNow();
			timer.PausedAt = null;
			await db.SaveChangesAsync(cancellationToken);
		}
		return ToDto(timer);
	}

	public async Task<StopTimerResponse> StopAsync(StopTimerRequest request, CancellationToken cancellationToken = default)
	{
		var me = Me;
		var timer = await LoadAsync(me, cancellationToken) ?? throw NotRunning();
		var today = await engine.TodayAsync(cancellationToken);
		if (request.Discard)
		{
			db.Remove(timer);
			await db.SaveChangesAsync(cancellationToken);
			return new StopTimerResponse(0, today);
		}
		var hours = HoursRules.RoundTimer(HoursRules.Elapsed(timer, clock.GetUtcNow()));
		if (hours == 0)
			throw new QuorumException(ErrorCodes.Timesheets.TimerTooShort, "Less than a minute.", 400);
		var key = new TimeRowKey { ProjectId = timer.ProjectId, WorkItemId = timer.WorkItemId, ActivityTypeId = timer.ActivityTypeId };
		var comment = string.IsNullOrWhiteSpace(request.Comment) ? timer.Comment : request.Comment.Trim();
		await engine.WriteCellAsync(me, key, today, hours, comment, add: true, cancellationToken: cancellationToken);
		db.Remove(timer);
		await db.SaveChangesAsync(cancellationToken);
		return new StopTimerResponse(hours, today);
	}

	private static QuorumException NotRunning() => new(ErrorCodes.Timesheets.TimerNotRunning, "There is no timer.", 409);

	private Task<RunningTimer?> LoadAsync(Guid personId, CancellationToken cancellationToken) =>
		db.Set<RunningTimer>().Include(t => t.Project).Include(t => t.WorkItem).Include(t => t.ActivityType)
			.FirstOrDefaultAsync(t => t.PersonId == personId, cancellationToken);

	private TimerDto ToDto(RunningTimer t)
	{
		var now = clock.GetUtcNow();
		return new TimerDto(t.ProjectId, $"{t.Project.Code} · {t.Project.Name}", t.WorkItemId, t.WorkItem?.Title, t.ActivityTypeId, t.ActivityType?.Name,
			t.StartedAt, HoursRules.Elapsed(t, now), t.PausedAt is not null, t.Comment, now);
	}
}
