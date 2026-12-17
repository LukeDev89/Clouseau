using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Communication;

namespace Quorum.Persistence.Configurations.Communication;

public sealed class PostFormAnswerConfiguration : IEntityTypeConfiguration<PostFormAnswer>
{
	public void Configure(EntityTypeBuilder<PostFormAnswer> b)
	{
		b.ToTable("PostFormAnswers");
		b.HasKey(x => x.Id);
		b.Property(x => x.Text).HasMaxLength(2000);
		b.HasOne(x => x.Response).WithMany(r => r.Answers).HasForeignKey(x => x.ResponseId).OnDelete(DeleteBehavior.Cascade);
		b.HasOne(x => x.Question).WithMany().HasForeignKey(x => x.QuestionId).OnDelete(DeleteBehavior.Cascade);
		b.HasIndex(x => new { x.ResponseId, x.QuestionId }).IsUnique();
	}
}
