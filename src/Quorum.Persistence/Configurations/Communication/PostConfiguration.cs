using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Communication;
using Quorum.Model.Security;

namespace Quorum.Persistence.Configurations.Communication;

public sealed class PostConfiguration : IEntityTypeConfiguration<Post>
{
	public void Configure(EntityTypeBuilder<Post> b)
	{
		b.ToTable("Posts");
		b.HasKey(x => x.Id);
		b.Property(x => x.Title).HasMaxLength(200);
		b.Property(x => x.Body).IsRequired();
		b.Property(x => x.RelatedType).HasMaxLength(50);
		b.HasOne(x => x.Channel).WithMany(p => p.Posts).HasForeignKey(x => x.ChannelId).OnDelete(DeleteBehavior.Restrict);
		b.HasOne(x => x.AuthorUser).WithMany().HasForeignKey(x => x.AuthorUserId).OnDelete(DeleteBehavior.Restrict);
		b.HasIndex(x => new { x.ChannelId, x.CreatedAt });
		b.HasIndex(x => new { x.RelatedType, x.RelatedId });
		b.HasIndex(x => x.CreatedAt);
	}
}
