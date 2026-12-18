using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Feedback;

namespace Quorum.Persistence.Configurations.Feedback;

public sealed class FeedbackCategoryConfiguration : IEntityTypeConfiguration<FeedbackCategory>
{
	public void Configure(EntityTypeBuilder<FeedbackCategory> b)
	{
		b.ToTable("FeedbackCategories");
		b.HasKey(x => x.Id);
		b.Property(x => x.Name).HasMaxLength(150).IsRequired();
		b.HasIndex(x => x.Name).IsUnique();
	}
}
