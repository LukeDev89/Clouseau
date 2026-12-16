using Quorum.Services.Settings;

namespace Quorum.UnitTests.Settings;

public class HolidaysTests
{
	[Fact]
	public void There_are_2026_and_2027_holidays_without_repeated_dates()
	{
		var dates = DatabaseInitializer.ArgentinaHolidays.Select(h => h.Date).ToList();
		Assert.Equal(dates.Count, dates.Distinct().Count());
		Assert.Contains(dates, d => d.Year == 2026);
		Assert.Contains(dates, d => d.Year == 2027);
	}

	[Theory]
	[InlineData(2026, 3, 24)]
	[InlineData(2026, 7, 9)]
	[InlineData(2026, 12, 25)]
	[InlineData(2027, 5, 25)]
	public void Includes_fixed_holidays(int year, int month, int day)
	{
		Assert.Contains(DatabaseInitializer.ArgentinaHolidays, h => h.Date == new DateOnly(year, month, day));
	}

	[Fact]
	public void Movable_holidays_fall_on_monday()
	{
		// Güemes y San Martín se trasladan al monday (Ley 27.399).
		Assert.Equal(DayOfWeek.Monday, new DateOnly(2026, 6, 15).DayOfWeek);
		Assert.Contains(DatabaseInitializer.ArgentinaHolidays, h => h.Date == new DateOnly(2026, 6, 15));
		Assert.Contains(DatabaseInitializer.ArgentinaHolidays, h => h.Date == new DateOnly(2027, 8, 16));
	}
}
