using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Settings;

namespace Quorum.Persistence.Configurations.Settings;

public sealed class CompanyProfileConfiguration : IEntityTypeConfiguration<CompanyProfile>
{
	public void Configure(EntityTypeBuilder<CompanyProfile> b)
	{
		b.ToTable("CompanyProfiles");
		b.HasKey(x => x.Id);
		b.Property(x => x.Name).HasMaxLength(200).IsRequired();
		b.Property(x => x.LegalName).HasMaxLength(200);
		b.Property(x => x.TaxId).HasMaxLength(20);
		b.Property(x => x.DefaultCurrency).HasMaxLength(3).IsRequired();
		b.Property(x => x.ReportingCurrency).HasMaxLength(3).IsRequired();
		b.Property(x => x.WorkdayHours).HasPrecision(4, 2);
		b.Property(x => x.WorkWeek).HasConversion<int>();
		b.Property(x => x.Timezone).HasMaxLength(64).IsRequired();
		b.HasOne(x => x.LogoFile).WithMany().HasForeignKey(x => x.LogoFileId).OnDelete(DeleteBehavior.SetNull);
		b.ComplexProperty(x => x.TimeEntryRules, r =>
		{
			r.Property(x => x.MaxHoursPerDay).HasPrecision(4, 2);
		});
	}
}
