using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.TimeTracking;

namespace Quorum.Persistence.Configurations.TimeTracking;

public sealed class HoursReminderLogConfiguration : IEntityTypeConfiguration<HoursReminderLog>
{
	public void Configure(EntityTypeBuilder<HoursReminderLog> b)
	{
		b.ToTable("HoursReminderLogs");
		b.HasKey(x => x.Id);
		b.Property(x => x.Kind).HasMaxLength(30);
		b.HasOne(x => x.Person).WithMany().HasForeignKey(x => x.PersonId).OnDelete(DeleteBehavior.Cascade);
		b.HasIndex(x => new { x.PersonId, x.Kind, x.ReferenceDate }).IsUnique();
	}
}
