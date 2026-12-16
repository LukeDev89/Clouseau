using Quorum.Services.TimeTracking;

namespace Quorum.UnitTests.TimeTracking;

public class HoursCsvParserTests
{
	[Fact]
	public void Skips_the_header_and_splits_by_semicolon()
	{
		var lines = HoursCsvParser.Parse("Fecha;Persona;Proyecto;Tarea;Actividad;Horas;Comentario\n2026-07-13;ana@x.com;P1;;Desarrollo;2,5;Hola\n");
		var line = Assert.Single(lines);
		Assert.Equal(2, line.Line);
		Assert.Equal(["2026-07-13", "ana@x.com", "P1", "", "Desarrollo", "2,5", "Hola"], line.Fields);
	}

	[Fact]
	public void Supports_quotes_commas_and_empty_lines()
	{
		var lines = HoursCsvParser.Parse("13/07/2026,ana@x.com,P1,ABC-1,,1.5,\"Reunión, \"\"daily\"\"\"\r\n\r\n14/07/2026,ana@x.com,P1,,,2,\n");
		Assert.Equal(2, lines.Count);
		Assert.Equal("Reunión, \"daily\"", lines[0].Fields[6]);
		Assert.Equal(3, lines[1].Line);
	}

	[Theory]
	[InlineData("2026-07-13")]
	[InlineData("13/07/2026")]
	[InlineData("13-07-2026")]
	public void Reads_common_date_formats(string text)
	{
		Assert.True(HoursCsvParser.TryParseDate(text, out var date));
		Assert.Equal(new DateOnly(2026, 7, 13), date);
	}

	[Fact]
	public void Empty_content_has_no_lines() => Assert.Empty(HoursCsvParser.Parse("  "));
}
