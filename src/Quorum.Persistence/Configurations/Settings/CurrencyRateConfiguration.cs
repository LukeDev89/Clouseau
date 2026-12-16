using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Settings;

namespace Quorum.Persistence.Configurations.Settings;

public sealed class CurrencyRateConfiguration : IEntityTypeConfiguration<CurrencyRate>
{
	public void Configure(EntityTypeBuilder<CurrencyRate> b)
	{
		b.ToTable("CurrencyRates");
		b.HasKey(x => x.Id);
		b.Property(x => x.FromCurrency).HasMaxLength(3).IsRequired();
		b.Property(x => x.ToCurrency).HasMaxLength(3).IsRequired();
		b.Property(x => x.Rate).HasPrecision(18, 6);
		b.HasIndex(x => new { x.Date, x.FromCurrency, x.ToCurrency }).IsUnique();
	}
}
