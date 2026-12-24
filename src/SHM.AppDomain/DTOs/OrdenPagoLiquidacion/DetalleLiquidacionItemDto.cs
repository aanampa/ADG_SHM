namespace SHM.AppDomain.DTOs.OrdenPagoLiquidacion;

/// <summary>
/// DTO para el detalle de produccion por liquidacion en una orden de pago.
/// Resultado del JOIN entre SHM_PRODUCCION, SHM_ORDEN_PAGO_LIQUIDACION,
/// SHM_ENTIDAD_MEDICA y SHM_ENTIDAD_CUENTA_BANCO.
///
/// <author>ADG Antonio</author>
/// <created>2026-02-08</created>
/// </summary>
public class DetalleLiquidacionItemDto
{
    // Campos de Liquidacion
    public string? NumeroLiquidacion { get; set; }
    public string? CodigoLiquidacion { get; set; }
    public string? DescripcionLiquidacion { get; set; }
    public string? TipoLiquidacion { get; set; }
    public string? DesTipoLiquidacion { get; set; }
    public string? PeriodoLiquidacion { get; set; }

    // Entidad Medica
    public string? Ruc { get; set; }
    public string? CodigoAcreedor { get; set; }
    public string? TipoEntidadMedica { get; set; }
    public string? DesTipoEntidadMedica { get; set; }
    public string? RazonSocial { get; set; }

    // Banco
    public string? NombreBanco { get; set; }

    // Produccion
    public string? GuidRegistro { get; set; }
    public int IdProduccion { get; set; }
    public string? CodigoProduccion { get; set; }
    public string? NumeroProduccion { get; set; }
    public string? Moneda { get; set; }

    // Comprobante (Produccion)
    public string? TipoComprobante { get; set; }
    public string? Serie { get; set; }
    public string? Numero { get; set; }
    public DateTime? FechaEmision { get; set; }
    public string? GuidArchivoFactura { get; set; }
    public string? GuidArchivoXml { get; set; }

    // Estado
    public string? Estado { get; set; }

    // Datos de pago SAP
    public DateTime? PagoFecha { get; set; }
    public string? PagoNumeroOperacion { get; set; }

    // Datos SAP recibidos con la liquidacion (informativos)
    public string? CodSapCpm { get; set; }
    public string? CodSapDetrac { get; set; }
    public decimal? MtoDetraccion { get; set; }
    public decimal? PorcDetraccion { get; set; }

    /// <summary>
    /// Indica si la factura tiene detraccion: tiene codigo SAP de detraccion o monto mayor a 0.
    /// Las salidas muestran "-" cuando es false.
    /// </summary>
    public bool TieneDetraccion =>
        !string.IsNullOrWhiteSpace(CodSapDetrac) || (MtoDetraccion ?? 0) > 0;

    // Montos (Produccion)
    public decimal? MtoSubtotal { get; set; }
    public decimal? MtoIgv { get; set; }
    public decimal? MtoRenta { get; set; }
    public decimal? MtoTotal { get; set; }
}
