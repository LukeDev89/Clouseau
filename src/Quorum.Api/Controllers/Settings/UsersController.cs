using Quorum.Contracts.Common;
using Quorum.Services.Security;

namespace Quorum.Api.Controllers.Settings;

/// <summary>Settings > Users.</summary>
[Route("api/system/users")]
[HasPermission(QuorumPermissions.System.Users)]
public sealed class UsersController(IUserAdminService users) : QuorumControllerBase
{
	[HttpGet]
	public async Task<ActionResult<PagedResult<UserListItemDto>>> List([FromQuery] UserQuery query, CancellationToken cancellationToken) =>
		Ok(await users.ListAsync(query, cancellationToken));

	[HttpGet("lookup")]
	public async Task<ActionResult<IReadOnlyList<LookupItem>>> Lookup([FromQuery] string? search, CancellationToken cancellationToken) =>
		Ok(await users.LookupAsync(search, cancellationToken));

	[HttpGet("{id:guid}")]
	public async Task<ActionResult<UserDto>> Get(Guid id, CancellationToken cancellationToken) => Ok(await users.GetAsync(id, cancellationToken));

	[HttpPost]
	public async Task<ActionResult<CreateUserResponse>> Create([FromBody] SaveUserRequest request, CancellationToken cancellationToken)
	{
		var created = await users.CreateAsync(request, cancellationToken);
		return CreatedAtAction(nameof(Get), new { id = created.User.Id }, created);
	}

	[HttpPut("{id:guid}")]
	public async Task<ActionResult<UserDto>> Update(Guid id, [FromBody] SaveUserRequest request, CancellationToken cancellationToken) =>
		Ok(await users.UpdateAsync(id, request, cancellationToken));

	[HttpPost("{id:guid}/reset-password")]
	public async Task<ActionResult<ResetUserPasswordResponse>> ResetPassword(Guid id, [FromBody] ResetUserPasswordRequest request, CancellationToken cancellationToken) =>
		Ok(await users.ResetPasswordAsync(id, request, cancellationToken));

	[HttpPost("{id:guid}/unlock")]
	public async Task<IActionResult> Unlock(Guid id, CancellationToken cancellationToken)
	{
		await users.UnlockAsync(id, cancellationToken);
		return NoContent();
	}

	[HttpPost("{id:guid}/revoke-sessions")]
	public async Task<IActionResult> RevokeSessions(Guid id, CancellationToken cancellationToken)
	{
		await users.RevokeSessionsAsync(id, cancellationToken);
		return NoContent();
	}
}
