using SHM.AppDomain.DTOs.EnvioAcceso;

namespace SHM.AppDomain.Interfaces.Services;

/// <summary>
/// Envia a las companias cargadas masivamente un correo de bienvenida con un enlace para crear su contrasena.
/// El enlace usa el token de recuperacion de clave, con una vigencia propia (parametro CARGA_MASIVA_ENLACE_DIAS).
/// En ambientes distintos de PROD los correos no salen a las companias: van a AppSettings:EmailsDemo.
///
/// <author>ADG Antonio</author>
/// <created>2026-11-22</created>
/// </summary>
public interface IEnvioAccesoService
{
    Task<List<AccesoPendienteDto>> GetPendientesAsync(DateTime? desde, DateTime? hasta, string? texto);

    Task<int> GetActivadosAsync();

    /// <summary>Envia el acceso a una tanda de usuarios (por GUID), uno por uno y con pausa entre correos.</summary>
    Task<List<ResultadoEnvioAccesoDto>> EnviarTandaAsync(IEnumerable<string> guidsUsuario, int idUsuarioAdministrador);

    /// <summary>True si el ambiente no es PROD: los correos van a los correos demo.</summary>
    bool EsAmbientePruebas { get; }

    /// <summary>Nombre del ambiente (AppSettings:InstanceName) y correos demo configurados, para mostrar el aviso en pantalla.</summary>
    (string Instancia, List<string> CorreosDemo) GetInfoAmbiente();
}
