using System.Globalization;
using System.Text;
using Quorum.Model.Communication;
using Quorum.Services.Reports;

namespace Quorum.Services.Communication;

/// <summary>Excel of an HR announcement: who commented and what, and the answers to the form (one column per question).</summary>
public static class WallExport
{
	public sealed record CommentRow(string Person, string UserName, string? Email, DateTimeOffset CreatedAt, DateTimeOffset? EditedAt, string Body, string? ReplyTo);

	public sealed record AnswerRow(Guid QuestionId, string? Text, IReadOnlyList<string> Options);

	public sealed record ResponseRow(string Person, string UserName, string? Email, DateTimeOffset SubmittedAt, DateTimeOffset? EditedAt, IReadOnlyList<AnswerRow> Answers);

	public static ReportFile Build(string title, DateTimeOffset publishedAt, IReadOnlyList<CommentRow> comments, IReadOnlyList<PostQuestion> questions, IReadOnlyList<ResponseRow> responses)
	{
		using var book = new ExcelWorkbook();
		var heading = $"{title} ({publishedAt.UtcDateTime.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)})";
		book.Sheet("Comentarios", heading, comments,
			new ExcelColumn<CommentRow>("Persona", c => c.Person),
			new ExcelColumn<CommentRow>("Usuario", c => c.UserName),
			new ExcelColumn<CommentRow>("Correo", c => c.Email),
			new ExcelColumn<CommentRow>("Fecha", c => c.CreatedAt),
			new ExcelColumn<CommentRow>("Comentario", c => c.Body),
			new ExcelColumn<CommentRow>("En respuesta a", c => c.ReplyTo),
			new ExcelColumn<CommentRow>("Editado", c => c.EditedAt));
		if (questions.Count > 0)
		{
			var columns = new List<ExcelColumn<ResponseRow>>
			{
				new("Persona", r => r.Person),
				new("Usuario", r => r.UserName),
				new("Correo", r => r.Email),
				new("Respondió", r => r.SubmittedAt),
				new("Editó", r => r.EditedAt),
			};
			foreach (var question in questions)
			{
				var id = question.Id;
				columns.Add(new(question.Text, r => r.Answers.FirstOrDefault(a => a.QuestionId == id) is { } a ? FormRules.AnswerText(a.Text, a.Options) : null));
			}
			book.Sheet("Respuestas", heading, responses, [.. columns]);
		}
		return new ReportFile($"anuncio-{Slug(title)}-{publishedAt.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}.xlsx", ExcelWorkbook.ContentType, book.ToBytes());
	}

	/// <summary>File-name friendly version of the title: lower case ASCII letters and digits separated by dashes, at most 40 characters.</summary>
	public static string Slug(string title)
	{
		var normalized = title.Normalize(NormalizationForm.FormD);
		var sb = new StringBuilder();
		foreach (var c in normalized)
		{
			if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
				continue;
			if (char.IsAsciiLetterOrDigit(c))
				sb.Append(char.ToLowerInvariant(c));
			else if (sb.Length > 0 && sb[^1] != '-')
				sb.Append('-');
		}
		var slug = sb.ToString().Trim('-');
		if (slug.Length > 40)
			slug = slug[..40].TrimEnd('-');
		return slug.Length == 0 ? "publicacion" : slug;
	}
}
