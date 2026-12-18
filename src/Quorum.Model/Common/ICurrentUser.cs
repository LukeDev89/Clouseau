namespace Quorum.Model.Common;

/// <summary>
/// User of the current request (implemented by the API from the JWT claims). Workers have no user: <see cref="UserId"/> is null.
/// </summary>
public interface ICurrentUser
{
	Guid? UserId { get; }
	string? UserName { get; }

	/// <summary>Person linked to the user (null if the user has no person, for example the initial administrator).</summary>
	Guid? PersonId { get; }

	/// <summary>Session (UserSession) of the request, if it came with a JWT.</summary>
	Guid? SessionId { get; }

	/// <summary>Source IP of the request (for auditing).</summary>
	string? IpAddress { get; }

	bool IsAuthenticated { get; }

	/// <summary>Has the built-in Administrator role (sees everything).</summary>
	bool IsAdministrator { get; }

	IReadOnlyCollection<string> Permissions { get; }
	bool HasPermission(string permission);
}

/// <summary>No user (workers, seed, tools).</summary>
public sealed class SystemUser : ICurrentUser
{
	public static readonly SystemUser Instance = new();
	public Guid? UserId => null;
	public string? UserName => null;
	public Guid? PersonId => null;
	public Guid? SessionId => null;
	public string? IpAddress => null;
	public bool IsAuthenticated => false;
	public bool IsAdministrator => false;
	public IReadOnlyCollection<string> Permissions => [];
	public bool HasPermission(string permission) => false;
}
