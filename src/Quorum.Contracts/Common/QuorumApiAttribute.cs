namespace Quorum.Contracts.Common;

/// <summary>
/// Marks a Quorum Refit interface. The web registers by reflection all interfaces of this assembly that have it
/// (Quorum.Web/Program.cs): a new module only adds its interface with the attribute, without touching any central list.
/// </summary>
[AttributeUsage(AttributeTargets.Interface, Inherited = false)]
public sealed class QuorumApiAttribute : Attribute;

/// <summary>Quorum Refit interfaces (those that have <see cref="QuorumApiAttribute"/>).</summary>
public static class QuorumApis
{
	public static IReadOnlyList<Type> All { get; } = typeof(QuorumApis).Assembly.GetTypes()
		.Where(t => t.IsInterface && t.IsDefined(typeof(QuorumApiAttribute), inherit: false))
		.OrderBy(t => t.FullName, StringComparer.Ordinal)
		.ToArray();
}
