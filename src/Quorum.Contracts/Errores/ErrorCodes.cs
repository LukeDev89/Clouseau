namespace Quorum.Contracts.Errores;

/// <summary>
/// Códigos de error estables. La API los devuelve en el campo <c>code</c> del ProblemDetails; la web los traduce con
/// Resources/Errores.resx (clave = código con los puntos reemplazados por guiones bajos, ver ApiErrors en Quorum.Web).
/// Cada módulo agrega su clase anidada en un archivo propio: ErrorCodes es parcial (Errores/ErrorCodes.&lt;Modulo&gt;.cs).
/// </summary>
public static partial class ErrorCodes
{
	public const string Validacion = "general.validacion";
	public const string NoEncontrado = "general.noEncontrado";
	public const string Conflicto = "general.conflicto";
	public const string SinPermiso = "general.sinPermiso";
	public const string NoAutenticado = "general.noAutenticado";
	public const string Inesperado = "general.inesperado";
	public const string DemasiadosPedidos = "general.demasiadosPedidos";

	public static class Auth
	{
		public const string CredencialesInvalidas = "auth.credencialesInvalidas";
		/// <summary>Args: intentos restantes.</summary>
		public const string CredencialesInvalidasConIntentos = "auth.credencialesInvalidasConIntentos";
		/// <summary>Args: minutos de bloqueo.</summary>
		public const string Bloqueado = "auth.bloqueado";
		public const string UsuarioInactivo = "auth.usuarioInactivo";
		public const string SesionInvalida = "auth.sesionInvalida";
		public const string ContrasenaActualIncorrecta = "auth.contrasenaActualIncorrecta";
		public const string ContrasenaDebil = "auth.contrasenaDebil";
		public const string TokenRecuperacionInvalido = "auth.tokenRecuperacionInvalido";
		public const string DebeCambiarContrasena = "auth.debeCambiarContrasena";
	}

	public static class Usuarios
	{
		public const string NombreDuplicado = "usuarios.nombreDuplicado";
		public const string PersonaYaVinculada = "usuarios.personaYaVinculada";
		public const string NoPuedeDesactivarseASiMismo = "usuarios.noPuedeDesactivarseASiMismo";
		public const string UltimoAdministrador = "usuarios.ultimoAdministrador";
	}

	public static class Roles
	{
		public const string NombreDuplicado = "roles.nombreDuplicado";
		public const string RolDeFabrica = "roles.rolDeFabrica";
		public const string EnUso = "roles.enUso";
		public const string PermisoInexistente = "roles.permisoInexistente";
	}

	public static class Correo
	{
		public const string NoConfigurado = "correo.noConfigurado";
		public const string EnvioFallido = "correo.envioFallido";
	}

	public static class Cotizaciones
	{
		public const string MonedaInvalida = "cotizaciones.monedaInvalida";
		public const string SinCotizacion = "cotizaciones.sinCotizacion";
	}
}
