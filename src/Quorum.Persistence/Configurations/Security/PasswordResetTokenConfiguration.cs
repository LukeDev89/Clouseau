using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Security;

namespace Quorum.Persistence.Configurations.Security;

public sealed class PasswordResetTokenConfiguration : IEntityTypeConfiguration<PasswordResetToken>
{
	public void Configure(EntityTypeBuilder<PasswordResetToken> b)
	{
		b.ToTable("PasswordResetTokens");
		b.HasKey(x => x.Id);
		b.Property(x => x.TokenHash).HasMaxLength(128).IsRequired();
		b.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
		b.HasIndex(x => x.TokenHash).IsUnique();
	}
}
