using SHM.AppDomain.DTOs.SincronizacionCuentas;

namespace SHM.AppDomain.Interfaces.Services;

/// <summary>
/// Sincroniza con SAP las cuentas bancarias de las companias medicas (CTA_ACREEDORSet).
/// Servicio unico: lo usan la pantalla "Sincronizar cuentas", el boton "Sincronizar cuentas" de cada
/// compania y la interfaz de producciones.
///
/// Reglas: omite los bancos de SHM_EXCLUYE_BANCO y las cuentas que ya existen;
/// la cuenta de un banco que no esta en el catalogo SHM_BANCO NO se crea.
///
/// <author>ADG Antonio</author>
/// <created>2026-11-22</created>
/// </summary>
public interface ISincronizacionCuentasService
{
    Task<EstadoCatalogoBancosDto> GetEstadoCatalogoAsync();

    Task<List<CuentaPendienteDto>> GetPendientesAsync(DateTime? desde, DateTime? hasta, string? texto);

    /// <summary>Sincroniza las cuentas de una compania (por ID). Nunca lanza: el resultado trae el estado.</summary>
    Task<ResultadoCuentasDto> SincronizarEntidadAsync(int idEntidadMedica, int idUsuario);

    /// <summary>Sincroniza una tanda de companias (por GUID), una por una y con pausa entre consultas a SAP.</summary>
    Task<List<ResultadoCuentasDto>> SincronizarTandaAsync(IEnumerable<string> guids, int idUsuario);
}
