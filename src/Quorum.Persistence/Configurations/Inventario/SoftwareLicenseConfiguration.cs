using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Inventario;

namespace Quorum.Persistence.Configurations.Inventario;

public sealed class SoftwareLicenseConfiguration : IEntityTypeConfiguration<SoftwareLicense>
{
	public void Configure(EntityTypeBuilder<SoftwareLicense> b)
	{
		b.ToTable("SoftwareLicenses");
		b.HasKey(x => x.Id);
		b.Property(x => x.Name).HasMaxLength(200).IsRequired();
		b.Property(x => x.Vendor).HasMaxLength(200);
		b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
	}
}
