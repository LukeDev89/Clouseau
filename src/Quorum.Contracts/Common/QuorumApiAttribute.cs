namespace Quorum.Contracts.Common;

/// <summary>
/// Marca una interfaz Refit de Quorum. La web registra por reflexión all las interfaces de this ensamblado que la tengan
/// (Quorum.Web/Program.cs): un módulo new only agrega su interfaz with el atributo, sin tocar ninguna list central.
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
