using Microsoft.EntityFrameworkCore;
using Quorum.Model.Settings;

namespace Quorum.Persistence.Context;

public partial class QuorumDbContext
{
	public DbSet<CompanyProfile> CompanyProfiles => Set<CompanyProfile>();
	public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();
	public DbSet<MailSettings> MailSettings => Set<MailSettings>();
	public DbSet<MailOutbox> MailOutbox => Set<MailOutbox>();
	public DbSet<StoredFile> StoredFiles => Set<StoredFile>();
	public DbSet<CurrencyRate> CurrencyRates => Set<CurrencyRate>();
}
