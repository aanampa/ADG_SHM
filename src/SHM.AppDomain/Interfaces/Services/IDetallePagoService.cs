using SHM.AppDomain.DTOs.PagoInterface;

namespace SHM.AppDomain.Interfaces.Services;

/// <summary>
/// Consulta del pago informado por HHMM para mostrarlo en los portales. Nunca lanza excepcion:
/// si no se puede leer, la pantalla sigue funcionando sin el detalle.
///
/// <author>ADG Antonio</author>
/// <created>2026-12-02</created>
/// </summary>
public interface IDetallePagoService
{
    /// <summary>Pago de la factura con sus descuentos. Null si HHMM no informo su pago.</summary>
    Task<DetallePagoDto?> ObtenerAsync(int idProduccion);

    /// <summary>De las facturas indicadas, las que tienen pago informado: IdProduccion -> detalle sin descuentos.</summary>
    Task<Dictionary<int, DetallePagoDto>> ObtenerResumenAsync(IEnumerable<int> idsProduccion);
}
