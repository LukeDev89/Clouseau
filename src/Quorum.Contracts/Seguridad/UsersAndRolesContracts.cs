using Quorum.Contracts.Comun;
using Refit;

namespace Quorum.Contracts.Seguridad;

public sealed record UserListItemDto(
	Guid Id,
	string UserName,
	string DisplayName,
	string? Email,
	bool IsActive,
	bool IsLocked,
	DateTimeOffset? LastLoginAt,
	Guid? PersonId,
	string? PersonName,
	IReadOnlyList<string> Roles);

public sealed record UserDto(
	Guid Id,
	string UserName,
	string DisplayName,
	string? Email,
	bool IsActive,
	bool MustChangePassword,
	DateTimeOffset? LastLoginAt,
	DateTimeOffset? LockoutEnd,
	Guid? PersonId,
	string? PersonName,
	IReadOnlyList<Guid> RoleIds);

public sealed class UserQuery : PageQuery
{
	public bool? Active { get; set; }
	public Guid? RoleId { get; set; }
}

public sealed class SaveUserRequest
{
	public string UserName { get; set; } = string.Empty;
	public string DisplayName { get; set; } = string.Empty;
	public string? Email { get; set; }
	public bool IsActive { get; set; } = true;
	public Guid? PersonId { get; set; }
	public List<Guid> RoleIds { get; set; } = [];

	/// <summary>Solo al crear: contraseña inicial (el usuario la cambia en el primer ingreso). Vacía = se genera y se envía por correo.</summary>
	public string? InitialPassword { get; set; }
}

public sealed class ResetUserPasswordRequest
{
	/// <summary>Vacía = se genera una y se envía por correo al usuario.</summary>
	public string? NewPassword { get; set; }
}

public sealed record ResetUserPasswordResponse(string? GeneratedPassword, bool EmailQueued);

public sealed record RoleDto(Guid Id, string Name, string? Description, bool IsSystem, int UserCount, IReadOnlyList<string> Permissions);

public sealed class SaveRoleRequest
{
	public string Name { get; set; } = string.Empty;
	public string? Description { get; set; }
	public List<string> Permissions { get; set; } = [];
}

/// <summary>Grupo de permisos para armar la pantalla de roles.</summary>
public sealed record PermissionGroupDto(string Module, IReadOnlyList<string> Permissions);

/// <summary>Configuración > Usuarios (api/sistema/usuarios).</summary>
[QuorumApi]
public interface IUsuariosApi
{
	[Get("/api/sistema/usuarios")]
	Task<PagedResult<UserListItemDto>> ListAsync([Query] UserQuery query, CancellationToken cancellationToken = default);

	[Get("/api/sistema/usuarios/{id}")]
	Task<UserDto> GetAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/sistema/usuarios")]
	Task<UserDto> CreateAsync([Body] SaveUserRequest request, CancellationToken cancellationToken = default);

	[Put("/api/sistema/usuarios/{id}")]
	Task<UserDto> UpdateAsync(Guid id, [Body] SaveUserRequest request, CancellationToken cancellationToken = default);

	[Post("/api/sistema/usuarios/{id}/reset-password")]
	Task<ResetUserPasswordResponse> ResetPasswordAsync(Guid id, [Body] ResetUserPasswordRequest request, CancellationToken cancellationToken = default);

	[Post("/api/sistema/usuarios/{id}/unlock")]
	Task UnlockAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/sistema/usuarios/{id}/revoke-sessions")]
	Task RevokeSessionsAsync(Guid id, CancellationToken cancellationToken = default);

	[Get("/api/sistema/usuarios/lookup")]
	Task<IReadOnlyList<LookupItem>> LookupAsync([Query] string? search = null, CancellationToken cancellationToken = default);
}

/// <summary>Configuración > Roles (api/sistema/roles).</summary>
[QuorumApi]
public interface IRolesApi
{
	[Get("/api/sistema/roles")]
	Task<IReadOnlyList<RoleDto>> ListAsync(CancellationToken cancellationToken = default);

	[Get("/api/sistema/roles/permisos")]
	Task<IReadOnlyList<PermissionGroupDto>> PermissionsAsync(CancellationToken cancellationToken = default);

	[Post("/api/sistema/roles")]
	Task<RoleDto> CreateAsync([Body] SaveRoleRequest request, CancellationToken cancellationToken = default);

	[Put("/api/sistema/roles/{id}")]
	Task<RoleDto> UpdateAsync(Guid id, [Body] SaveRoleRequest request, CancellationToken cancellationToken = default);

	[Delete("/api/sistema/roles/{id}")]
	Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
