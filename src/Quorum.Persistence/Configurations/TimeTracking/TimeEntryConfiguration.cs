using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.TimeTracking;
using Quorum.Model.People;
using Quorum.Model.Projects;
using Quorum.Model.Boards;

namespace Quorum.Persistence.Configurations.TimeTracking;

public sealed class TimeEntryConfiguration : IEntityTypeConfiguration<TimeEntry>
{
	public void Configure(EntityTypeBuilder<TimeEntry> b)
	{
		b.ToTable("TimeEntries", t => { t.HasCheckConstraint("CK_TimeEntries_Hours", "\"Hours\" > 0"); });
		b.HasKey(x => x.Id);
		b.Property(x => x.Hours).HasPrecision(5, 2);
		b.Property(x => x.Comment).HasMaxLength(2000);
		b.Property(x => x.ExternalWorklogId).HasMaxLength(100);
		b.HasOne(x => x.Timesheet).WithMany(p => p.Entries).HasForeignKey(x => x.TimesheetId).OnDelete(DeleteBehavior.Cascade);
		b.HasOne(x => x.Person).WithMany().HasForeignKey(x => x.PersonId).OnDelete(DeleteBehavior.Restrict);
		b.HasOne(x => x.Project).WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict);
		b.HasOne(x => x.WorkItem).WithMany().HasForeignKey(x => x.WorkItemId).OnDelete(DeleteBehavior.SetNull);
		b.HasOne(x => x.ActivityType).WithMany().HasForeignKey(x => x.ActivityTypeId).OnDelete(DeleteBehavior.Restrict);
		b.HasIndex(x => new { x.PersonId, x.Date });
		b.HasIndex(x => new { x.ProjectId, x.Date });
		b.HasIndex(x => x.WorkItemId);
	}
}
