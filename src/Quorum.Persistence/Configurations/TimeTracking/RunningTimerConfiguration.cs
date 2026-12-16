using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.TimeTracking;
using Quorum.Model.People;
using Quorum.Model.Projects;
using Quorum.Model.Boards;

namespace Quorum.Persistence.Configurations.TimeTracking;

public sealed class RunningTimerConfiguration : IEntityTypeConfiguration<RunningTimer>
{
	public void Configure(EntityTypeBuilder<RunningTimer> b)
	{
		b.ToTable("RunningTimers");
		b.HasKey(x => x.Id);
		b.Property(x => x.Comment).HasMaxLength(2000);
		b.HasOne(x => x.Person).WithMany().HasForeignKey(x => x.PersonId).OnDelete(DeleteBehavior.Cascade);
		b.HasOne(x => x.Project).WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict);
		b.HasOne(x => x.WorkItem).WithMany().HasForeignKey(x => x.WorkItemId).OnDelete(DeleteBehavior.SetNull);
		b.HasOne(x => x.ActivityType).WithMany().HasForeignKey(x => x.ActivityTypeId).OnDelete(DeleteBehavior.SetNull);
		b.HasIndex(x => x.PersonId).IsUnique();
	}
}
