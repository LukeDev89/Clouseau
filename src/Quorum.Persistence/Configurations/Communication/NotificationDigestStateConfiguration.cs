using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Communication;

namespace Quorum.Persistence.Configurations.Communication;

public sealed class NotificationDigestStateConfiguration : IEntityTypeConfiguration<NotificationDigestState>
{
	public void Configure(EntityTypeBuilder<NotificationDigestState> b)
	{
		b.ToTable("NotificationDigestStates");
		b.HasKey(x => x.Id);
		b.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
		b.HasIndex(x => x.UserId).IsUnique();
	}
}
