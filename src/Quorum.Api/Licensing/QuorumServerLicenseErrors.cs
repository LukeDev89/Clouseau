using Bassline.AspNetCore.Devices;
using Bassline.AspNetCore.Licensing;
using Bassline.AuthSDK.Models;
using Bassline.OfflineLicense;
using Quorum.Contracts.Errores;

namespace Quorum.Api.Licensing;

/// <summary>
/// Rechazos de licencia: el código de Quorum (<see cref="ErrorCodes.License"/>, campo <c>licenseCode</c>) sirve para que la web reconozca que la
/// API dejó de atender por la licencia; el texto (campo <c>error</c>) es siempre el del SDK, en el idioma del pedido.
/// </summary>
public static class QuorumServerLicenseErrors
{
	public static string? Code(ServerLicenseFailure failure) => failure switch
	{
		ServerLicenseFailure.None => null,
		ServerLicenseFailure.NotActivated => ErrorCodes.License.ServerNotActivated,
		ServerLicenseFailure.Expired => ErrorCodes.License.ServerExpired,
		ServerLicenseFailure.Disabled => ErrorCodes.License.ServerDisabled,
		ServerLicenseFailure.OfflineGraceOver => ErrorCodes.License.ServerOfflineGraceOver,
		ServerLicenseFailure.Clock => ErrorCodes.License.ServerClock,
		ServerLicenseFailure.BasslineUnreachable => ErrorCodes.License.BasslineUnreachable,
		ServerLicenseFailure.AnnexNotAccepted => ErrorCodes.License.AnnexNotSupported,
		ServerLicenseFailure.InvalidKey => ErrorCodes.License.InvalidKey,
		_ => ErrorCodes.License.ServerInvalid,
	};

	public static string? Reason(IServerLicenseState state) => state.IsValid ? null : Code(state.Failure);

	public static string Text(string code, IServerLicenseState? state = null, int? seatsInUse = null, int? maxSeats = null)
	{
		if (state is { IsValid: false, Error: { Length: > 0 } stateText } && Code(state.Failure) == code)
			return stateText;
		return code switch
		{
			ErrorCodes.License.ServerNotActivated => ServerLicenseState.DefaultText(ServerLicenseFailure.NotActivated),
			ErrorCodes.License.ServerExpired => ServerLicenseState.DefaultText(ServerLicenseFailure.Expired),
			ErrorCodes.License.ServerDisabled => ServerLicenseState.DefaultText(ServerLicenseFailure.Disabled),
			ErrorCodes.License.ServerOfflineGraceOver => ServerLicenseState.DefaultText(ServerLicenseFailure.OfflineGraceOver),
			ErrorCodes.License.ServerClock => ServerLicenseState.DefaultText(ServerLicenseFailure.Clock),
			ErrorCodes.License.BasslineUnreachable => ServerLicenseState.DefaultText(ServerLicenseFailure.BasslineUnreachable),
			ErrorCodes.License.AnnexNotSupported => ServerLicenseState.DefaultText(ServerLicenseFailure.AnnexNotAccepted),
			ErrorCodes.License.InvalidKey => ServerLicenseState.DefaultText(ServerLicenseFailure.InvalidKey),
			ErrorCodes.License.InvalidDevice => BasslineLocalMessages.Get(BasslineLocalMessage.DelegatedInvalidMachineId),
			ErrorCodes.License.ActivateFromServer => BasslineLocalMessages.Get(BasslineLocalMessage.ActivationFromServerOnly),
			ErrorCodes.License.ServerProvisioned => BasslineLocalMessages.Get(BasslineLocalMessage.ActivationProvisionedRequiresAdmin),
			ErrorCodes.License.DeviceNotPaired => BasslineDeviceGuard.Message(DelegatedSeats.SeatNotFoundCode),
			ErrorCodes.License.NoSeats => BasslineDeviceGuard.Message(DelegatedSeats.SeatLimitCode, seatsInUse, maxSeats),
			ErrorCodes.License.OtherLicense => BasslineDeviceGuard.Message(DelegatedSeats.LicenseMismatchCode),
			ErrorCodes.License.SeatAuthorityUnavailable => BasslineDeviceGuard.Message(DelegatedSeats.UnavailableCode),
			ErrorCodes.License.DeviceKeyMismatch => BasslineDeviceGuard.Message(BasslineDeviceProofCodes.KeyMismatch),
			ErrorCodes.License.DeviceProofRejected => BasslineDeviceGuard.Message(null),
			_ => ServerLicenseState.DefaultText(ServerLicenseFailure.Invalid),
		};
	}

	/// <summary>Sin licencia válida la API responde 503 con <c>{ success: false, error, licenseCode }</c>.</summary>
	public static Task WriteUnavailableAsync(HttpContext context, IServerLicenseState state)
	{
		var licenseCode = Reason(state) ?? ErrorCodes.License.ServerInvalid;
		return context.Response.WriteAsJsonAsync(new { success = false, error = Text(licenseCode, state), licenseCode, code = licenseCode }, context.RequestAborted);
	}
}
