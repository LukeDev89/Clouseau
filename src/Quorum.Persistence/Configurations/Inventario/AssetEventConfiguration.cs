using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Inventario;

namespace Quorum.Persistence.Configurations.Inventario;

public sealed class AssetEventConfiguration : IEntityTypeConfiguration<AssetEvent>
{
	public void Configure(EntityTypeBuilder<AssetEvent> b)
	{
		b.ToTable("AssetEvents");
		b.HasKey(x => x.Id);
		b.Property(x => x.Notes).HasMaxLength(2000);
		b.Property(x => x.UserName).HasMaxLength(200);
		b.HasOne(x => x.Asset).WithMany(p => p.Events).HasForeignKey(x => x.AssetId).OnDelete(DeleteBehavior.Cascade);
		b.HasOne(x => x.Person).WithMany().HasForeignKey(x => x.PersonId).OnDelete(DeleteBehavior.Restrict);
		b.HasIndex(x => new { x.AssetId, x.At });
	}
}
