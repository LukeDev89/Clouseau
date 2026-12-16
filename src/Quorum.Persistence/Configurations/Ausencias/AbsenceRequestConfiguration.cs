using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Ausencias;
using Quorum.Model.Personas;
using Quorum.Model.Seguridad;
using Quorum.Model.Sistema;

namespace Quorum.Persistence.Configurations.Ausencias;

public sealed class AbsenceRequestConfiguration : IEntityTypeConfiguration<AbsenceRequest>
{
	public void Configure(EntityTypeBuilder<AbsenceRequest> b)
	{
		b.ToTable("AbsenceRequests");
		b.HasKey(x => x.Id);
		b.Property(x => x.Days).HasPrecision(6, 2);
		b.Property(x => x.Comment).HasMaxLength(2000);
		b.Property(x => x.DecisionComment).HasMaxLength(1000);
		b.HasOne(x => x.Person).WithMany().HasForeignKey(x => x.PersonId).OnDelete(DeleteBehavior.Restrict);
		b.HasOne(x => x.AbsenceType).WithMany().HasForeignKey(x => x.AbsenceTypeId).OnDelete(DeleteBehavior.Restrict);
		b.HasOne(x => x.AttachmentFile).WithMany().HasForeignKey(x => x.AttachmentFileId).OnDelete(DeleteBehavior.SetNull);
		b.HasOne(x => x.DecidedBy).WithMany().HasForeignKey(x => x.DecidedById).OnDelete(DeleteBehavior.SetNull);
		b.HasIndex(x => new { x.PersonId, x.StartDate });
		b.HasIndex(x => x.Status);
	}
}
