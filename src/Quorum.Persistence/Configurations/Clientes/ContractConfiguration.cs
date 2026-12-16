using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Clientes;

namespace Quorum.Persistence.Configurations.Clientes;

public sealed class ContractConfiguration : IEntityTypeConfiguration<Contract>
{
	public void Configure(EntityTypeBuilder<Contract> b)
	{
		b.ToTable("Contracts");
		b.HasKey(x => x.Id);
		b.Property(x => x.Name).HasMaxLength(200).IsRequired();
		b.Property(x => x.Code).HasMaxLength(50);
		b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
		b.Property(x => x.MonthlyHours).HasPrecision(8, 2);
		b.Property(x => x.TotalHours).HasPrecision(10, 2);
		b.HasOne(x => x.Client).WithMany(p => p.Contracts).HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Restrict);
		b.HasIndex(x => x.ClientId);
		b.HasIndex(x => x.Code);
	}
}
