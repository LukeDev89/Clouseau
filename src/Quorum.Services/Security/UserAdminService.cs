using FluentValidation;
using Microsoft.Extensions.Options;
using Quorum.Contracts.Common;
using Quorum.Contracts.Errors;
using Quorum.Contracts.Security;
using Quorum.Model.People;
using Quorum.Model.Security;
using Quorum.Services.Settings;
using Quorum.Services.Common;

namespace Quorum.Services.Security;

/// <summary>Configuration > Users and roles: user management.</summary>
public interface IUserAdminService
{
	Task<PagedResult<UserListItemDto>> ListAsync(UserQuery query, CancellationToken cancellationToken = default);
	Task<UserDto> GetAsync(Guid id, CancellationToken cancellationToken = default);
	Task<CreateUserResponse> CreateAsync(SaveUserRequest request, CancellationToken cancellationToken = default);
	Task<UserDto> UpdateAsync(Guid id, SaveUserRequest request, CancellationToken cancellationToken = default);
	Task<ResetUserPasswordResponse> ResetPasswordAsync(Guid id, ResetUserPasswordRequest request, CancellationToken cancellationToken = default);
	Task UnlockAsync(Guid id, CancellationToken cancellationToken = default);
	Task RevokeSessionsAsync(Guid id, CancellationToken cancellationToken = default);
	Task<IReadOnlyList<LookupItem>> LookupAsync(string? search, CancellationToken cancellationToken = default);
}

public sealed class SaveUserRequestValidator : AbstractValidator<SaveUserRequest>
{
	public SaveUserRequestValidator()
	{
		RuleFor(x => x.UserName).NotEmpty().MaximumLength(100).Matches("^[A-Za-z0-9._@-]+$")
			.WithError(ErrorCodes.Input.InvalidUserName);
		RuleFor(x => x.DisplayName).NotEmpty().MaximumLength(200);
		RuleFor(x => x.Email).EmailAddress().MaximumLength(200).When(x => !string.IsNullOrWhiteSpace(x.Email));
	}
}

