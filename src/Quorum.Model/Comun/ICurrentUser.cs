namespace Quorum.Model.Comun;

/// <summary>
/// Usuario del pedido actual (lo implementa la API con los claims del JWT). En los workers no hay usuario: <see cref="UserId"/> es null.
/// </summary>
public interface ICurrentUser
{
	Guid? UserId { get; }
	string? UserName { get; }

	/// <summary>Persona asociada al usuario (null si el usuario no tiene persona, por ejemplo el administrador inicial).</summary>
	Guid? PersonId { get; }

	/// <summary>Sesión (UserSession) del pedido, si vino con JWT.</summary>
	Guid? SessionId { get; }

	/// <summary>IP de origen del pedido (para la auditoría).</summary>
	string? IpAddress { get; }

	bool IsAuthenticated { get; }

	/// <summary>Tiene el rol de fábrica Administrador (ve todo).</summary>
	bool IsAdministrator { get; }

	IReadOnlyCollection<string> Permissions { get; }
	bool HasPermission(string permission);
}

/// <summary>Sin usuario (workers, semilla, herramientas).</summary>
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
