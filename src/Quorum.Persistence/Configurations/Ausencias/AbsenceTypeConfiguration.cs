using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Ausencias;

namespace Quorum.Persistence.Configurations.Ausencias;

public sealed class AbsenceTypeConfiguration : IEntityTypeConfiguration<AbsenceType>
{
	public void Configure(EntityTypeBuilder<AbsenceType> b)
	{
		b.ToTable("AbsenceTypes");
		b.HasKey(x => x.Id);
		b.Property(x => x.Name).HasMaxLength(100).IsRequired();
		b.Property(x => x.AnnualAllowanceDays).HasPrecision(6, 2);
		b.Property(x => x.HelperMessage).HasMaxLength(1000);
		b.Property(x => x.Color).HasMaxLength(20);
		b.HasIndex(x => x.Name).IsUnique();
	}
}
