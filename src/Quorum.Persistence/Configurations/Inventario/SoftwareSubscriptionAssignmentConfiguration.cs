using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Inventario;

namespace Quorum.Persistence.Configurations.Inventario;

public sealed class SoftwareSubscriptionAssignmentConfiguration : IEntityTypeConfiguration<SoftwareSubscriptionAssignment>
{
	public void Configure(EntityTypeBuilder<SoftwareSubscriptionAssignment> b)
	{
		b.ToTable("SoftwareSubscriptionAssignments");
		b.HasKey(x => x.Id);
		b.HasOne(x => x.Subscription).WithMany(p => p.Assignments).HasForeignKey(x => x.SubscriptionId).OnDelete(DeleteBehavior.Cascade);
		b.HasOne(x => x.Person).WithMany().HasForeignKey(x => x.PersonId).OnDelete(DeleteBehavior.Restrict);
		b.HasIndex(x => x.SubscriptionId);
		b.HasIndex(x => x.PersonId);
	}
}
