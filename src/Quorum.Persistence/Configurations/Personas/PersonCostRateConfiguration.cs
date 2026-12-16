using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Personas;

namespace Quorum.Persistence.Configurations.Personas;

public sealed class PersonCostRateConfiguration : IEntityTypeConfiguration<PersonCostRate>
{
	public void Configure(EntityTypeBuilder<PersonCostRate> b)
	{
		b.ToTable("PersonCostRates");
		b.HasKey(x => x.Id);
		b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
		b.Property(x => x.MonthlyHours).HasPrecision(6, 2);
		b.Property(x => x.HourlyCost).HasPrecision(18, 4);
		b.HasOne(x => x.Person).WithMany(p => p.CostRates).HasForeignKey(x => x.PersonId).OnDelete(DeleteBehavior.Cascade);
		b.HasIndex(x => new { x.PersonId, x.ValidFrom }).IsUnique();
	}
}
