namespace Quorum.Web.Components;

/// <summary>Width of a <see cref="QPageShell"/>.</summary>
public enum PageWidth
{
	/// <summary>The whole content area (lists, tables, dashboards, detail pages).</summary>
	Full,

	/// <summary>Up to 1080px, centered: detail with a single column of sections.</summary>
	Medium,

	/// <summary>Up to 720px, centered: simple forms (change password, a few fields).</summary>
	Narrow,
}
