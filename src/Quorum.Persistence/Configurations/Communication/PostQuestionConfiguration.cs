using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Communication;

namespace Quorum.Persistence.Configurations.Communication;

public sealed class PostQuestionConfiguration : IEntityTypeConfiguration<PostQuestion>
{
	public void Configure(EntityTypeBuilder<PostQuestion> b)
	{
		b.ToTable("PostQuestions");
		b.HasKey(x => x.Id);
		b.Property(x => x.Text).HasMaxLength(500).IsRequired();
		b.HasOne(x => x.Post).WithMany(p => p.Questions).HasForeignKey(x => x.PostId).OnDelete(DeleteBehavior.Cascade);
		b.HasIndex(x => new { x.PostId, x.Position });
	}
}
