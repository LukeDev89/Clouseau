using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Personas;

namespace Quorum.Persistence.Configurations.Personas;

public sealed class TeamMemberConfiguration : IEntityTypeConfiguration<TeamMember>
{
	public void Configure(EntityTypeBuilder<TeamMember> b)
	{
		b.ToTable("TeamMembers");
		b.HasKey(x => x.Id);
		b.HasOne(x => x.Team).WithMany(p => p.Members).HasForeignKey(x => x.TeamId).OnDelete(DeleteBehavior.Cascade);
		b.HasOne(x => x.Person).WithMany().HasForeignKey(x => x.PersonId).OnDelete(DeleteBehavior.Cascade);
		b.HasIndex(x => new { x.TeamId, x.PersonId });
		b.HasIndex(x => x.PersonId);
	}
}
