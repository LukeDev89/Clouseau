using Quorum.Model.Common;

namespace Quorum.Model.Communication;

/// <summary>Question of the form of an announcement.</summary>
public class PostQuestion : AuditableEntity
{
	public Guid PostId { get; set; }
	public Post Post { get; set; } = null!;
	public int Position { get; set; }
	public string Text { get; set; } = string.Empty;
	public QuestionKind Kind { get; set; }
	/// <summary>Options of the choice questions (empty for text questions).</summary>
	public List<string> Options { get; set; } = [];
	public bool IsRequired { get; set; }
}
