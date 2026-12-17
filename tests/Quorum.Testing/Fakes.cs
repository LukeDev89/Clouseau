using System.Collections.Concurrent;
using Bassline.Mail;
using Quorum.Services.Settings;

namespace Quorum.Testing;

/// <summary>Clock controlled by the test (lockouts, session and token expirations).</summary>
public sealed class ManualTimeProvider(DateTimeOffset? start = null) : TimeProvider
{
	private readonly Lock _lock = new();
	private DateTimeOffset _now = start ?? DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds());

	public override DateTimeOffset GetUtcNow()
	{
		lock (_lock)
			return _now;
	}

	public void Advance(TimeSpan by)
	{
		lock (_lock)
			_now += by;
	}

	public void Set(DateTimeOffset now)
	{
		lock (_lock)
			_now = now;
	}
}

/// <summary>Fake mail transport: keeps the messages in memory (never goes out to the network).</summary>
public sealed class FakeMailTransport : IQuorumMailTransport
{
	public ConcurrentQueue<BasslineMailMessage> Sent { get; } = new();

	/// <summary>If set, the next send fails with this error (transient).</summary>
	public string? FailNextWith { get; set; }

	/// <summary>False simulates an installation without a mail server (Configuration &gt; Mail empty).</summary>
	public bool Configured { get; set; } = true;

	public Task<bool> IsConfiguredAsync(CancellationToken cancellationToken = default) => Task.FromResult(Configured);

	public Task<BasslineMailResult> SendAsync(BasslineMailMessage message, CancellationToken cancellationToken = default)
	{
		if (FailNextWith is { } error)
		{
			FailNextWith = null;
			return Task.FromResult(BasslineMailResult.Failed(error, transient: true));
		}
		Sent.Enqueue(message);
		return Task.FromResult(BasslineMailResult.Success());
	}
}

/// <summary>Fake exchange rate provider (DolarApi): returns <see cref="Rates"/>.</summary>
public sealed class FakeExchangeRateProvider : IExchangeRateProvider
{
	public ConcurrentDictionary<string, decimal> Rates { get; } = new(StringComparer.OrdinalIgnoreCase) { ["USD"] = 1200m };

	public Task<decimal?> GetRateToArsAsync(string currencyCode, CancellationToken cancellationToken = default) =>
		Task.FromResult(Rates.TryGetValue(currencyCode, out var r) ? r : (decimal?)null);
}
