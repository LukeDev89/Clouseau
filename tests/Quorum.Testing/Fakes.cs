using System.Collections.Concurrent;
using Bassline.Mail;
using Quorum.Services.Sistema;

namespace Quorum.Testing;

/// <summary>Reloj controlado por la prueba (bloqueos, vencimientos de sesiones y tokens).</summary>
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

/// <summary>Transporte de correo falso: guarda los mensajes en memoria (nunca sale a la red).</summary>
public sealed class FakeMailTransport : IQuorumMailTransport
{
	public ConcurrentQueue<BasslineMailMessage> Sent { get; } = new();

	/// <summary>Si se fija, el próximo envío falla con este error (transitorio).</summary>
	public string? FailNextWith { get; set; }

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

/// <summary>Proveedor de cotizaciones falso (DolarApi): devuelve <see cref="Rates"/>.</summary>
public sealed class FakeExchangeRateProvider : IExchangeRateProvider
{
	public ConcurrentDictionary<string, decimal> Rates { get; } = new(StringComparer.OrdinalIgnoreCase) { ["USD"] = 1200m };

	public Task<decimal?> GetRateToArsAsync(string currencyCode, CancellationToken cancellationToken = default) =>
		Task.FromResult(Rates.TryGetValue(currencyCode, out var r) ? r : (decimal?)null);
}
