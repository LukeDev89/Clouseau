using Microsoft.EntityFrameworkCore;
using Quorum.Model.Seguridad;

namespace Quorum.Persistence.Context;

// Atajos de Seguridad. Cada módulo puede agregar su propio archivo parcial (QuorumDbContext.<Modulo>.cs) o usar Set<T>().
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