public sealed class UserAdminService(
	QuorumDbContext db,
	ICurrentUser currentUser,
	IAuditLogger audit,
	IMailQueue mail,
	IQuorumMailTransport mailTransport,
	TimeProvider clock,
	IOptions<SecurityOptions> options) : IUserAdminService
{
	private readonly SecurityOptions _options = options.Value;

	public async Task<PagedResult<UserListItemDto>> ListAsync(UserQuery query, CancellationToken cancellationToken = default)
	{
		var now = clock.GetUtcNow();
		var users = db.Set<User>().AsNoTracking();
		if (PagingExtensions.LikePattern(query.Search) is { } like)
			users = users.Where(u => EF.Functions.ILike(u.UserName, like) || EF.Functions.ILike(u.DisplayName, like) || (u.Email != null && EF.Functions.ILike(u.Email, like)));
		if (query.Active is { } active)
			users = users.Where(u => u.IsActive == active);
		if (query.RoleId is { } roleId)
			users = users.Where(u => u.UserRoles.Any(r => r.RoleId == roleId));

		users = (query.Sort ?? string.Empty).ToLowerInvariant() switch
		{
			"displayname" => query.Desc ? users.OrderByDescending(u => u.DisplayName) : users.OrderBy(u => u.DisplayName),
			"lastloginat" => query.Desc ? users.OrderByDescending(u => u.LastLoginAt) : users.OrderBy(u => u.LastLoginAt),
			"isactive" => query.Desc ? users.OrderByDescending(u => u.IsActive) : users.OrderBy(u => u.IsActive),
			_ => query.Desc ? users.OrderByDescending(u => u.UserName) : users.OrderBy(u => u.UserName),
		};

		var page = await users
			.Select(u => new UserListItemDto(
				u.Id, u.UserName, u.DisplayName, u.Email, u.IsActive, u.LockoutEnd != null && u.LockoutEnd > now, u.LastLoginAt,
				u.PersonId, u.Person != null ? u.Person.FirstName + " " + u.Person.LastName : null,
				u.UserRoles.OrderBy(r => r.Role.Name).Select(r => r.Role.Name).ToList()))
			.ToPagedResultAsync(query, cancellationToken);
		return page;
	}

	public async Task<UserDto> GetAsync(Guid id, CancellationToken cancellationToken = default)
	{
		var user = await db.Set<User>().AsNoTracking()
			.Where(u => u.Id == id)
			.Select(u => new UserDto(u.Id, u.UserName, u.DisplayName, u.Email, u.IsActive, u.MustChangePassword, u.LastLoginAt, u.LockoutEnd,
				u.PersonId, u.Person != null ? u.Person.FirstName + " " + u.Person.LastName : null, u.UserRoles.Select(r => r.RoleId).ToList()))
			.FirstOrDefaultAsync(cancellationToken);
		return user ?? throw new NotFoundException();
	}

	public async Task<CreateUserResponse> CreateAsync(SaveUserRequest request, CancellationToken cancellationToken = default)
	{
		await EnsureUniqueAsync(null, request, cancellationToken);
		var roles = await ValidRolesAsync(request.RoleIds, cancellationToken);
		var generated = string.IsNullOrWhiteSpace(request.InitialPassword);
		var password = generated ? PasswordPolicy.Generate() : request.InitialPassword!;
		PasswordPolicy.Ensure(password, _options.PasswordMinLength);

		var user = new User
		{
			UserName = request.UserName.Trim(),
			DisplayName = request.DisplayName.Trim(),
			Email = NullIfBlank(request.Email),
			IsActive = request.IsActive,
			PersonId = request.PersonId,
			PasswordHash = PasswordHasher.Hash(password),
			MustChangePassword = true,
		};
		foreach (var role in roles)
			user.UserRoles.Add(new UserRole { RoleId = role.Id });
		db.Set<User>().Add(user);
		await db.SaveChangesAsync(cancellationToken);

		var queued = await SendPasswordAsync(user, password, "Quorum: tu usuario", "users.welcome", cancellationToken);
		await audit.LogAsync(AuditActions.UserCreated, nameof(User), user.Id.ToString(), new { user.UserName, roles = roles.Select(r => r.Name) }, cancellationToken);
		// The generated password is shown only once to the administrator if it could not be sent by e-mail.
		return new CreateUserResponse(await GetAsync(user.Id, cancellationToken), generated && !queued ? password : null, queued);
	}

	public async Task<UserDto> UpdateAsync(Guid id, SaveUserRequest request, CancellationToken cancellationToken = default)
	{
		var user = await db.Set<User>().Include(u => u.UserRoles).ThenInclude(r => r.Role).FirstOrDefaultAsync(u => u.Id == id, cancellationToken)
			?? throw new NotFoundException();
		await EnsureUniqueAsync(id, request, cancellationToken);
		var roles = await ValidRolesAsync(request.RoleIds, cancellationToken);

		if (id == currentUser.UserId && !request.IsActive)
			throw new QuorumException(ErrorCodes.Users.CannotDeactivateSelf);
		var wasAdmin = user.UserRoles.Any(r => r.Role.Name == QuorumPermissions.Roles.Administrator) && user.IsActive;
		var willBeAdmin = roles.Any(r => r.Name == QuorumPermissions.Roles.Administrator) && request.IsActive;
		if (wasAdmin && !willBeAdmin && !await OtherActiveAdministratorExistsAsync(id, cancellationToken))
			throw new QuorumException(ErrorCodes.Users.LastAdministrator);

		var rolesChanged = !user.UserRoles.Select(r => r.RoleId).ToHashSet().SetEquals(roles.Select(r => r.Id));
		user.UserName = request.UserName.Trim();
		user.DisplayName = request.DisplayName.Trim();
		user.Email = NullIfBlank(request.Email);
		user.PersonId = request.PersonId;
		var deactivated = user.IsActive && !request.IsActive;
		user.IsActive = request.IsActive;

		user.UserRoles.RemoveAll(r => !roles.Any(x => x.Id == r.RoleId));
		foreach (var role in roles.Where(r => user.UserRoles.All(x => x.RoleId != r.Id)))
			user.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = role.Id });

		// With the user inactive or with other permissions, open sessions are closed: the next request goes back to the login.
		if (deactivated || rolesChanged)
			await RevokeAllAsync(user.Id, deactivated ? "usuario desactivado" : "roles modificados", cancellationToken);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(AuditActions.UserUpdated, nameof(User), user.Id.ToString(), new { user.UserName, user.IsActive, roles = roles.Select(r => r.Name) }, cancellationToken);
		return await GetAsync(user.Id, cancellationToken);
	}

	public async Task<ResetUserPasswordResponse> ResetPasswordAsync(Guid id, ResetUserPasswordRequest request, CancellationToken cancellationToken = default)
	{
		var user = await db.Set<User>().FirstOrDefaultAsync(u => u.Id == id, cancellationToken) ?? throw new NotFoundException();
		var generated = string.IsNullOrWhiteSpace(request.NewPassword);
		var password = generated ? PasswordPolicy.Generate() : request.NewPassword!;
		PasswordPolicy.Ensure(password, _options.PasswordMinLength);
		user.PasswordHash = PasswordHasher.Hash(password);
		user.MustChangePassword = true;
		user.LockoutEnd = null;
		user.FailedLoginAttempts = 0;
		await RevokeAllAsync(user.Id, "contraseña blanqueada", cancellationToken);
		await db.SaveChangesAsync(cancellationToken);

		var queued = generated && await SendPasswordAsync(user, password, "Quorum: contraseña nueva", "users.reset", cancellationToken);
		await audit.LogAsync(AuditActions.PasswordReset, nameof(User), user.Id.ToString(), null, cancellationToken);
		// The generated password is shown only once to the administrator if it could not be sent by e-mail.
		return new ResetUserPasswordResponse(generated && !queued ? password : null, queued);
	}

	public async Task UnlockAsync(Guid id, CancellationToken cancellationToken = default)
	{
		var user = await db.Set<User>().FirstOrDefaultAsync(u => u.Id == id, cancellationToken) ?? throw new NotFoundException();
		user.LockoutEnd = null;
		user.FailedLoginAttempts = 0;
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(AuditActions.UserUnlocked, nameof(User), user.Id.ToString(), null, cancellationToken);
	}

	public async Task RevokeSessionsAsync(Guid id, CancellationToken cancellationToken = default)
	{
		if (!await db.Set<User>().AnyAsync(u => u.Id == id, cancellationToken))
			throw new NotFoundException();
		await RevokeAllAsync(id, "cerradas por un administrador", cancellationToken);
		await db.SaveChangesAsync(cancellationToken);
		await audit.LogAsync(AuditActions.SessionsRevoked, nameof(User), id.ToString(), null, cancellationToken);
	}

	public async Task<IReadOnlyList<LookupItem>> LookupAsync(string? search, CancellationToken cancellationToken = default)
	{
		var users = db.Set<User>().AsNoTracking().Where(u => u.IsActive);
		if (PagingExtensions.LikePattern(search) is { } like)
			users = users.Where(u => EF.Functions.ILike(u.UserName, like) || EF.Functions.ILike(u.DisplayName, like));
		return await users.OrderBy(u => u.DisplayName).Take(20).Select(u => new LookupItem(u.Id, u.DisplayName, u.UserName)).ToListAsync(cancellationToken);
	}

	/// <summary>Queues the mail with the password if the user has an e-mail and there is a mail server; false = it has to be shown.</summary>
	private async Task<bool> SendPasswordAsync(User user, string password, string subject, string category, CancellationToken cancellationToken)
	{
		if (user.Email is null || !await mailTransport.IsConfiguredAsync(cancellationToken))
			return false;
		await mail.EnqueueAsync(user.Email, subject, MailTemplates.Welcome(user.DisplayName, user.UserName, password, _options.PublicBaseUrl), category, cancellationToken: cancellationToken);
		return true;
	}

	private async Task EnsureUniqueAsync(Guid? id, SaveUserRequest request, CancellationToken cancellationToken)
	{
		var name = request.UserName.Trim().ToLower();
		if (await db.Set<User>().AnyAsync(u => u.Id != id && u.UserName.ToLower() == name, cancellationToken))
			throw new QuorumException(ErrorCodes.Users.DuplicateName);
		if (request.PersonId is { } personId)
		{
			if (!await db.Set<Person>().AnyAsync(p => p.Id == personId, cancellationToken))
				throw new ValidationRuleException();
			if (await db.Set<User>().AnyAsync(u => u.Id != id && u.PersonId == personId, cancellationToken))
				throw new QuorumException(ErrorCodes.Users.PersonAlreadyLinked);
		}
	}

	private async Task<List<Role>> ValidRolesAsync(IEnumerable<Guid> roleIds, CancellationToken cancellationToken)
	{
		var ids = roleIds.Distinct().ToList();
		var roles = await db.Set<Role>().Where(r => ids.Contains(r.Id)).ToListAsync(cancellationToken);
		if (roles.Count != ids.Count)
			throw new ValidationRuleException();
		return roles;
	}

	private Task<bool> OtherActiveAdministratorExistsAsync(Guid exceptUserId, CancellationToken cancellationToken) =>
		db.Set<User>().AnyAsync(u => u.Id != exceptUserId && u.IsActive && u.UserRoles.Any(r => r.Role.Name == QuorumPermissions.Roles.Administrator), cancellationToken);

	private async Task RevokeAllAsync(Guid userId, string reason, CancellationToken cancellationToken)
	{
		var now = clock.GetUtcNow();
		foreach (var s in await db.Set<UserSession>().Where(s => s.UserId == userId && s.RevokedAt == null).ToListAsync(cancellationToken))
		{
			s.RevokedAt = now;
			s.RevokedReason = reason;
		}
	}

	private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
