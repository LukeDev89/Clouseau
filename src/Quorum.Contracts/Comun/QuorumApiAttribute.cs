namespace Quorum.Contracts.Comun;

/// <summary>
/// Marca una interfaz Refit de Quorum. La web registra por reflexión todas las interfaces de este ensamblado que la tengan
/// (Quorum.Web/Program.cs): un módulo nuevo solo agrega su interfaz con el atributo, sin tocar ninguna lista central.
/// </summary>
[AttributeUsage(AttributeTargets.Interface, Inherited = false)]
public sealed class QuorumApiAttribute : Attribute;

/// <summary>Interfaces Refit de Quorum (las que tienen <see cref="QuorumApiAttribute"/>).</summary>
public static class QuorumApis
{
	public static IReadOnlyList<Type> All { get; } = typeof(QuorumApis).Assembly.GetTypes()
		.Where(t => t.IsInterface && t.IsDefined(typeof(QuorumApiAttribute), inherit: false))
		.OrderBy(t => t.FullName, StringComparer.Ordinal)
		.ToArray();
}
