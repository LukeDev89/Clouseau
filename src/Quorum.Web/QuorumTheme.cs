using MudBlazor;

namespace Quorum.Web;

/// <summary>MudBlazor theme with the tokens from docs/DISENO-UI.md (the same values live as --q-* variables in wwwroot/css/quorum.css).</summary>
public static class QuorumTheme
{
	private static readonly string[] Font = ["Inter", "Segoe UI", "Roboto", "Helvetica", "Arial", "sans-serif"];

	public static readonly MudTheme Theme = new()
	{
		PaletteLight = new PaletteLight
		{
			Primary = "#2563eb",
			PrimaryLighten = "#60a5fa",
			PrimaryDarken = "#1d4ed8",
			PrimaryContrastText = "#FFFFFF",
			Secondary = "#6b7280",
			Success = "#10B981",
			Warning = "#F59E0B",
			Error = "#EF4444",
			Info = "#0288d1",
			Background = "#F7FAFC",
			BackgroundGray = "#f8f9fa",
			Surface = "#FFFFFF",
			AppbarBackground = "#FFFFFF",
			AppbarText = "#1f2937",
			DrawerBackground = "#F8F9FA",
			DrawerText = "#0D141C",
			DrawerIcon = "#0D141C",
			TextPrimary = "#1f2937",
			TextSecondary = "#6b7280",
			TextDisabled = "#94a3b8",
			ActionDefault = "#6b7280",
			Divider = "#e5e8f0",
			LinesDefault = "#e5e8f0",
			LinesInputs = "#E5E7EB",
			TableLines = "#D0DBE7",
			TableHover = "#eff6ff",
		},
		PaletteDark = new PaletteDark
		{
			Primary = "#60a5fa",
			Background = "#0f1419",
			Surface = "#1a1f2e",
			TextPrimary = "#f7fafc",
			TextSecondary = "#cbd5e0",
		},
		LayoutProperties = new LayoutProperties
		{
			DefaultBorderRadius = "8px",
			AppbarHeight = "85px",
			DrawerWidthLeft = "230px",
			DrawerWidthRight = "750px",
		},
		Typography = new Typography
		{
			// One family for every variant: MudBlazor gives each variant its own family (Roboto) unless it is set here.
			Default = new DefaultTypography { FontFamily = Font, FontSize = "1rem", LineHeight = "1.5", LetterSpacing = "0" },
			H1 = new H1Typography { FontFamily = Font, FontSize = "2.5rem", FontWeight = "700", LineHeight = "1.2", LetterSpacing = "-0.02em" },
			H2 = new H2Typography { FontFamily = Font, FontSize = "2rem", FontWeight = "700", LineHeight = "1.25", LetterSpacing = "-0.01em" },
			H3 = new H3Typography { FontFamily = Font, FontSize = "1.75rem", FontWeight = "700", LineHeight = "1.25", LetterSpacing = "0" },
			H4 = new H4Typography { FontFamily = Font, FontSize = "1.5rem", FontWeight = "700", LineHeight = "1.3", LetterSpacing = "0" },
			H5 = new H5Typography { FontFamily = Font, FontSize = "1.25rem", FontWeight = "600", LineHeight = "1.35", LetterSpacing = "0" },
			H6 = new H6Typography { FontFamily = Font, FontSize = "1rem", FontWeight = "600", LineHeight = "1.4", LetterSpacing = "0" },
			Subtitle1 = new Subtitle1Typography { FontFamily = Font, FontSize = "1rem", FontWeight = "600", LineHeight = "1.4", LetterSpacing = "0" },
			Subtitle2 = new Subtitle2Typography { FontFamily = Font, FontSize = ".875rem", FontWeight = "600", LineHeight = "1.4", LetterSpacing = "0" },
			Body1 = new Body1Typography { FontFamily = Font, FontSize = "1rem", FontWeight = "400", LineHeight = "1.5", LetterSpacing = "0" },
			Body2 = new Body2Typography { FontFamily = Font, FontSize = ".875rem", FontWeight = "400", LineHeight = "1.5", LetterSpacing = "0" },
			Button = new ButtonTypography { FontFamily = Font, FontSize = ".875rem", FontWeight = "500", LineHeight = "1.75", LetterSpacing = "0", TextTransform = "none" },
			Caption = new CaptionTypography { FontFamily = Font, FontSize = ".75rem", FontWeight = "400", LineHeight = "1.4", LetterSpacing = "0" },
			Overline = new OverlineTypography { FontFamily = Font, FontSize = ".75rem", FontWeight = "600", LineHeight = "1.4", LetterSpacing = ".5px", TextTransform = "uppercase" },
		},
	};
}
