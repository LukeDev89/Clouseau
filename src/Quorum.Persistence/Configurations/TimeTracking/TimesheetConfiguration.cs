using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.TimeTracking;
using Quorum.Model.People;
using Quorum.Model.Security;

namespace Quorum.Persistence.Configurations.TimeTracking;

public sealed class TimesheetConfiguration : IEntityTypeConfiguration<Timesheet>
{
	public void Configure(EntityTypeBuilder<Timesheet> b)
	{
		b.ToTable("Timesheets");
		b.HasKey(x => x.Id);
		b.Property(x => x.RejectionReason).HasMaxLength(1000);
		b.HasOne(x => x.Person).WithMany().HasForeignKey(x => x.PersonId).OnDelete(DeleteBehavior.Restrict);
		b.HasOne(x => x.DecidedBy).WithMany().HasForeignKey(x => x.DecidedById).OnDelete(DeleteBehavior.SetNull);
		b.HasIndex(x => new { x.PersonId, x.WeekStart }).IsUnique();
		b.HasIndex(x => x.Status);
	}
}
