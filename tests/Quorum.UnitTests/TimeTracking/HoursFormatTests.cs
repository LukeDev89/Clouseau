using Quorum.Contracts.TimeTracking;

namespace Quorum.UnitTests.TimeTracking;

public class HoursFormatTests
{
	[Theory]
	[InlineData("1.5", 1.5)]
	[InlineData("1,5", 1.5)]
	[InlineData("1:30", 1.5)]
	[InlineData("0:45", 0.75)]
	[InlineData("2h", 2)]
	[InlineData("1h15", 1.25)]
	[InlineData("90m", 1.5)]
	[InlineData(" 8 ", 8)]
	[InlineData("", 0)]
	public void Reads_hours_as_people_type_them(string text, double expected)
	{
		Assert.True(HoursFormat.TryParse(text, out var hours));
		Assert.Equal((decimal)expected, hours);
	}

	[Theory]
	[InlineData("abc")]
	[InlineData("1:75")]
	[InlineData("-2")]
	public void Rejects_what_is_not_hours(string text) => Assert.False(HoursFormat.TryParse(text, out _));

	[Theory]
	[InlineData(0.25, true)]
	[InlineData(8, true)]
	[InlineData(24, true)]
	[InlineData(0, false)]
	[InlineData(1.1, false)]
	[InlineData(24.25, false)]
	public void Valid_hours_are_positive_quarters_up_to_24(double hours, bool valid) => Assert.Equal(valid, HoursFormat.IsValid((decimal)hours));

	[Fact]
	public void Formats_as_clock() => Assert.Equal("1:45", HoursFormat.FormatClock(1.75m));
}
