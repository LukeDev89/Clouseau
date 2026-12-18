using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Feedback;

namespace Quorum.Persistence.Configurations.Feedback;

public sealed class FeedbackCriterionConfiguration : IEntityTypeConfiguration<FeedbackCriterion>
{
	public void Configure(EntityTypeBuilder<FeedbackCriterion> b)
	{
		b.ToTable("FeedbackCriteria");
		b.HasKey(x => x.Id);
		b.Property(x => x.Name).HasMaxLength(200).IsRequired();
		b.Property(x => x.Description).HasMaxLength(1000);
		b.HasOne(x => x.Category).WithMany(p => p.Criteria).HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Cascade);
		b.HasIndex(x => x.CategoryId);
	}
}
