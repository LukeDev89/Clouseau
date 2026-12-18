using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Communication;
using Quorum.Model.Security;

namespace Quorum.Persistence.Configurations.Communication;

public sealed class MentionConfiguration : IEntityTypeConfiguration<Mention>
{
	public void Configure(EntityTypeBuilder<Mention> b)
	{
		b.ToTable("Mentions");
		b.HasKey(x => x.Id);
		b.HasOne(x => x.MentionedUser).WithMany().HasForeignKey(x => x.MentionedUserId).OnDelete(DeleteBehavior.Cascade);
		b.HasIndex(x => new { x.TargetType, x.TargetId });
		b.HasIndex(x => x.MentionedUserId);
	}
}
