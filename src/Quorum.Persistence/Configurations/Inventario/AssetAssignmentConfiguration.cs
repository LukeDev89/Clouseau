using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Inventario;
using Quorum.Model.Personas;

namespace Quorum.Persistence.Configurations.Inventario;

public sealed class AssetAssignmentConfiguration : IEntityTypeConfiguration<AssetAssignment>
{
	public void Configure(EntityTypeBuilder<AssetAssignment> b)
	{
		b.ToTable("AssetAssignments");
		b.HasKey(x => x.Id);
		b.Property(x => x.Notes).HasMaxLength(1000);
		b.HasOne(x => x.Asset).WithMany(p => p.Assignments).HasForeignKey(x => x.AssetId).OnDelete(DeleteBehavior.Cascade);
		b.HasOne(x => x.Person).WithMany().HasForeignKey(x => x.PersonId).OnDelete(DeleteBehavior.Restrict);
		b.HasIndex(x => x.AssetId);
		b.HasIndex(x => x.PersonId);
	}
}
