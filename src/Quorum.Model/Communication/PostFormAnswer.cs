using Quorum.Model.Common;

namespace Quorum.Model.Communication;

/// <summary>Answer to one question: the text or the chosen options.</summary>
public class PostFormAnswer : AuditableEntity
{
	public Guid ResponseId { get; set; }
	public PostFormResponse Response { get; set; } = null!;
	public Guid QuestionId { get; set; }
	public PostQuestion Question { get; set; } = null!;
	public string? Text { get; set; }
	public List<string> Options { get; set; } = [];
}
