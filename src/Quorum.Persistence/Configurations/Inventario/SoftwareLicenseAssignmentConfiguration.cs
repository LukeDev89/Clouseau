using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Inventario;
using Quorum.Model.Personas;

namespace Quorum.Persistence.Configurations.Inventario;

public sealed class SoftwareLicenseAssignmentConfiguration : IEntityTypeConfiguration<SoftwareLicenseAssignment>
{
	public void Configure(EntityTypeBuilder<SoftwareLicenseAssignment> b)
	{
		b.ToTable("SoftwareLicenseAssignments");
		b.HasKey(x => x.Id);
		b.HasOne(x => x.License).WithMany(p => p.Assignments).HasForeignKey(x => x.LicenseId).OnDelete(DeleteBehavior.Cascade);
		b.HasOne(x => x.Person).WithMany().HasForeignKey(x => x.PersonId).OnDelete(DeleteBehavior.Restrict);
		b.HasIndex(x => x.LicenseId);
		b.HasIndex(x => x.PersonId);
	}
}
