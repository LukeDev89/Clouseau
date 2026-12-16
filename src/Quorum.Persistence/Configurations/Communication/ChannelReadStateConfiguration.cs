using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Communication;
using Quorum.Model.Security;

namespace Quorum.Persistence.Configurations.Communication;

public sealed class ChannelReadStateConfiguration : IEntityTypeConfiguration<ChannelReadState>
{
	public void Configure(EntityTypeBuilder<ChannelReadState> b)
	{
		b.ToTable("ChannelReadStates");
		b.HasKey(x => x.Id);
		b.HasOne(x => x.Channel).WithMany().HasForeignKey(x => x.ChannelId).OnDelete(DeleteBehavior.Cascade);
		b.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
		b.HasIndex(x => new { x.ChannelId, x.UserId }).IsUnique();
	}
}
