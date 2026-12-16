using Quorum.Contracts.Common;
using Refit;

namespace Quorum.Contracts.Settings;

public sealed class CompanyProfileDto
{
	public string Name { get; set; } = string.Empty;
	public string? LegalName { get; set; }
	public string? TaxId { get; set; }
	public Guid? LogoFileId { get; set; }
	public string DefaultCurrency { get; set; } = "ARS";
	public string ReportingCurrency { get; set; } = "ARS";
	public decimal WorkdayHours { get; set; } = 8;

	/// <summary>Días hábiles (Monday..Sunday).</summary>
	public List<DayOfWeek> WorkWeek { get; set; } = [];
	public DayOfWeek WeekStartsOn { get; set; } = DayOfWeek.Monday;
	public string Timezone { get; set; } = "America/Argentina/Buenos_Aires";
	public bool AllowFutureDays { get; set; }
	public decimal MaxHoursPerDay { get; set; } = 24;
	public bool RequireCommentOnOvertime { get; set; }
	public bool LockAfterApproval { get; set; } = true;
}

public sealed class MailSettingsDto
{
	/// <summary>Smtp o Microsoft365.</summary>
	public string Provider { get; set; } = "Smtp";
	public string? Host { get; set; }
	public int Port { get; set; } = 587;
	public string? User { get; set; }

	/// <summary>Al read siempre viene vacía; al save, vacía = se conserva la saved.</summary>
	public string? Password { get; set; }

	/// <summary>True si hay una contraseña saved (nunca se devuelve).</summary>
	public bool HasPassword { get; set; }
	public string? FromAddress { get; set; }
	public string? FromName { get; set; }
	public bool UseTls { get; set; } = true;
	public string? TenantId { get; set; }
	public string? ClientId { get; set; }
}

public sealed class SendTestMailRequest
{
	public string To { get; set; } = string.Empty;
}

public sealed record SendTestMailResponse(bool Success, string? Error);

public sealed record MailOutboxItemDto(Guid Id, string To, string Subject, string Status, int Attempts, string? LastError, DateTimeOffset CreatedAt, DateTimeOffset? SentAt);

public sealed record CurrencyRateDto(Guid Id, DateOnly Date, string FromCurrency, string ToCurrency, decimal Rate, string Source);

public sealed class CurrencyRateQuery : PageQuery
{
	public string? FromCurrency { get; set; }
	public DateOnly? From { get; set; }
	public DateOnly? To { get; set; }
}

public sealed class SaveCurrencyRateRequest
{
	public DateOnly Date { get; set; }
	public string FromCurrency { get; set; } = "USD";
	public string ToCurrency { get; set; } = "ARS";
	public decimal Rate { get; set; }
}

public sealed record CurrencyUpdateResult(int Updated, string? Error);

public sealed record AuditLogDto(Guid Id, DateTimeOffset At, Guid? UserId, string? UserName, string Action, string? EntityType, string? EntityId, string? Data, string? IpAddress);

public sealed class AuditLogQuery : PageQuery
{
	public Guid? UserId { get; set; }
	public string? Action { get; set; }
	public string? EntityType { get; set; }
	public DateOnly? From { get; set; }
	public DateOnly? To { get; set; }
}

/// <summary>Configuración > Company (api/system/company).</summary>
[QuorumApi]
public interface ICompanyApi
{
	[Get("/api/system/company")]
	Task<CompanyProfileDto> GetAsync(CancellationToken cancellationToken = default);

	[Put("/api/system/company")]
	Task<CompanyProfileDto> UpdateAsync([Body] CompanyProfileDto request, CancellationToken cancellationToken = default);
}

/// <summary>Configuración > Mail (api/system/mail).</summary>
[QuorumApi]
public interface IMailApi
{
	[Get("/api/system/mail")]
	Task<MailSettingsDto> GetAsync(CancellationToken cancellationToken = default);

	[Put("/api/system/mail")]
	Task<MailSettingsDto> UpdateAsync([Body] MailSettingsDto request, CancellationToken cancellationToken = default);

	[Post("/api/system/mail/test")]
	Task<SendTestMailResponse> SendTestAsync([Body] SendTestMailRequest request, CancellationToken cancellationToken = default);

	[Get("/api/system/mail/queue")]
	Task<PagedResult<MailOutboxItemDto>> OutboxAsync([Query] PageQuery query, CancellationToken cancellationToken = default);
}

/// <summary>Configuración > ExchangeRates (api/system/exchangeRates).</summary>
[QuorumApi]
public interface IExchangeRatesApi
{
	[Get("/api/system/exchange-rates")]
	Task<PagedResult<CurrencyRateDto>> ListAsync([Query] CurrencyRateQuery query, CancellationToken cancellationToken = default);

	[Post("/api/system/exchange-rates")]
	Task<CurrencyRateDto> SaveAsync([Body] SaveCurrencyRateRequest request, CancellationToken cancellationToken = default);

	[Delete("/api/system/exchange-rates/{id}")]
	Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/system/exchange-rates/refresh")]
	Task<CurrencyUpdateResult> UpdateNowAsync(CancellationToken cancellationToken = default);
}

/// <summary>Configuración > Auditoría (api/system/audit).</summary>
[QuorumApi]
public interface IAuditApi
{
	[Get("/api/system/audit")]
	Task<PagedResult<AuditLogDto>> ListAsync([Query] AuditLogQuery query, CancellationToken cancellationToken = default);
}
