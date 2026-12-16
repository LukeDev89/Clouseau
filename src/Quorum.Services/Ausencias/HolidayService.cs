using Quorum.Contracts.Ausencias;
using Quorum.Contracts.Errores;
using Quorum.Model.Ausencias;
using Quorum.Services.Seguridad;

namespace Quorum.Services.Ausencias;

/// <summary>Configuration > Holidays: national (Province null) and provincial, plus import of the bundled Argentine list.</summary>
public interface IHolidayService
{
	Task<IReadOnlyList<HolidayDto>> ListAsync(int year, string? province, CancellationToken cancellationToken = default);
	Task<HolidayDto> CreateAsync(HolidayDto request, CancellationToken cancellationToken = default);
	Task<HolidayDto> UpdateAsync(Guid id, HolidayDto request, CancellationToken cancellationToken = default);
	Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
	Task<HolidayImportResultDto> ImportAsync(int year, CancellationToken cancellationToken = default);
}

public sealed class HolidayService(QuorumDbContext db, IAuditLogger audit) : IHolidayService
{
	public async Task<IReadOnlyList<HolidayDto>> ListAsync(int year, string? province, CancellationToken cancellationToken = default)
	{
		var from = new DateOnly(year, 1, 1);
		var to = new DateOnly(year, 12, 31);
		var holidays = db.Set<Holiday>().AsNoTracking().Where(h => h.Date >= from && h.Date <= to);
		if (!string.IsNullOrWhiteSpace(province))
			holidays = holidays.Where(h => h.Province == null || h.Province == province);
		return await holidays.OrderBy(h => h.Date).ThenBy(h => h.Province)
			.Select(h => new HolidayDto { Id = h.Id, Date = h.Date, Name = h.Name, Province = h.Province })
			.ToListAsync(cancellationToken);
	}

	public async Task<HolidayDto> CreateAsync(HolidayDto request, CancellationToken cancellationToken = default)
	{
		var holiday = new Holiday();
		await ApplyAsync(holiday, request, cancellationToken);
		db.Add(holiday);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(AbsenceAuditActions.HolidaySaved, nameof(Holiday), holiday.Id.ToString(), new { holiday.Date, holiday.Name, holiday.Province }, cancellationToken);
		return ToDto(holiday);
	}

	public async Task<HolidayDto> UpdateAsync(Guid id, HolidayDto request, CancellationToken cancellationToken = default)
	{
		var holiday = await db.Set<Holiday>().FirstOrDefaultAsync(h => h.Id == id, cancellationToken) ?? throw new NotFoundException("No se encontró el feriado.");
		await ApplyAsync(holiday, request, cancellationToken);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(AbsenceAuditActions.HolidaySaved, nameof(Holiday), holiday.Id.ToString(), new { holiday.Date, holiday.Name, holiday.Province }, cancellationToken);
		return ToDto(holiday);
	}

	public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
	{
		var holiday = await db.Set<Holiday>().FirstOrDefaultAsync(h => h.Id == id, cancellationToken) ?? throw new NotFoundException("No se encontró el feriado.");
		db.Remove(holiday);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(AbsenceAuditActions.HolidayDeleted, nameof(Holiday), id.ToString(), new { holiday.Date, holiday.Name }, cancellationToken);
	}

	public async Task<HolidayImportResultDto> ImportAsync(int year, CancellationToken cancellationToken = default)
	{
		var list = ArgentineHolidays.ForYear(year).ToList();
		if (list.Count == 0)
			throw new QuorumException(ErrorCodes.Absences.NoHolidaysForYear, $"No hay una lista de feriados incluida para {year}.", 404, year);
		var from = new DateOnly(year, 1, 1);
		var to = new DateOnly(year, 12, 31);
		var existing = (await db.Set<Holiday>().Where(h => h.Province == null && h.Date >= from && h.Date <= to).Select(h => h.Date).ToListAsync(cancellationToken)).ToHashSet();
		var missing = list.Where(h => !existing.Contains(h.Date)).ToList();
		db.Set<Holiday>().AddRange(missing.Select(h => new Holiday { Date = h.Date, Name = h.Name }));
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(AbsenceAuditActions.HolidaysImported, nameof(Holiday), null, new { year, added = missing.Count }, cancellationToken);
		return new HolidayImportResultDto(year, missing.Count, list.Count - missing.Count);
	}

	private async Task ApplyAsync(Holiday holiday, HolidayDto request, CancellationToken cancellationToken)
	{
		var province = string.IsNullOrWhiteSpace(request.Province) ? null : request.Province.Trim();
		if (await db.Set<Holiday>().AnyAsync(h => h.Date == request.Date && h.Province == province && h.Id != holiday.Id, cancellationToken))
			throw new QuorumException(ErrorCodes.Absences.HolidayDuplicated, "Ya hay un feriado ese día para el mismo alcance.");
		holiday.Date = request.Date;
		holiday.Name = request.Name.Trim();
		holiday.Province = province;
	}

	private static HolidayDto ToDto(Holiday h) => new() { Id = h.Id, Date = h.Date, Name = h.Name, Province = h.Province };
}
