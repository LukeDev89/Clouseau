using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Ausencias;

namespace Quorum.Persistence.Configurations.Ausencias;

public sealed class HolidayConfiguration : IEntityTypeConfiguration<Holiday>
{
	public void Configure(EntityTypeBuilder<Holiday> b)
	{
		b.ToTable("Holidays");
		b.HasKey(x => x.Id);
		b.Property(x => x.Name).HasMaxLength(200).IsRequired();
		b.Property(x => x.Province).HasMaxLength(100);
		b.HasIndex(x => new { x.Date, x.Province }).IsUnique().AreNullsDistinct(false);
	}
}
