using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Boards;

namespace Quorum.Persistence.Configurations.Boards;

public sealed class BoardConnectionConfiguration : IEntityTypeConfiguration<BoardConnection>
{
	public void Configure(EntityTypeBuilder<BoardConnection> b)
	{
		b.ToTable("BoardConnections");
		b.HasKey(x => x.Id);
		b.Property(x => x.Name).HasMaxLength(150).IsRequired();
		b.Property(x => x.BaseUrl).HasMaxLength(500).IsRequired();
		b.Property(x => x.UserEmail).HasMaxLength(200);
		b.Property(x => x.SprintField).HasMaxLength(100);
		b.Property(x => x.StoryPointsField).HasMaxLength(100);
		b.Property(x => x.LastSyncError).HasMaxLength(2000);
		b.Property(x => x.LastSyncErrorCode).HasMaxLength(100);
		b.HasOne(x => x.Team).WithMany().HasForeignKey(x => x.TeamId).OnDelete(DeleteBehavior.Restrict);
		b.HasIndex(x => new { x.TeamId, x.Name }).IsUnique();
	}
}
