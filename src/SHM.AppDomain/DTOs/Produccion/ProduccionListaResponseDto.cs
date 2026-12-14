namespace SHM.AppDomain.DTOs.Produccion;

/// <summary>
/// DTO de respuesta para el listado de producciones con datos relacionados.
/// Incluye descripciones de tipos obtenidas de tablas maestras.
///
/// <author>ADG Vladimir D</author>
/// <created>2025-01-20</created>
/// <modified>ADG Antonio - 2026-01-24 - Agregados campos de fechas de factura</modified>
/// </summary>
public class ProduccionListaResponseDto
{
    // Produccion - Identificadores
    public int IdProduccion { get; set; }
    public string? GuidRegistro { get; set; }
    public int? IdSede { get; set; }
    public int? IdEntidadMedica { get; set; }
    public string? CodigoProduccion { get; set; }
    public string? NumeroProduccion { get; set; }

    // Produccion - Tipos con descripciones
    public string? TipoProduccion { get; set; }
    public string? DesTipoProduccion { get; set; }
    public string? TipoMedico { get; set; }
    public string? DesTipoMedico { get; set; }
    public string? TipoRubro { get; set; }
    public string? DesTipoRubro { get; set; }
    public string? Estado { get; set; }
    public string? DesEstado { get; set; }

    // Produccion - Descripcion y periodo
    public string? Descripcion { get; set; }
    public string? Periodo { get; set; }
    public string? EstadoProduccion { get; set; }

    // Produccion - Montos
    public decimal? MtoConsumo { get; set; }
    public decimal? MtoDescuento { get; set; }
    public decimal? MtoSubtotal { get; set; }
    public decimal? MtoRenta { get; set; }
    public decimal? MtoIgv { get; set; }
    public decimal? MtoTotal { get; set; }
    public decimal? MtoDetraccion { get; set; }
    public decimal? PorcDetraccion { get; set; }

    // Produccion - Comprobante
    public string? TipoComprobante { get; set; }
    public string? DesTipoComprobante { get; set; }
    public string? Concepto { get; set; }
    public DateTime? FechaLimite { get; set; }
    public string? Serie { get; set; }
    public string? Numero { get; set; }
    public DateTime? FechaEmision { get; set; }
    public string? Glosa { get; set; }
    public string? EstadoComprobante { get; set; }

    // Produccion - Fechas de factura
    public DateTime? FacturaFechaSolicitud { get; set; }
    public DateTime? FacturaFechaEnvio { get; set; }
    public DateTime? FacturaFechaAceptacion { get; set; }
    public DateTime? FacturaFechaPago { get; set; }
    public DateTime? FacturaFechaVencimiento { get; set; }

    // Produccion - Estado de Pago (sincronizados desde SAP)
    public string? PagoEstado { get; set; }
    public DateTime? PagoFecha { get; set; }
    public string? PagoNumeroOperacion { get; set; }
    public string? PagoBanco { get; set; }
    public string? PagoCuentaDeposito { get; set; }
    public decimal? PagoMontoPagado { get; set; }

    // Produccion - Auditoria
    public int Activo { get; set; }
    public int? IdCreador { get; set; }
    public DateTime? FechaCreacion { get; set; }
    public int? IdModificador { get; set; }
    public DateTime? FechaModificacion { get; set; }

    // Sede
    public string? CodigoSede { get; set; }
    public string? NombreSede { get; set; }

    // Entidad Medica
    public string? Ruc { get; set; }
    public string? RazonSocial { get; set; }
    public string? TipoEntidadMedica { get; set; }
    public string? DesTipoEntidadMedica { get; set; }

    /// <summary>SHM_PRODUCCION.TIPO_ENTIDAD_MEDICA (TipoEntidadMedica viene del maestro). Solo la llena el detalle por GUID.</summary>
    public string? TipoEntidadMedicaProduccion { get; set; }

    // Comprobante concatenado (Serie-Numero)
    public string? ComprobanteFactura => !string.IsNullOrEmpty(Serie) && !string.IsNullOrEmpty(Numero)
        ? $"{Serie}-{Numero}"
        : null;

    // Campos de validacion para modal solicitud masiva (populados solo en GetListSolicitudMasivaAsync)
    public int NroUsuariosExternos { get; set; }
    public int NroCuentasBancarias { get; set; }
}
