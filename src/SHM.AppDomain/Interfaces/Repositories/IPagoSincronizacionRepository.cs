using SHM.AppDomain.DTOs.PagoSincronizacion;

namespace SHM.AppDomain.Interfaces.Repositories;

/// <summary>
/// Consultas del proceso periodico de sincronizacion de pagos con SAP y del aviso de pago.
///
/// <author>ADG Antonio</author>
/// <created>2026-11-20</created>
/// </summary>
public interface IPagoSincronizacionRepository
{
    /// <summary>
    /// Facturas activas en estado FACTURA_ORDEN_PAGO, de ordenes de pago APROBADO,
    /// cuyo PAGO_ESTADO es nulo o distinto de PAGADA.
    /// </summary>
    Task<List<PagoPendienteSincronizarDto>> GetPendientesSincronizarAsync();

    /// <summary>
    /// Facturas con PAGO_ESTADO = PAGADA que aun no se avisaron a la compania
    /// (PAGO_FECHA_NOTIFICACION nula). Si se indica una fecha, solo las pagadas desde esa fecha.
    /// Ordenadas por compania.
    /// </summary>
    Task<List<PagoPendienteNotificarDto>> GetPendientesNotificarAsync(DateTime? pagadasDesde);

    /// <summary>
    /// Marca las facturas como avisadas (PAGO_FECHA_NOTIFICACION = ahora).
    /// </summary>
    Task MarcarNotificadasAsync(IEnumerable<int> idsProduccion);

    /// <summary>
    /// Fecha en que se aviso el pago de la factura (PAGO_FECHA_NOTIFICACION). Nula si aun no se aviso.
    /// </summary>
    Task<DateTime?> GetFechaNotificacionAsync(int idProduccion);

    /// <summary>
    /// Facturas activas en FACTURA_ORDEN_PAGO, de ordenes de pago APROBADO, cuyo PAGO_ESTADO es PAGADA.
    /// Son las que se marcan como FACTURA_PAGADA (la orden pasa a PAGADO cuando todas las suyas lo estan).
    /// </summary>
    Task<List<FacturaPorMarcarPagadaDto>> GetFacturasPorMarcarPagadasAsync();

    /// <summary>
    /// Datos de pago y del comprobante de las facturas indicadas (para los textos de la bitacora).
    /// </summary>
    Task<List<PagoPendienteNotificarDto>> GetDatosPagoAsync(IEnumerable<int> idsProduccion);

    /// <summary>
    /// Cantidad de facturas activas de una orden de pago.
    /// </summary>
    Task<int> GetCantidadFacturasOrdenAsync(int idOrdenPago);

    /// <summary>
    /// Facturas en FACTURA_PAGADA con pago informado por HHMM que aun no se avisaron a la compania.
    /// </summary>
    Task<List<PagoPendienteNotificarDto>> GetPendientesNotificarHhmmAsync(DateTime? pagadasDesde);
}
