using Microsoft.AspNetCore.Authorization;
using Quorum.Contracts.Common;
using Quorum.Contracts.Boards;
using Quorum.Services.Common;
using Quorum.Services.Boards;

namespace Quorum.Api.Controllers.Boards;

/// <summary>
/// Settings &gt; Boards: board connections, test, remote projects, links, sync now and sync history (routes under /api/boards).
/// Configuring needs Boards.Configure (the teams the user leads) or Boards.ConfigureAll; reading connections, their history and syncing also
/// accept Boards.Sync. The services keep each user within the connections of their teams (IBoardAccess).
/// </summary>
[Route("api/boards")]
[Authorize]
public sealed class BoardsController(
	IBoardConnectionService connections, IProjectBoardLinkService links, IBoardSyncService sync, IBoardAccess access, ICurrentUser currentUser)
	: QuorumControllerBase
{
	[HttpGet("connections")]
	public async Task<ActionResult<IReadOnlyList<BoardConnectionDto>>> ListConnections(CancellationToken cancellationToken)
	{
		RequireAny(QuorumPermissions.Boards.Configure, QuorumPermissions.Boards.ConfigureAll, QuorumPermissions.Boards.Sync);
		return Ok(await connections.ListAsync(cancellationToken));
	}

	[HttpGet("connections/{id:guid}")]
	public async Task<ActionResult<BoardConnectionDto>> GetConnection(Guid id, CancellationToken cancellationToken)
	{
		RequireAny(QuorumPermissions.Boards.Configure, QuorumPermissions.Boards.ConfigureAll, QuorumPermissions.Boards.Sync);
		return Ok(await connections.GetAsync(id, cancellationToken));
	}

	[HttpPost("connections")]
	[HasPermission(QuorumPermissions.Boards.Configure, QuorumPermissions.Boards.ConfigureAll)]
	public async Task<ActionResult<BoardConnectionDto>> CreateConnection([FromBody] SaveBoardConnectionRequest request, CancellationToken cancellationToken) =>
		Ok(await connections.CreateAsync(request, cancellationToken));

	[HttpPut("connections/{id:guid}")]
	[HasPermission(QuorumPermissions.Boards.Configure, QuorumPermissions.Boards.ConfigureAll)]
	public async Task<ActionResult<BoardConnectionDto>> UpdateConnection(Guid id, [FromBody] SaveBoardConnectionRequest request, CancellationToken cancellationToken) =>
		Ok(await connections.UpdateAsync(id, request, cancellationToken));

	[HttpDelete("connections/{id:guid}")]
	[HasPermission(QuorumPermissions.Boards.Configure, QuorumPermissions.Boards.ConfigureAll)]
	public async Task<IActionResult> DeleteConnection(Guid id, CancellationToken cancellationToken)
	{
		await connections.DeleteAsync(id, cancellationToken);
		return NoContent();
	}

	[HttpPost("connections/test")]
	[HasPermission(QuorumPermissions.Boards.Configure, QuorumPermissions.Boards.ConfigureAll)]
	public async Task<ActionResult<BoardTestResultDto>> TestConnection([FromBody] TestBoardConnectionRequest request, CancellationToken cancellationToken) =>
		Ok(await connections.TestAsync(request, cancellationToken));

	[HttpPost("connections/{id:guid}/sync")]
	public async Task<ActionResult<SyncRunDto>> SyncNow(Guid id, CancellationToken cancellationToken)
	{
		RequireAny(QuorumPermissions.Boards.Configure, QuorumPermissions.Boards.ConfigureAll, QuorumPermissions.Boards.Sync);
		await access.EnsureVisibleAsync(id, cancellationToken);
		return Ok(await sync.SyncAsync(id, currentUser.UserName ?? CurrentUserId.ToString(), cancellationToken));
	}

	[HttpGet("connections/{id:guid}/runs")]
	public async Task<ActionResult<PagedResult<SyncRunDto>>> ListRuns(Guid id, [FromQuery] PageQuery query, CancellationToken cancellationToken)
	{
		RequireAny(QuorumPermissions.Boards.Configure, QuorumPermissions.Boards.ConfigureAll, QuorumPermissions.Boards.Sync);
		return Ok(await connections.RunsAsync(id, query, cancellationToken));
	}

	[HttpGet("connections/{id:guid}/remote-projects")]
	[HasPermission(QuorumPermissions.Boards.Configure, QuorumPermissions.Boards.ConfigureAll)]
	public async Task<ActionResult<IReadOnlyList<RemoteProjectDto>>> ListRemoteProjects(Guid id, CancellationToken cancellationToken) =>
		Ok(await connections.RemoteProjectsAsync(id, cancellationToken));

	[HttpGet("connections/{id:guid}/links")]
	[HasPermission(QuorumPermissions.Boards.Configure, QuorumPermissions.Boards.ConfigureAll)]
	public async Task<ActionResult<IReadOnlyList<ProjectBoardLinkDto>>> ListLinks(Guid id, CancellationToken cancellationToken) =>
		Ok(await links.ListAsync(id, cancellationToken));

	[HttpPost("connections/{id:guid}/links")]
	[HasPermission(QuorumPermissions.Boards.Configure, QuorumPermissions.Boards.ConfigureAll)]
	public async Task<ActionResult<ProjectBoardLinkDto>> CreateLink(Guid id, [FromBody] SaveProjectBoardLinkRequest request, CancellationToken cancellationToken) =>
		Ok(await links.CreateAsync(id, request, cancellationToken));

	[HttpPut("links/{linkId:guid}")]
	[HasPermission(QuorumPermissions.Boards.Configure, QuorumPermissions.Boards.ConfigureAll)]
	public async Task<ActionResult<ProjectBoardLinkDto>> UpdateLink(Guid linkId, [FromBody] SaveProjectBoardLinkRequest request, CancellationToken cancellationToken) =>
		Ok(await links.UpdateAsync(linkId, request, cancellationToken));

	[HttpDelete("links/{linkId:guid}")]
	[HasPermission(QuorumPermissions.Boards.Configure, QuorumPermissions.Boards.ConfigureAll)]
	public async Task<IActionResult> DeleteLink(Guid linkId, CancellationToken cancellationToken)
	{
		await links.DeleteAsync(linkId, cancellationToken);
		return NoContent();
	}

	private void RequireAny(params string[] permissions)
	{
		if (!permissions.Any(p => User.HasClaim(QuorumPermissions.ClaimType, p)))
			throw new ForbiddenException();
	}
}
