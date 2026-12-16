using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Comunicacion;
using Quorum.Model.Personas;
using Quorum.Model.Proyectos;

namespace Quorum.Persistence.Configurations.Comunicacion;

public sealed class ChannelConfiguration : IEntityTypeConfiguration<Channel>
{
	public void Configure(EntityTypeBuilder<Channel> b)
	{
		b.ToTable("Channels");
		b.HasKey(x => x.Id);
		b.Property(x => x.Name).HasMaxLength(150).IsRequired();
		b.HasOne(x => x.Team).WithMany().HasForeignKey(x => x.TeamId).OnDelete(DeleteBehavior.SetNull);
		b.HasOne(x => x.Project).WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.SetNull);
		b.HasIndex(x => x.TeamId).IsUnique();
		b.HasIndex(x => x.ProjectId).IsUnique();
		b.HasIndex(x => x.Kind);
	}
}
