using Quorum.Contracts.Common;
using Refit;

namespace Quorum.Contracts.Security;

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

	/// <summary>Only al create: contraseña initial (el user la changes en el first hire). Vacía = se genera y se envía por mail.</summary>
	public string? InitialPassword { get; set; }
}

public sealed class ResetUserPasswordRequest
{
	/// <summary>Vacía = se genera una y se envía por mail al user.</summary>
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

/// <summary>Group de permissions para armar la screen de roles.</summary>
public sealed record PermissionGroupDto(string Module, IReadOnlyList<string> Permissions);

/// <summary>Configuración > Users (api/system/users).</summary>
[QuorumApi]
public interface IUsersApi
{
	[Get("/api/system/users")]
	Task<PagedResult<UserListItemDto>> ListAsync([Query] UserQuery query, CancellationToken cancellationToken = default);

	[Get("/api/system/users/{id}")]
	Task<UserDto> GetAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/system/users")]
	Task<UserDto> CreateAsync([Body] SaveUserRequest request, CancellationToken cancellationToken = default);

	[Put("/api/system/users/{id}")]
	Task<UserDto> UpdateAsync(Guid id, [Body] SaveUserRequest request, CancellationToken cancellationToken = default);

	[Post("/api/system/users/{id}/reset-password")]
	Task<ResetUserPasswordResponse> ResetPasswordAsync(Guid id, [Body] ResetUserPasswordRequest request, CancellationToken cancellationToken = default);

	[Post("/api/system/users/{id}/unlock")]
	Task UnlockAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/system/users/{id}/revoke-sessions")]
	Task RevokeSessionsAsync(Guid id, CancellationToken cancellationToken = default);

	[Get("/api/system/users/lookup")]
	Task<IReadOnlyList<LookupItem>> LookupAsync([Query] string? search = null, CancellationToken cancellationToken = default);
}

/// <summary>Configuración > Roles (api/system/roles).</summary>
[QuorumApi]
public interface IRolesApi
{
	[Get("/api/system/roles")]
	Task<IReadOnlyList<RoleDto>> ListAsync(CancellationToken cancellationToken = default);

	[Get("/api/system/roles/permissions")]
	Task<IReadOnlyList<PermissionGroupDto>> PermissionsAsync(CancellationToken cancellationToken = default);

	[Post("/api/system/roles")]
	Task<RoleDto> CreateAsync([Body] SaveRoleRequest request, CancellationToken cancellationToken = default);

	[Put("/api/system/roles/{id}")]
	Task<RoleDto> UpdateAsync(Guid id, [Body] SaveRoleRequest request, CancellationToken cancellationToken = default);

	[Delete("/api/system/roles/{id}")]
	Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
