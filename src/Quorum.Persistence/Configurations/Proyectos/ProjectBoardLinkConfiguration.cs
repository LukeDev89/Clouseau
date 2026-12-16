using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Proyectos;
using Quorum.Model.Tableros;

namespace Quorum.Persistence.Configurations.Proyectos;

public sealed class ProjectBoardLinkConfiguration : IEntityTypeConfiguration<ProjectBoardLink>
{
	public void Configure(EntityTypeBuilder<ProjectBoardLink> b)
	{
		b.ToTable("ProjectBoardLinks");
		b.HasKey(x => x.Id);
		b.Property(x => x.ExternalProjectId).HasMaxLength(200).IsRequired();
		b.Property(x => x.ExternalProjectName).HasMaxLength(200);
		b.Property(x => x.Filter).HasMaxLength(2000);
		b.HasOne(x => x.Project).WithMany(p => p.BoardLinks).HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Cascade);
		b.HasOne(x => x.BoardConnection).WithMany().HasForeignKey(x => x.BoardConnectionId).OnDelete(DeleteBehavior.Restrict);
		b.HasIndex(x => x.ProjectId);
		b.HasIndex(x => x.BoardConnectionId);
	}
}
