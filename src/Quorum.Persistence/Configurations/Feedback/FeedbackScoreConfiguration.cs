using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Feedback;

namespace Quorum.Persistence.Configurations.Feedback;

public sealed class FeedbackScoreConfiguration : IEntityTypeConfiguration<FeedbackScore>
{
	public void Configure(EntityTypeBuilder<FeedbackScore> b)
	{
		b.ToTable("FeedbackScores");
		b.HasKey(x => x.Id);
		b.Property(x => x.Comment).HasMaxLength(2000);
		b.HasOne(x => x.Review).WithMany(p => p.Scores).HasForeignKey(x => x.ReviewId).OnDelete(DeleteBehavior.Cascade);
		b.HasOne(x => x.Criterion).WithMany().HasForeignKey(x => x.CriterionId).OnDelete(DeleteBehavior.Restrict);
		b.HasIndex(x => new { x.ReviewId, x.CriterionId }).IsUnique();
	}
}
