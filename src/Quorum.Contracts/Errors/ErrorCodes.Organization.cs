namespace Quorum.Contracts.Errors;

public static partial class ErrorCodes
{
	/// <summary>People module (directory, org chart, catalogs, teams, costs, profile).</summary>
	public static class People
	{
		public const string DuplicateEmail = "people.duplicateEmail";
		public const string ManagerCycle = "people.managerCycle";
		public const string SelfManager = "people.selfManager";
		public const string DuplicateName = "people.duplicateName";
		public const string JobRoleInUse = "people.jobRoleInUse";
		public const string SeniorityInUse = "people.seniorityInUse";
		public const string DuplicateCostRate = "people.duplicateCostRate";
		public const string DuplicateExternalAccount = "people.duplicateExternalAccount";
		public const string OverlappingMembership = "people.overlappingMembership";
		public const string NoLinkedPerson = "people.noLinkedPerson";
		public const string InvalidAvatar = "people.invalidAvatar";
		public const string TeamHasBoardConnections = "people.teamHasBoardConnections";
	}

	/// <summary>Clients module (clients, contacts, contracts and sale rates).</summary>
	public static class Clients
	{
		public const string DuplicateName = "clients.duplicateName";
		public const string InUse = "clients.inUse";
		public const string ContractInUse = "clients.contractInUse";
		public const string DuplicateRate = "clients.duplicateRate";
	}

	/// <summary>Projects module (projects, assignments, occupancy).</summary>
	public static class Projects
	{
		public const string DuplicateCode = "projects.duplicateCode";
		public const string ContractMismatch = "projects.contractMismatch";
		public const string HasTimeEntries = "projects.hasTimeEntries";
		public const string OverlappingAssignment = "projects.overlappingAssignment";
	}
}
