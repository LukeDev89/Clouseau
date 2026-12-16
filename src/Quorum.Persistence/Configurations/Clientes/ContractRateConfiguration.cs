using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Clientes;
using Quorum.Model.Personas;

namespace Quorum.Persistence.Configurations.Clientes;

public sealed class ContractRateConfiguration : IEntityTypeConfiguration<ContractRate>
{
	public void Configure(EntityTypeBuilder<ContractRate> b)
	{
		b.ToTable("ContractRates");
		b.HasKey(x => x.Id);
		b.HasOne(x => x.Contract).WithMany(p => p.Rates).HasForeignKey(x => x.ContractId).OnDelete(DeleteBehavior.Cascade);
		b.HasOne(x => x.JobRole).WithMany().HasForeignKey(x => x.JobRoleId).OnDelete(DeleteBehavior.Restrict);
		b.HasOne(x => x.Seniority).WithMany().HasForeignKey(x => x.SeniorityId).OnDelete(DeleteBehavior.Restrict);
		b.HasIndex(x => new { x.ContractId, x.JobRoleId, x.SeniorityId });
	}
}
