using System.Globalization;
using ClosedXML.Excel;

namespace Quorum.Services.Reportes;

/// <summary>Column of a sheet: header and value of each row (numbers keep their type so Excel can add them up).</summary>
public sealed record ExcelColumn<T>(string Header, Func<T, object?> Value, string? Format = null);

/// <summary>Simple Excel workbooks (ClosedXML): one or more sheets with a bold header, filters and fitted columns.</summary>
public sealed class ExcelWorkbook : IDisposable
{
	public const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
	public const string Hours = "#,##0.00";
	public const string Money = "#,##0.00";
	public const string Percent = "0.00";

	private readonly XLWorkbook _workbook = new();

	public ExcelWorkbook Sheet<T>(string name, IEnumerable<T> rows, params ExcelColumn<T>[] columns) => Sheet(name, null, rows, columns);

	/// <summary>Adds a sheet. <paramref name="title"/> (optional) goes in the first row above the table.</summary>
	public ExcelWorkbook Sheet<T>(string name, string? title, IEnumerable<T> rows, params ExcelColumn<T>[] columns)
	{
		var sheet = _workbook.Worksheets.Add(SafeName(name));
		var row = 1;
		if (title is not null)
		{
			sheet.Cell(row, 1).Value = title;
			sheet.Cell(row, 1).Style.Font.Bold = true;
			sheet.Cell(row, 1).Style.Font.FontSize = 13;
			row += 2;
		}
		var headerRow = row;
		for (var c = 0; c < columns.Length; c++)
		{
			var cell = sheet.Cell(row, c + 1);
			cell.Value = columns[c].Header;
			cell.Style.Font.Bold = true;
			cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#F8F9FA");
		}
		foreach (var item in rows)
		{
			row++;
			for (var c = 0; c < columns.Length; c++)
			{
				var cell = sheet.Cell(row, c + 1);
				SetValue(cell, columns[c].Value(item));
				if (columns[c].Format is { } format)
					cell.Style.NumberFormat.Format = format;
			}
		}
		if (row > headerRow)
			sheet.Range(headerRow, 1, row, columns.Length).SetAutoFilter();
		sheet.SheetView.FreezeRows(headerRow);
		sheet.Columns(1, columns.Length).AdjustToContents(8d, 60d);
		return this;
	}

	public byte[] ToBytes()
	{
		using var stream = new MemoryStream();
		_workbook.SaveAs(stream);
		return stream.ToArray();
	}

	public void Dispose() => _workbook.Dispose();

	private static void SetValue(IXLCell cell, object? value)
	{
		switch (value)
		{
			case null:
				cell.Value = Blank.Value;
				break;
			case decimal d:
				cell.Value = d;
				break;
			case int i:
				cell.Value = i;
				break;
			case double db:
				cell.Value = db;
				break;
			case bool b:
				cell.Value = b ? "Sí" : "No";
				break;
			case DateOnly date:
				cell.Value = date.ToDateTime(TimeOnly.MinValue);
				cell.Style.DateFormat.Format = "dd/MM/yyyy";
				break;
			case DateTimeOffset instant:
				cell.Value = instant.UtcDateTime;
				cell.Style.DateFormat.Format = "dd/MM/yyyy HH:mm";
				break;
			default:
				cell.Value = Convert.ToString(value, CultureInfo.InvariantCulture);
				break;
		}
	}

	private static string SafeName(string name)
	{
		var clean = new string(name.Where(c => c is not ('\\' or '/' or '?' or '*' or '[' or ']' or ':')).ToArray());
		return clean.Length > 31 ? clean[..31] : clean;
	}
}
