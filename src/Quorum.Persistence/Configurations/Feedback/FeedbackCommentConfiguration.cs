using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Feedback;
using Quorum.Model.Seguridad;

namespace Quorum.Persistence.Configurations.Feedback;

public sealed class FeedbackCommentConfiguration : IEntityTypeConfiguration<FeedbackComment>
{
	public void Configure(EntityTypeBuilder<FeedbackComment> b)
	{
		b.ToTable("FeedbackComments");
		b.HasKey(x => x.Id);
		b.Property(x => x.Body).IsRequired();
		b.HasOne(x => x.Review).WithMany(p => p.Comments).HasForeignKey(x => x.ReviewId).OnDelete(DeleteBehavior.Cascade);
		b.HasOne(x => x.AuthorUser).WithMany().HasForeignKey(x => x.AuthorUserId).OnDelete(DeleteBehavior.Restrict);
		b.HasIndex(x => x.ReviewId);
	}
}
