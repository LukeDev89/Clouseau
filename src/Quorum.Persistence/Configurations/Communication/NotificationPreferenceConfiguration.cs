using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Communication;
using Quorum.Model.Security;

namespace Quorum.Persistence.Configurations.Communication;

public sealed class NotificationPreferenceConfiguration : IEntityTypeConfiguration<NotificationPreference>
{
	public void Configure(EntityTypeBuilder<NotificationPreference> b)
	{
		b.ToTable("NotificationPreferences");
		b.HasKey(x => x.Id);
		b.Property(x => x.Kind).HasMaxLength(100).IsRequired();
		b.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
		b.HasIndex(x => new { x.UserId, x.Kind }).IsUnique();
	}
}
