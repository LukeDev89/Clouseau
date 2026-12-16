namespace Quorum.Model.Common;

/// <summary>
/// User del request actual (lo implementa la API with los claims del JWT). En los workers no hay user: <see cref="UserId"/> es null.
/// </summary>
public interface ICurrentUser
{
	Guid? UserId { get; }
	string? UserName { get; }

	/// <summary>Person asociada al user (null si el user no has person, por ejemplo el administrator initial).</summary>
	Guid? PersonId { get; }

	/// <summary>Sesión (UserSession) del request, si vino with JWT.</summary>
	Guid? SessionId { get; }

	/// <summary>IP de source del request (para la auditoría).</summary>
	string? IpAddress { get; }

	bool IsAuthenticated { get; }

	/// <summary>Has el role de fábrica Administrator (ve todo).</summary>
	bool IsAdministrator { get; }

	IReadOnlyCollection<string> Permissions { get; }
	bool HasPermission(string permission);
}

/// <summary>Sin user (workers, seed, tools).</summary>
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
