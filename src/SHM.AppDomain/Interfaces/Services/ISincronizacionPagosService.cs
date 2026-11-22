using SHM.AppDomain.DTOs.PagoSincronizacion;

namespace SHM.AppDomain.Interfaces.Services;

/// <summary>
/// Proceso de sincronizacion de pagos con SAP y aviso de pago a las companias medicas.
/// No cambia el estado de las facturas ni de las ordenes (Tesoreria las registra como pagadas).
///
/// <author>ADG Antonio</author>
/// <created>2026-11-20</created>
/// </summary>
public interface ISincronizacionPagosService
{
    /// <summary>
    /// Lee los parametros del proceso (SHM_PARAMETRO). Si faltan o son invalidos usa valores por defecto.
    /// </summary>
    Task<SincronizacionPagosConfigDto> GetConfiguracionAsync();

    /// <summary>
    /// Una ejecucion: consulta a SAP las facturas pendientes, guarda los datos del pago
    /// y, si el aviso esta encendido, avisa a las companias las facturas pagadas.
    /// </summary>
    Task<ResultadoSincronizacionPagosDto> EjecutarAsync(CancellationToken cancellationToken = default);
}
