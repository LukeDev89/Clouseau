using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using Quorum.Contracts.Reportes;

namespace Quorum.Services.Reportes;

/// <summary>PDF of the client service sheet (QuestPDF, A4) with the company logo. Texts in Spanish: it goes to the client.</summary>
public static class ServiceReportPdf
{
	private const string Primary = "#2563eb";
	private const string Muted = "#6b7280";
	private const string Border = "#D0DBE7";
	private const string HeaderFill = "#F8F9FA";

	static ServiceReportPdf()
	{
		QuestPDF.Settings.License = LicenseType.Community;
	}

	public static byte[] Render(ServiceReportDto r, byte[]? logo, DateTimeOffset generatedAt)
	{
		var es = CultureInfo.GetCultureInfo("es-AR");
		string N(decimal? value) => value is { } v ? v.ToString("N2", es) : "-";
		string P(decimal? value) => value is { } v ? v.ToString("N1", es) + " %" : "-";

		return Document.Create(container => container.Page(page =>
		{
			page.Size(PageSizes.A4);
			page.Margin(36);
			page.DefaultTextStyle(t => t.FontSize(10).FontColor("#1f2937"));

			page.Header().Row(row =>
			{
				row.RelativeItem().Column(col =>
				{
					col.Item().Text("Planilla de servicio").FontSize(18).Bold().FontColor(Primary);
					col.Item().Text($"{r.ClientName} · {r.ContractName}{(r.ContractCode is null ? string.Empty : $" ({r.ContractCode})")}").FontSize(11).SemiBold();
					col.Item().Text(es.TextInfo.ToTitleCase(r.Month.ToString("MMMM yyyy", es))).FontColor(Muted);
				});
				if (logo is { Length: > 0 })
				{
					try
					{
						var image = Image.FromBinaryData(logo);
						row.ConstantItem(120).AlignRight().AlignMiddle().MaxHeight(50).Image(image).FitArea();
					}
					catch (ArgumentException)
					{
						// Unsupported image format (SVG...): the sheet goes without logo.
					}
				}
				else
				{
					row.ConstantItem(160).AlignRight().AlignMiddle().Text(r.CompanyName).FontSize(12).SemiBold();
				}
			});

			page.Content().PaddingVertical(14).Column(col =>
			{
				col.Spacing(14);
				col.Item().Row(row =>
				{
					row.Spacing(8);
					Kpi(row.RelativeItem(), "Horas contratadas", N(r.ContractedHours));
					Kpi(row.RelativeItem(), "Horas imputadas", N(r.Hours));
					Kpi(row.RelativeItem(), "Consumido", P(r.ConsumedPercent));
					Kpi(row.RelativeItem(), "Proyección del mes", $"{N(r.ProjectedHours)} ({P(r.ProjectedPercent)})");
				});
				col.Item().Text($"Días hábiles: {r.BusinessDaysElapsed:0} de {r.BusinessDays:0} · Horas restantes: {N(r.RemainingHours)}").FontColor(Muted);

				Section(col, "Avance semanal");
				col.Item().Table(table =>
				{
					table.ColumnsDefinition(c =>
					{
						c.RelativeColumn(2);
						c.RelativeColumn();
						c.RelativeColumn();
						c.RelativeColumn();
						c.RelativeColumn();
					});
					Header(table, "Semana", "Horas", "Acumulado", "Acumulado %", "Ritmo esperado");
					foreach (var w in r.Weeks)
					{
						Cell(table, $"{w.From:dd/MM} al {w.To:dd/MM}");
						Cell(table, N(w.Hours), true);
						Cell(table, N(w.CumulativeHours), true);
						Cell(table, P(w.CumulativePercent), true);
						Cell(table, N(w.ExpectedCumulativeHours), true);
					}
				});

				col.Item().Row(row =>
				{
					row.Spacing(16);
					row.RelativeItem().Column(c =>
					{
						Section(c, "Horas por rol");
						c.Item().Table(table =>
						{
							table.ColumnsDefinition(d =>
							{
								d.RelativeColumn(2);
								d.RelativeColumn();
								d.RelativeColumn();
							});
							Header(table, "Rol", "Horas", "%");
							foreach (var role in r.Roles)
							{
								Cell(table, role.Role);
								Cell(table, N(role.Hours), true);
								Cell(table, P(role.SharePercent), true);
							}
						});
					});
					row.RelativeItem().Column(c =>
					{
						Section(c, "Horas por proyecto");
						c.Item().Table(table =>
						{
							table.ColumnsDefinition(d =>
							{
								d.RelativeColumn(3);
								d.RelativeColumn();
							});
							Header(table, "Proyecto", "Horas");
							foreach (var p in r.Projects)
							{
								Cell(table, $"{p.Code} · {p.Name}");
								Cell(table, N(p.Hours), true);
							}
						});
					});
				});

				Section(col, "Horas por persona");
				col.Item().Table(table =>
				{
					table.ColumnsDefinition(d =>
					{
						d.RelativeColumn(2);
						d.RelativeColumn(2);
						d.RelativeColumn();
					});
					Header(table, "Persona", "Rol", "Horas");
					foreach (var p in r.People)
					{
						Cell(table, p.Person);
						Cell(table, p.Role);
						Cell(table, N(p.Hours), true);
					}
				});
			});

			page.Footer().Row(row =>
			{
				row.RelativeItem().Text($"{r.CompanyName} · Generado el {generatedAt.ToString("dd/MM/yyyy HH:mm", es)} UTC").FontSize(8).FontColor(Muted);
				row.ConstantItem(80).AlignRight().Text(t =>
				{
					t.DefaultTextStyle(s => s.FontSize(8).FontColor(Muted));
					t.CurrentPageNumber();
					t.Span(" / ");
					t.TotalPages();
				});
			});
		})).GeneratePdf();
	}

	private static void Kpi(IContainer container, string title, string value) =>
		container.Background("#eeeeee").Padding(10).Column(c =>
		{
			c.Item().Text(title).FontSize(8).SemiBold().FontColor(Muted);
			c.Item().Text(value).FontSize(13).Bold();
		});

	private static void Section(ColumnDescriptor col, string title) => col.Item().PaddingTop(4).Text(title).FontSize(12).SemiBold();

	private static void Header(TableDescriptor table, params string[] titles) => table.Header(h =>
	{
		foreach (var title in titles)
			h.Cell().Background(HeaderFill).BorderBottom(1.5f).BorderColor(Border).Padding(4).Text(title.ToUpperInvariant()).FontSize(8).SemiBold().FontColor("#4F7396");
	});

	private static void Cell(TableDescriptor table, string text, bool right = false)
	{
		var cell = table.Cell().BorderBottom(0.5f).BorderColor(Border).Padding(4);
		if (right)
			cell.AlignRight().Text(text);
		else
			cell.Text(text);
	}
}
