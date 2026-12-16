using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Personas;
using Quorum.Model.Proyectos;
using Quorum.Model.Tableros;

namespace Quorum.Persistence.Configurations.Tableros;

public sealed class WorkItemConfiguration : IEntityTypeConfiguration<WorkItem>
{
	public void Configure(EntityTypeBuilder<WorkItem> b)
	{
		b.ToTable("WorkItems");
		b.HasKey(x => x.Id);
		b.Property(x => x.ExternalId).HasMaxLength(100);
		b.Property(x => x.ExternalKey).HasMaxLength(100);
		b.Property(x => x.Url).HasMaxLength(1000);
		b.Property(x => x.Title).HasMaxLength(500).IsRequired();
		b.Property(x => x.Description).HasMaxLength(4000);
		b.Property(x => x.Type).HasMaxLength(100);
		b.Property(x => x.State).HasMaxLength(100);
		b.Property(x => x.AssigneeName).HasMaxLength(200);
		b.Property(x => x.SprintName).HasMaxLength(200);
		b.Property(x => x.OriginalEstimateHours).HasPrecision(8, 2);
		b.Property(x => x.RemainingHours).HasPrecision(8, 2);
		b.Property(x => x.CompletedHours).HasPrecision(8, 2);
		b.Property(x => x.StoryPoints).HasPrecision(8, 2);
		b.Property(x => x.Priority).HasMaxLength(50);
		b.Property(x => x.ParentExternalId).HasMaxLength(100);
		b.HasOne(x => x.Project).WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict);
		b.HasOne(x => x.AssigneePerson).WithMany().HasForeignKey(x => x.AssigneePersonId).OnDelete(DeleteBehavior.SetNull);
		b.HasOne(x => x.BoardConnection).WithMany().HasForeignKey(x => x.BoardConnectionId).OnDelete(DeleteBehavior.Restrict);
		b.HasOne(x => x.ProjectBoardLink).WithMany().HasForeignKey(x => x.ProjectBoardLinkId).OnDelete(DeleteBehavior.SetNull);
		// One row per external item and project (internal tasks have no ExternalId and are not limited).
		b.HasIndex(x => new { x.ProjectId, x.BoardConnectionId, x.ExternalId }).IsUnique().HasFilter("\"ExternalId\" IS NOT NULL");
		b.HasIndex(x => x.ProjectBoardLinkId);
		b.HasIndex(x => x.BoardConnectionId);
		b.HasIndex(x => new { x.AssigneePersonId, x.IsActive });
	}
}
