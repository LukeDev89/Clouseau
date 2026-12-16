namespace Quorum.Contracts.Errors;

/// <summary>
/// Stable error codes. The API returns them in the <c>code</c> field of the ProblemDetails with the <c>detail</c> in the language of the
/// request; the text of each code lives in Quorum.Contracts/Resources/ErrorMessages.resx (+ .en.resx, key = code), shared by the API
/// (<see cref="ErrorTexts"/>) and the web (ApiErrors). A code without text fails the ErrorCatalogTests.
/// Each module adds its nested class in its own file: ErrorCodes is partial (Errors/ErrorCodes.&lt;Module&gt;.cs).
/// </summary>
public static partial class ErrorCodes
{
	public const string Validation = "general.validation";
	public const string NotFound = "general.notFound";
	public const string Conflict = "general.conflict";
	public const string NoPermission = "general.forbidden";
	public const string NotAuthenticated = "general.unauthenticated";
	public const string Unexpected = "general.unexpected";
	public const string TooManyRequests = "general.tooManyRequests";

	public static class Auth
	{
		public const string InvalidCredentials = "auth.invalidCredentials";
		/// <summary>Args: attempts remaining.</summary>
		public const string InvalidCredentialsWithAttempts = "auth.invalidCredentialsWithAttempts";
		/// <summary>Args: lockout minutes.</summary>
		public const string Locked = "auth.locked";
		public const string UserInactive = "auth.userInactive";
		public const string SessionInvalid = "auth.invalidSession";
		public const string CurrentPasswordIncorrect = "auth.wrongCurrentPassword";
		public const string WeakPassword = "auth.weakPassword";
		public const string InvalidRecoveryToken = "auth.invalidRecoveryToken";
		public const string MustChangePassword = "auth.mustChangePassword";
	}

	public static class Users
	{
		public const string DuplicateName = "users.duplicateName";
		public const string PersonAlreadyLinked = "users.personAlreadyLinked";
		public const string CannotDeactivateSelf = "users.cannotDeactivateSelf";
		public const string LastAdministrator = "users.lastAdministrator";
	}

	public static class Roles
	{
		public const string DuplicateName = "roles.duplicateName";
		public const string FactoryRole = "roles.factoryRole";
		public const string InUse = "roles.inUse";
		public const string UnknownPermission = "roles.unknownPermission";
	}

	public static class Mail
	{
		public const string NotConfigured = "mail.notConfigured";
		public const string SendFailed = "mail.sendFailed";
	}

	public static class ExchangeRates
	{
		public const string CurrencyInvalid = "exchangeRates.invalidCurrency";
		public const string NoExchangeRate = "exchangeRates.missingRate";
		/// <summary>Args: currency code.</summary>
		public const string ProviderRateMissing = "exchangeRates.providerRateMissing";
	}
}
