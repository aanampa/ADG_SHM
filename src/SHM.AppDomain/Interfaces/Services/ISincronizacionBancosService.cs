using SHM.AppDomain.DTOs.Banco;

namespace SHM.AppDomain.Interfaces.Services;

/// <summary>
/// Sincroniza el catalogo de bancos (SHM_BANCO) con SAP (COD_BANCOSet).
/// Crea los bancos que faltan; no modifica ni elimina los existentes.
/// Lo usan el boton "Sincronizar con SAP" de la pantalla Bancos y el endpoint del API.
///
/// <author>ADG Antonio</author>
/// <created>2026-11-22</created>
/// </summary>
public interface ISincronizacionBancosService
{
    /// <param name="idUsuario">Usuario que ejecuta (ID_CREADOR de los bancos nuevos y de la bitacora).</param>
    Task<SincronizarBancosResultDto> SincronizarAsync(int idUsuario);
}
