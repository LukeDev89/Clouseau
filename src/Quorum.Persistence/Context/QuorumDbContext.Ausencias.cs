using Microsoft.EntityFrameworkCore;
using Quorum.Model.Ausencias;

namespace Quorum.Persistence.Context;

public partial class QuorumDbContext
{
	public DbSet<AbsenceType> AbsenceTypes => Set<AbsenceType>();
	public DbSet<AbsenceRequest> AbsenceRequests => Set<AbsenceRequest>();
	public DbSet<AbsenceBalance> AbsenceBalances => Set<AbsenceBalance>();
	public DbSet<AbsenceBalanceAdjustment> AbsenceBalanceAdjustments => Set<AbsenceBalanceAdjustment>();
	public DbSet<Holiday> Holidays => Set<Holiday>();
}
