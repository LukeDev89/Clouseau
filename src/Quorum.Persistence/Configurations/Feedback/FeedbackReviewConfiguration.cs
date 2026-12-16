using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Feedback;
using Quorum.Model.Personas;

namespace Quorum.Persistence.Configurations.Feedback;

public sealed class FeedbackReviewConfiguration : IEntityTypeConfiguration<FeedbackReview>
{
	public void Configure(EntityTypeBuilder<FeedbackReview> b)
	{
		b.ToTable("FeedbackReviews");
		b.HasKey(x => x.Id);
		b.HasOne(x => x.Cycle).WithMany(p => p.Reviews).HasForeignKey(x => x.CycleId).OnDelete(DeleteBehavior.Restrict);
		b.HasOne(x => x.Person).WithMany().HasForeignKey(x => x.PersonId).OnDelete(DeleteBehavior.Restrict);
		b.HasOne(x => x.ReviewerPerson).WithMany().HasForeignKey(x => x.ReviewerPersonId).OnDelete(DeleteBehavior.Restrict);
		b.HasIndex(x => new { x.CycleId, x.PersonId, x.ReviewerPersonId }).IsUnique();
	}
}
