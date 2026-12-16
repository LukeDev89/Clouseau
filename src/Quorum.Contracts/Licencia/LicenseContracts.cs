namespace Quorum.Contracts.Licencia;

public sealed class ServerActivationRequest
{
	public string ActivationKey { get; set; } = string.Empty;
}

// El estado de la licencia del servidor es el estándar del SDK: GET /api/bassline/license/status. Los asientos (navegadores vinculados) viven
// solo en Bassline: un puesto toma su asiento con la clave de licencia (POST /api/License/activate).
