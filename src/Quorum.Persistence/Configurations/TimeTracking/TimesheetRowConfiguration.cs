using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.TimeTracking;

namespace Quorum.Persistence.Configurations.TimeTracking;

public sealed class TimesheetRowConfiguration : IEntityTypeConfiguration<TimesheetRow>
{
	public void Configure(EntityTypeBuilder<TimesheetRow> b)
	{
		b.ToTable("TimesheetRows");
		b.HasKey(x => x.Id);
		b.HasOne(x => x.Timesheet).WithMany().HasForeignKey(x => x.TimesheetId).OnDelete(DeleteBehavior.Cascade);
		b.HasOne(x => x.Project).WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Cascade);
		b.HasOne(x => x.WorkItem).WithMany().HasForeignKey(x => x.WorkItemId).OnDelete(DeleteBehavior.Cascade);
		b.HasOne(x => x.ActivityType).WithMany().HasForeignKey(x => x.ActivityTypeId).OnDelete(DeleteBehavior.Cascade);
		b.HasIndex(x => x.TimesheetId);
	}
}
