using System.Globalization;
using Microsoft.Extensions.Localization;
using MudBlazor;
using Quorum.Contracts.Inventario;

namespace Quorum.Web.Pages.Inventario.Componentes;

/// <summary>Texts, tones and icons of the inventory.</summary>
public static class InventoryTexts
{
	public static string Kind(IStringLocalizer l, AssetKind kind) => l["Kind" + kind];

	public static string State(IStringLocalizer l, AssetState state) => l["State" + state];

	public static string Period(IStringLocalizer l, SubscriptionBillingPeriod period) => l["Period" + period];

	public static string Event(IStringLocalizer l, AssetEventType type) => l["Event" + type];

	public static string Tone(AssetState state) => state switch
	{
		AssetState.Available => "success",
		AssetState.Assigned => "info",
		AssetState.Repair => "warning",
		AssetState.Lost => "error",
		_ => "default",
	};

	public static string Icon(AssetKind kind) => kind switch
	{
		AssetKind.Laptop => Icons.Material.Outlined.Laptop,
		AssetKind.Monitor => Icons.Material.Outlined.Monitor,
		AssetKind.Phone => Icons.Material.Outlined.Smartphone,
		AssetKind.Peripheral => Icons.Material.Outlined.Keyboard,
		_ => Icons.Material.Outlined.Devices,
	};

	public static string Money(decimal? amount, string currency) =>
		amount is { } a ? currency + " " + a.ToString("N2", CultureInfo.CurrentCulture) : "-";

	public static string Date(DateOnly? date) => date?.ToString("d", CultureInfo.CurrentCulture) ?? "-";

	public static string Model(string? brand, string? model)
	{
		var text = string.Join(" ", new[] { brand, model }.Where(s => !string.IsNullOrWhiteSpace(s)));
		return text.Length == 0 ? "-" : text;
	}
}
