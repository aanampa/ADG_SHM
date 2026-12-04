using SHM.AppDomain.DTOs.PagoInterface;
using SHM.AppDomain.Entities;

namespace SHM.AppDomain.Interfaces.Repositories;

/// <summary>
/// Acceso a datos del pago de las facturas y su detalle de descuentos.
///
/// <author>ADG Antonio</author>
/// <created>2026-12-02</created>
/// </summary>
public interface IProduccionPagoRepository
{
    /// <summary>
    /// Facturas activas que coinciden con los datos del pago (se espera exactamente una).
    /// </summary>
    Task<List<FacturaPagoDto>> BuscarFacturaAsync(FiltroFacturaPagoDto filtro);

    /// <summary>
    /// En una sola transaccion: bloquea la factura, compara con lo guardado y, si hay diferencias,
    /// actualiza los datos del pago, la pasa a FACTURA_PAGADA y reemplaza sus descuentos.
    /// </summary>
    Task<ResultadoGuardarPagoDto> GuardarAsync(PagoFacturaDto pago, int idUsuario);

    /// <summary>Datos del pago informado por HHMM (sin descuentos) de las facturas indicadas que lo tengan.</summary>
    Task<List<DetallePagoDto>> GetDetallesPagoAsync(IEnumerable<int> idsProduccion);

    /// <summary>Descuentos activos de varias facturas, ordenados por factura y posicion.</summary>
    Task<List<ProduccionPagoDescuento>> GetDescuentosPorLoteAsync(IEnumerable<int> idsProduccion);

    /// <summary>Descuentos activos de una factura, en el orden recibido.</summary>
    Task<List<ProduccionPagoDescuento>> GetDescuentosAsync(int idProduccion);
}
