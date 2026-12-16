using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Inventario;

namespace Quorum.Persistence.Configurations.Inventario;

public sealed class AssetConfiguration : IEntityTypeConfiguration<Asset>
{
	public void Configure(EntityTypeBuilder<Asset> b)
	{
		b.ToTable("Assets");
		b.HasKey(x => x.Id);
		b.Property(x => x.Code).HasMaxLength(50).IsRequired();
		b.Property(x => x.Brand).HasMaxLength(100);
		b.Property(x => x.Model).HasMaxLength(100);
		b.Property(x => x.SerialNumber).HasMaxLength(100);
		b.Property(x => x.Specs).HasMaxLength(2000);
		b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
		b.HasIndex(x => x.Code).IsUnique();
		b.HasIndex(x => x.SerialNumber);
	}
}
