namespace Quorum.Model.Common;

/// <summary>Working days of the week (combinable flags). Stored as an integer.</summary>
[Flags]
public enum WorkDays
{
	None = 0,
	Monday = 1,
	Tuesday = 2,
	Wednesday = 4,
	Thursday = 8,
	Friday = 16,
	Saturday = 32,
	Sunday = 64,
	MondayToFriday = Monday | Tuesday | Wednesday | Thursday | Friday,
}

public static class WorkDaysExtensions
{
	public static WorkDays ToWorkDay(this DayOfWeek day) => day switch
	{
		DayOfWeek.Monday => WorkDays.Monday,
		DayOfWeek.Tuesday => WorkDays.Tuesday,
		DayOfWeek.Wednesday => WorkDays.Wednesday,
		DayOfWeek.Thursday => WorkDays.Thursday,
		DayOfWeek.Friday => WorkDays.Friday,
		DayOfWeek.Saturday => WorkDays.Saturday,
		_ => WorkDays.Sunday,
	};

	public static bool Includes(this WorkDays week, DayOfWeek day) => (week & day.ToWorkDay()) != 0;
}
