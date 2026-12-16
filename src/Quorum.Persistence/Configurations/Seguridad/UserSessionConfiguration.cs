using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Seguridad;

namespace Quorum.Persistence.Configurations.Seguridad;

public sealed class UserSessionConfiguration : IEntityTypeConfiguration<UserSession>
{
	public void Configure(EntityTypeBuilder<UserSession> b)
	{
		b.ToTable("UserSessions");
		b.HasKey(x => x.Id);
		b.Property(x => x.RefreshTokenHash).HasMaxLength(128).IsRequired();
		b.Property(x => x.PreviousRefreshTokenHash).HasMaxLength(128);
		b.Property(x => x.RevokedReason).HasMaxLength(100);
		b.Property(x => x.UserAgent).HasMaxLength(500);
		b.Property(x => x.IpAddress).HasMaxLength(64);
		b.HasOne(x => x.User).WithMany(p => p.Sessions).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
		b.HasIndex(x => x.RefreshTokenHash).IsUnique();
		b.HasIndex(x => x.PreviousRefreshTokenHash);
		b.HasIndex(x => new { x.UserId, x.RevokedAt });
	}
}
