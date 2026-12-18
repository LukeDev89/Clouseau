using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Communication;
using Quorum.Model.Security;

namespace Quorum.Persistence.Configurations.Communication;

public sealed class ReactionConfiguration : IEntityTypeConfiguration<Reaction>
{
	public void Configure(EntityTypeBuilder<Reaction> b)
	{
		b.ToTable("Reactions");
		b.HasKey(x => x.Id);
		b.Property(x => x.Emoji).HasMaxLength(32).IsRequired();
		b.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
		b.HasIndex(x => new { x.TargetType, x.TargetId, x.UserId, x.Emoji }).IsUnique();
	}
}
