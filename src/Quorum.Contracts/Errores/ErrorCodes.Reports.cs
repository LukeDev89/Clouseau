namespace Quorum.Contracts.Errores;

public static partial class ErrorCodes
{
	/// <summary>Reports module (RAG, operating costs, profitability and service report).</summary>
	public static class Reports
	{
		public const string InvalidRange = "reports.invalidRange";
		public const string InvalidRagStatus = "reports.invalidRagStatus";
		public const string OverrideReasonRequired = "reports.overrideReasonRequired";
		public const string RagFactorDuplicateName = "reports.ragFactorDuplicateName";
		public const string RagFactorInUse = "reports.ragFactorInUse";
		public const string RagFactorMetricRequired = "reports.ragFactorMetricRequired";
		public const string ProjectNotVisible = "reports.projectNotVisible";
		public const string ContractNotVisible = "reports.contractNotVisible";
		public const string NoServiceReportContacts = "reports.noServiceReportContacts";
		public const string InvalidDownloadLink = "reports.invalidDownloadLink";
	}
}
