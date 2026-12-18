using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Communication;
using Quorum.Model.Security;

namespace Quorum.Persistence.Configurations.Communication;

public sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
	public void Configure(EntityTypeBuilder<Notification> b)
	{
		b.ToTable("Notifications");
		b.HasKey(x => x.Id);
		b.Property(x => x.Kind).HasMaxLength(100).IsRequired();
		b.Property(x => x.Title).HasMaxLength(300).IsRequired();
		b.Property(x => x.Body).HasMaxLength(2000);
		b.Property(x => x.Link).HasMaxLength(500);
		b.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
		b.HasIndex(x => new { x.UserId, x.IsRead, x.CreatedAt });
	}
}
