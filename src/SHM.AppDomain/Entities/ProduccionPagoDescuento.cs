namespace SHM.AppDomain.Entities;

/// <summary>
/// Linea de descuento del pago de una factura.
/// Mapea a la tabla SHM_PRODUCCION_PAGO_DESCUENTO.
///
/// <author>ADG Antonio</author>
/// <created>2026-12-02</created>
/// </summary>
public class ProduccionPagoDescuento
{
    public int IdProduccionPagoDescuento { get; set; }
    public int IdProduccion { get; set; }
    public int Orden { get; set; }
    public string? TipoDescuento { get; set; }
    public string? DescripcionDescuento { get; set; }
    public decimal? MtoItem { get; set; }
    public string? NumeroDocumento { get; set; }
    public string? GuidRegistro { get; set; }
    public int Activo { get; set; } = 1;
    public int? IdCreador { get; set; }
    public DateTime? FechaCreacion { get; set; }
    public int? IdModificador { get; set; }
    public DateTime? FechaModificacion { get; set; }
}
