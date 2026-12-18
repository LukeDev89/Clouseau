using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Communication;
using Quorum.Model.Settings;

namespace Quorum.Persistence.Configurations.Communication;

public sealed class PostAttachmentConfiguration : IEntityTypeConfiguration<PostAttachment>
{
	public void Configure(EntityTypeBuilder<PostAttachment> b)
	{
		b.ToTable("PostAttachments");
		b.HasKey(x => x.Id);
		b.HasOne(x => x.Post).WithMany(p => p.Attachments).HasForeignKey(x => x.PostId).OnDelete(DeleteBehavior.Cascade);
		b.HasOne(x => x.File).WithMany().HasForeignKey(x => x.FileId).OnDelete(DeleteBehavior.Restrict);
		b.HasIndex(x => x.PostId);
	}
}
