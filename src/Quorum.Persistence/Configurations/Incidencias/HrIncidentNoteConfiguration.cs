using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Incidencias;
using Quorum.Model.Seguridad;

namespace Quorum.Persistence.Configurations.Incidencias;

public sealed class HrIncidentNoteConfiguration : IEntityTypeConfiguration<HrIncidentNote>
{
	public void Configure(EntityTypeBuilder<HrIncidentNote> b)
	{
		b.ToTable("HrIncidentNotes");
		b.HasKey(x => x.Id);
		b.Property(x => x.Body).IsRequired();
		b.HasOne(x => x.Incident).WithMany(p => p.Notes).HasForeignKey(x => x.IncidentId).OnDelete(DeleteBehavior.Cascade);
		b.HasOne(x => x.AuthorUser).WithMany().HasForeignKey(x => x.AuthorUserId).OnDelete(DeleteBehavior.Restrict);
		b.HasIndex(x => x.IncidentId);
	}
}
