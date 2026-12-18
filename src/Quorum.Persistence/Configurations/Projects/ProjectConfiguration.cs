using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Clients;
using Quorum.Model.People;
using Quorum.Model.Projects;

namespace Quorum.Persistence.Configurations.Projects;

public sealed class ProjectConfiguration : IEntityTypeConfiguration<Project>
{
	public void Configure(EntityTypeBuilder<Project> b)
	{
		b.ToTable("Projects");
		b.HasKey(x => x.Id);
		b.Property(x => x.Code).HasMaxLength(30).IsRequired();
		b.Property(x => x.Name).HasMaxLength(200).IsRequired();
		b.Property(x => x.BudgetHours).HasPrecision(10, 2);
		b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
		b.Property(x => x.Color).HasMaxLength(20);
		b.HasOne(x => x.Client).WithMany().HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Restrict);
		b.HasOne(x => x.Contract).WithMany().HasForeignKey(x => x.ContractId).OnDelete(DeleteBehavior.Restrict);
		b.HasOne(x => x.Team).WithMany().HasForeignKey(x => x.TeamId).OnDelete(DeleteBehavior.SetNull);
		b.HasOne(x => x.ManagerPerson).WithMany().HasForeignKey(x => x.ManagerPersonId).OnDelete(DeleteBehavior.SetNull);
		b.HasIndex(x => x.Code).IsUnique();
		b.HasIndex(x => x.ClientId);
		b.HasIndex(x => x.ManagerPersonId);
		b.HasIndex(x => x.TeamId);
		b.HasIndex(x => x.Status);
	}
}
