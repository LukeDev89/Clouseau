using Microsoft.Extensions.Logging.Abstractions;
using Quorum.Services.Common;
using Quorum.Services.TimeTracking;

namespace Quorum.UnitTests.TimeTracking;

public class ExternalHoursDispatcherTests
{
	private sealed class FakePublisher(bool fail) : IExternalHoursPublisher
	{
		public List<Guid> Published { get; } = [];
		public List<Guid> Retired { get; } = [];

		public Task PublishAsync(Guid timeEntryId, CancellationToken cancellationToken = default)
		{
			Published.Add(timeEntryId);
			return fail ? Task.FromException(new InvalidOperationException("board down")) : Task.CompletedTask;
		}

		public async Task WithdrawAsync(Guid timeEntryId, CancellationToken cancellationToken = default)
		{
			Retired.Add(timeEntryId);
			if (fail)
				await Task.Delay(TimeSpan.FromMinutes(1), cancellationToken);
		}
	}

	[Fact]
	public async Task A_failing_publisher_does_not_stop_the_others()
	{
		var failing = new FakePublisher(fail: true);
		var ok = new FakePublisher(fail: false);
		var id = Guid.NewGuid();
		await ExternalHoursDispatcher.PublishAsync([failing, ok], id, NullLogger.Instance, CancellationToken.None);
		Assert.Equal([id], failing.Published);
		Assert.Equal([id], ok.Published);
	}

	[Fact]
	public async Task Retiring_is_bounded_by_the_timeout()
	{
		var slow = new FakePublisher(fail: true);
		var watch = System.Diagnostics.Stopwatch.StartNew();
		await ExternalHoursDispatcher.RetireAsync([slow], Guid.NewGuid(), TimeSpan.FromMilliseconds(200), NullLogger.Instance);
		Assert.True(watch.Elapsed < TimeSpan.FromSeconds(10));
		Assert.Single(slow.Retired);
	}

	[Fact]
	public async Task Queue_hands_over_the_entries_in_order()
	{
		var queue = new ExternalHoursPublishQueue();
		var a = Guid.NewGuid();
		var b = Guid.NewGuid();
		queue.Enqueue(a);
		queue.Enqueue(b);
		Assert.Equal(a, await queue.Reader.ReadAsync());
		Assert.Equal(b, await queue.Reader.ReadAsync());
	}
}
