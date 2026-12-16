using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Personas;
using Quorum.Model.Proyectos;

namespace Quorum.Persistence.Configurations.Proyectos;

public sealed class ProjectAssignmentConfiguration : IEntityTypeConfiguration<ProjectAssignment>
{
	public void Configure(EntityTypeBuilder<ProjectAssignment> b)
	{
		b.ToTable("ProjectAssignments");
		b.HasKey(x => x.Id);
		b.Property(x => x.SoldAllocationPercent).HasPrecision(5, 2);
		b.Property(x => x.PlannedAllocationPercent).HasPrecision(5, 2);
		b.HasOne(x => x.Project).WithMany(p => p.Assignments).HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Cascade);
		b.HasOne(x => x.Person).WithMany().HasForeignKey(x => x.PersonId).OnDelete(DeleteBehavior.Restrict);
		b.HasOne(x => x.JobRole).WithMany().HasForeignKey(x => x.JobRoleId).OnDelete(DeleteBehavior.Restrict);
		b.HasIndex(x => new { x.ProjectId, x.PersonId });
		b.HasIndex(x => x.PersonId);
	}
}
