using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Inventario;

namespace Quorum.Persistence.Configurations.Inventario;

public sealed class SoftwareSubscriptionConfiguration : IEntityTypeConfiguration<SoftwareSubscription>
{
	public void Configure(EntityTypeBuilder<SoftwareSubscription> b)
	{
		b.ToTable("SoftwareSubscriptions");
		b.HasKey(x => x.Id);
		b.Property(x => x.Name).HasMaxLength(200).IsRequired();
		b.Property(x => x.Vendor).HasMaxLength(200);
		b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
		b.Property(x => x.Notes).HasMaxLength(2000);
		b.HasIndex(x => x.RenewalDate);
	}
}
