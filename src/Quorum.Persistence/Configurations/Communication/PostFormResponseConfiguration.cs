using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Communication;

namespace Quorum.Persistence.Configurations.Communication;

public sealed class PostFormResponseConfiguration : IEntityTypeConfiguration<PostFormResponse>
{
	public void Configure(EntityTypeBuilder<PostFormResponse> b)
	{
		b.ToTable("PostFormResponses");
		b.HasKey(x => x.Id);
		b.HasOne(x => x.Post).WithMany().HasForeignKey(x => x.PostId).OnDelete(DeleteBehavior.Cascade);
		b.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
		b.HasIndex(x => new { x.PostId, x.UserId }).IsUnique();
	}
}
