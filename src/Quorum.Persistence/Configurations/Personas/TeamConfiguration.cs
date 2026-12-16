using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Personas;

namespace Quorum.Persistence.Configurations.Personas;

public sealed class TeamConfiguration : IEntityTypeConfiguration<Team>
{
	public void Configure(EntityTypeBuilder<Team> b)
	{
		b.ToTable("Teams");
		b.HasKey(x => x.Id);
		b.Property(x => x.Name).HasMaxLength(150).IsRequired();
		b.Property(x => x.Description).HasMaxLength(1000);
		b.HasOne(x => x.LeadPerson).WithMany().HasForeignKey(x => x.LeadPersonId).OnDelete(DeleteBehavior.SetNull);
		b.HasIndex(x => x.Name).IsUnique();
	}
}
