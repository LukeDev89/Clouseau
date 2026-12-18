using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Feedback;

namespace Quorum.Persistence.Configurations.Feedback;

public sealed class FeedbackCycleConfiguration : IEntityTypeConfiguration<FeedbackCycle>
{
	public void Configure(EntityTypeBuilder<FeedbackCycle> b)
	{
		b.ToTable("FeedbackCycles");
		b.HasKey(x => x.Id);
		b.Property(x => x.Name).HasMaxLength(150).IsRequired();
	}
}
