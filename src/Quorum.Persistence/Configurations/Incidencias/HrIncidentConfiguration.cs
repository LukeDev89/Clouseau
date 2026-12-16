using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Incidencias;
using Quorum.Model.Personas;
using Quorum.Model.Seguridad;

namespace Quorum.Persistence.Configurations.Incidencias;

public sealed class HrIncidentConfiguration : IEntityTypeConfiguration<HrIncident>
{
	public void Configure(EntityTypeBuilder<HrIncident> b)
	{
		b.ToTable("HrIncidents");
		b.HasKey(x => x.Id);
		b.Property(x => x.Title).HasMaxLength(200).IsRequired();
		b.Property(x => x.Description).IsRequired();
		b.Property(x => x.Category).HasMaxLength(100).IsRequired();
		b.HasOne(x => x.SubjectPerson).WithMany().HasForeignKey(x => x.SubjectPersonId).OnDelete(DeleteBehavior.Restrict);
		b.HasOne(x => x.ReporterUser).WithMany().HasForeignKey(x => x.ReporterUserId).OnDelete(DeleteBehavior.Restrict);
		b.HasIndex(x => x.SubjectPersonId);
		b.HasIndex(x => x.Status);
	}
}
