using SHM.AppDomain.DTOs.SincronizacionCuentas;

namespace SHM.AppDomain.Interfaces.Repositories;

/// <summary>
/// Consultas de la pantalla "Sincronizar cuentas".
///
/// <author>ADG Antonio</author>
/// <created>2026-11-22</created>
/// </summary>
public interface ISincronizacionCuentasRepository
{
    /// <summary>
    /// Companias activas, con codigo de acreedor y sin ninguna cuenta bancaria activa.
    /// Filtros opcionales: fecha de creacion (desde/hasta, ambos inclusive) y texto (RUC, razon social o codigo de acreedor).
    /// Devuelve como maximo <paramref name="maximo"/> filas.
    /// </summary>
    Task<List<CuentaPendienteDto>> GetPendientesAsync(DateTime? desde, DateTime? hasta, string? texto, int maximo);

    /// <summary>Cantidad de bancos activos en el catalogo (SHM_BANCO).</summary>
    Task<int> CountBancosActivosAsync();
}
