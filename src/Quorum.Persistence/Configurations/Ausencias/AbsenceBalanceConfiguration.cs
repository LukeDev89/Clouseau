using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Ausencias;
using Quorum.Model.Personas;

namespace Quorum.Persistence.Configurations.Ausencias;

public sealed class AbsenceBalanceConfiguration : IEntityTypeConfiguration<AbsenceBalance>
{
	public void Configure(EntityTypeBuilder<AbsenceBalance> b)
	{
		b.ToTable("AbsenceBalances");
		b.HasKey(x => x.Id);
		b.Property(x => x.AllowanceDays).HasPrecision(6, 2);
		b.Property(x => x.CarriedOverDays).HasPrecision(6, 2);
		b.Property(x => x.AdjustmentDays).HasPrecision(6, 2);
		b.Property(x => x.Notes).HasMaxLength(1000);
		b.HasOne(x => x.Person).WithMany().HasForeignKey(x => x.PersonId).OnDelete(DeleteBehavior.Cascade);
		b.HasOne(x => x.AbsenceType).WithMany().HasForeignKey(x => x.AbsenceTypeId).OnDelete(DeleteBehavior.Restrict);
		b.HasIndex(x => new { x.PersonId, x.AbsenceTypeId, x.Year }).IsUnique();
	}
}
