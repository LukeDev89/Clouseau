using Microsoft.EntityFrameworkCore;
using Quorum.Model.Security;

namespace Quorum.Persistence.Context;

// Security shortcuts. Each module can add its own partial file (QuorumDbContext.<Module>.cs) or use Set<T>().
public partial class QuorumDbContext
{
	public DbSet<User> Users => Set<User>();
	public DbSet<Role> Roles => Set<Role>();
	public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
	public DbSet<UserRole> UserRoles => Set<UserRole>();
	public DbSet<UserSession> UserSessions => Set<UserSession>();
	public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();
	public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
}
