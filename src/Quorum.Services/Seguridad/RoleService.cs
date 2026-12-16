using FluentValidation;
using Quorum.Contracts.Errores;
using Quorum.Contracts.Seguridad;
using Quorum.Model.Seguridad;

namespace Quorum.Services.Seguridad;

/// <summary>Configuración > Usuarios y roles: roles y sus permisos. Los roles de fábrica no se editan (los sincroniza la semilla).</summary>
public interface IRoleService
{
	Task<IReadOnlyList<RoleDto>> ListAsync(CancellationToken cancellationToken = default);
	IReadOnlyList<PermissionGroupDto> PermissionGroups();
	Task<RoleDto> CreateAsync(SaveRoleRequest request, CancellationToken cancellationToken = default);
	Task<RoleDto> UpdateAsync(Guid id, SaveRoleRequest request, CancellationToken cancellationToken = default);
	Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}

public sealed class SaveRoleRequestValidator : AbstractValidator<SaveRoleRequest>
{
	public SaveRoleRequestValidator()
	{
		RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
		RuleFor(x => x.Description).MaximumLength(500);
		RuleForEach(x => x.Permissions).Must(QuorumPermissions.Exists).WithMessage("El permiso {PropertyValue} no existe.");
	}
}

public sealed class RoleService(QuorumDbContext db, IAuditLogger audit, TimeProvider clock) : IRoleService
{
	public async Task<IReadOnlyList<RoleDto>> ListAsync(CancellationToken cancellationToken = default)
	{
		var roles = await db.Set<Role>().AsNoTracking()
			.OrderByDescending(r => r.IsSystem).ThenBy(r => r.Name)
			.Select(r => new { r.Id, r.Name, r.Description, r.IsSystem, Users = r.UserRoles.Count(ur => ur.User.IsActive), Permissions = r.Permissions.Select(p => p.Permission).ToList() })
			.ToListAsync(cancellationToken);
		// Los de fábrica primero, en el orden de QuorumPermissions.Roles.Factory.
		var order = QuorumPermissions.Roles.Factory.Select((n, i) => (n, i)).ToDictionary(x => x.n, x => x.i, StringComparer.OrdinalIgnoreCase);
		return roles
			.OrderBy(r => order.TryGetValue(r.Name, out var i) ? i : int.MaxValue).ThenBy(r => r.Name)
			.Select(r => new RoleDto(r.Id, r.Name, r.Description, r.IsSystem, r.Users, Sorted(r.Permissions)))
			.ToList();
	}

	public IReadOnlyList<PermissionGroupDto> PermissionGroups() =>
		QuorumPermissions.Groups.Select(g => new PermissionGroupDto(g.Module, g.Permissions)).ToList();

	public async Task<RoleDto> CreateAsync(SaveRoleRequest request, CancellationToken cancellationToken = default)
	{
		await EnsureUniqueAsync(null, request.Name, cancellationToken);
		var role = new Role { Name = request.Name.Trim(), Description = request.Description?.Trim() };
		foreach (var p in request.Permissions.Distinct(StringComparer.Ordinal))
			role.Permissions.Add(new RolePermission { Permission = p });
		db.Set<Role>().Add(role);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(AuditActions.RolCreado, nameof(Role), role.Id.ToString(), new { role.Name, request.Permissions }, cancellationToken);
		return (await ListAsync(cancellationToken)).First(r => r.Id == role.Id);
	}

	public async Task<RoleDto> UpdateAsync(Guid id, SaveRoleRequest request, CancellationToken cancellationToken = default)
	{
		var role = await db.Set<Role>().Include(r => r.Permissions).FirstOrDefaultAsync(r => r.Id == id, cancellationToken)
			?? throw new NotFoundException("No se encontró el rol.");
		if (role.IsSystem)
			throw new QuorumException(ErrorCodes.Roles.RolDeFabrica, "Los roles de fábrica no se modifican: creá un rol nuevo con los permisos que necesites.");
		await EnsureUniqueAsync(id, request.Name, cancellationToken);

		var desired = request.Permissions.ToHashSet(StringComparer.Ordinal);
		var changed = !role.Permissions.Select(p => p.Permission).ToHashSet(StringComparer.Ordinal).SetEquals(desired);
		role.Name = request.Name.Trim();
		role.Description = request.Description?.Trim();
		role.Permissions.RemoveAll(p => !desired.Contains(p.Permission));
		foreach (var p in desired.Where(p => role.Permissions.All(x => x.Permission != p)))
			role.Permissions.Add(new RolePermission { RoleId = role.Id, Permission = p });

		if (changed)
		{
			// Los permisos viajan en el JWT: quien tenga el rol vuelve a iniciar sesión para tomar los nuevos.
			var now = clock.GetUtcNow();
			var sessions = await db.Set<UserSession>()
				.Where(s => s.RevokedAt == null && s.User.UserRoles.Any(ur => ur.RoleId == id))
				.ToListAsync(cancellationToken);
			foreach (var s in sessions)
			{
				s.RevokedAt = now;
				s.RevokedReason = "permisos del rol modificados";
			}
		}
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(AuditActions.RolModificado, nameof(Role), role.Id.ToString(), new { role.Name, request.Permissions }, cancellationToken);
		return (await ListAsync(cancellationToken)).First(r => r.Id == role.Id);
	}

	public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
	{
		var role = await db.Set<Role>().FirstOrDefaultAsync(r => r.Id == id, cancellationToken) ?? throw new NotFoundException("No se encontró el rol.");
		if (role.IsSystem)
			throw new QuorumException(ErrorCodes.Roles.RolDeFabrica, "Los roles de fábrica no se eliminan.");
		if (await db.Set<UserRole>().AnyAsync(ur => ur.RoleId == id, cancellationToken))
			throw new QuorumException(ErrorCodes.Roles.EnUso, "El rol tiene usuarios asignados: quitáselo antes de eliminarlo.");
		db.Set<Role>().Remove(role);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(AuditActions.RolEliminado, nameof(Role), id.ToString(), new { role.Name }, cancellationToken);
	}

	private async Task EnsureUniqueAsync(Guid? id, string name, CancellationToken cancellationToken)
	{
		var lower = name.Trim().ToLower();
		if (await db.Set<Role>().AnyAsync(r => r.Id != id && r.Name.ToLower() == lower, cancellationToken))
			throw new QuorumException(ErrorCodes.Roles.NombreDuplicado, "Ya existe un rol con ese nombre.");
	}

	private static List<string> Sorted(IEnumerable<string> permissions) =>
		permissions.Where(QuorumPermissions.Exists).OrderBy(p => QuorumPermissions.All.ToList().IndexOf(p)).ToList();
}
