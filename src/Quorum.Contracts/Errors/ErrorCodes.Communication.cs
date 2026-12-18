namespace Quorum.Contracts.Errors;

public static partial class ErrorCodes
{
	/// <summary>Wall (Communication module) errors.</summary>
	public static class Wall
	{
		public const string ChannelArchived = "wall.channelArchived";
		public const string ChannelNotVisible = "wall.channelNotVisible";
		public const string CannotArchiveDefaultChannel = "wall.cannotArchiveDefaultChannel";
		public const string AnnouncementNotAllowed = "wall.announcementNotAllowed";
		public const string NotTeamLead = "wall.notTeamLead";
		public const string NotAuthor = "wall.notAuthor";
		public const string PostDeleted = "wall.postDeleted";
		public const string InvalidParentComment = "wall.invalidParentComment";
		public const string AttachmentTooLarge = "wall.attachmentTooLarge";
		public const string AttachmentNotFound = "wall.attachmentNotFound";
		public const string InvalidEmoji = "wall.invalidEmoji";
		public const string TeamNotFound = "wall.teamNotFound";
		public const string OnlyAnnouncements = "wall.onlyAnnouncements";
		public const string NoForm = "wall.noForm";
		public const string FormHasResponses = "wall.formHasResponses";
		/// <summary>Args: question.</summary>
		public const string AnswerRequired = "wall.answerRequired";
		/// <summary>Args: question.</summary>
		public const string InvalidAnswer = "wall.invalidAnswer";
	}
}
