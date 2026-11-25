using SHM.AppDomain.DTOs.EnvioAcceso;

namespace SHM.AppDomain.Interfaces.Repositories;

/// <summary>
/// Consultas de la pantalla "Enviar accesos": usuarios externos creados por carga masiva que aun no activaron su acceso.
/// Se identifican por la bitacora CARGA_MASIVA de su compania.
///
/// <author>ADG Antonio</author>
/// <created>2026-11-22</created>
/// </summary>
public interface IEnvioAccesoRepository
{
    /// <summary>
    /// Usuarios externos activos, creados por carga masiva, que aun no activaron su acceso.
    /// Filtros opcionales: fecha de creacion del usuario (desde/hasta, ambos inclusive) y texto (RUC, razon social o correo).
    /// </summary>
    Task<List<AccesoPendienteDto>> GetPendientesAsync(DateTime? desde, DateTime? hasta, string? texto, int maximo);

    /// <summary>Un usuario de la lista (mismas condiciones que GetPendientesAsync) por su GUID. Nulo si no cumple.</summary>
    Task<AccesoPendienteDto?> GetPendienteByGuidAsync(string guidUsuario);

    /// <summary>Cantidad de usuarios creados por carga masiva que ya activaron su acceso (crearon su contrasena).</summary>
    Task<int> CountActivadosAsync();

    /// <summary>Marca la fecha en que se envio el correo de bienvenida (SYSDATE).</summary>
    Task MarcarBienvenidaEnviadaAsync(int idUsuario);
}
