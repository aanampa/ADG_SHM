namespace SHM.AppDomain.DTOs.PagoSincronizacion;

/// <summary>
/// Comprobante pendiente de consultar a SAP: factura en orden de pago aprobada
/// cuyo pago aun no figura como PAGADA.
///
/// <author>ADG Antonio</author>
/// <created>2026-11-20</created>
/// </summary>
public class PagoPendienteSincronizarDto
{
    public int IdProduccion { get; set; }
    public int IdEntidadMedica { get; set; }
    public string? CodigoAcreedor { get; set; }
    public string? TipoComprobante { get; set; }
    public string? Serie { get; set; }
    public string? Numero { get; set; }
    public DateTime? FechaEmision { get; set; }
}

/// <summary>
/// Comprobante pagado (segun SAP) cuyo aviso a la compania aun no se envio.
/// Trae todos los datos que muestra el correo.
/// </summary>
public class PagoPendienteNotificarDto
{
    public int IdProduccion { get; set; }
    public int IdEntidadMedica { get; set; }
    public int IdSede { get; set; }

    /// <summary>Pago informado por HHMM con sus descuentos (Req 08). Null en pagos antiguos de SAP.</summary>
    public SHM.AppDomain.DTOs.PagoInterface.DetallePagoDto? Detalle { get; set; }

    public string? RazonSocial { get; set; }
    public string? Ruc { get; set; }
    public string? TipoComprobante { get; set; }
    public string? Serie { get; set; }
    public string? Numero { get; set; }
    public DateTime? FechaEmision { get; set; }
    public string? NumeroProduccion { get; set; }
    public string? NombreSede { get; set; }
    public decimal? MtoSubtotal { get; set; }
    public decimal? MtoIgv { get; set; }
    public decimal? MtoRenta { get; set; }
    public decimal? MtoTotal { get; set; }
    public decimal? MtoDetraccion { get; set; }
    public decimal? PorcDetraccion { get; set; }
    public DateTime? PagoFecha { get; set; }
    public string? PagoBanco { get; set; }
    public string? PagoCuentaDeposito { get; set; }
    public string? PagoNumeroOperacion { get; set; }
    public decimal? PagoMontoPagado { get; set; }
    public string? Moneda { get; set; }
}

/// <summary>
/// Parametros del proceso (SHM_PARAMETRO, codigos SINCRONIZACION_PAGOS_*).
/// </summary>
public class SincronizacionPagosConfigDto
{
    public bool Activo { get; set; } = true;
    public int IntervaloMinutos { get; set; } = 30;
    public int HoraInicio { get; set; } = 7;
    public int HoraFin { get; set; } = 20;
    public int PausaMs { get; set; } = 200;
    public bool AvisoActivo { get; set; }
    public DateTime? AvisoDesde { get; set; }
    public List<string> EmailsAlerta { get; set; } = new();
    public int FallasParaAlerta { get; set; } = 3;
    /// <summary>Marcar automaticamente como pagada cada factura que SAP informa PAGADA (por defecto apagado).</summary>
    public bool MarcarPagada { get; set; }
}

/// <summary>
/// Resumen de una ejecucion del proceso.
/// </summary>
public class ResultadoSincronizacionPagosDto
{
    /// <summary>Comprobantes pendientes que se intento consultar.</summary>
    public int Pendientes { get; set; }
    /// <summary>Consultas a SAP que respondieron con datos.</summary>
    public int Consultadas { get; set; }
    /// <summary>Comprobantes cuyo pago quedo como PAGADA en esta ejecucion.</summary>
    public int NuevasPagadas { get; set; }
    public int SinAcreedor { get; set; }
    public int SinComprobante { get; set; }
    /// <summary>Comprobantes que SAP respondio que no tiene (404 o ZFI/016). No es una falla.</summary>
    public int SinDatosSap { get; set; }
    /// <summary>Consultas a SAP sin respuesta o con error.</summary>
    public int ErroresSap { get; set; }
    /// <summary>Correos de aviso enviados a companias.</summary>
    public int AvisosEnviados { get; set; }
    /// <summary>Facturas incluidas en los avisos enviados.</summary>
    public int FacturasAvisadas { get; set; }
    public int AvisosConError { get; set; }
    public int CompaniasSinDestinatarios { get; set; }
    /// <summary>Facturas que el proceso paso a FACTURA_PAGADA.</summary>
    public int FacturasMarcadas { get; set; }
    /// <summary>Ordenes de pago que el proceso paso a PAGADO.</summary>
    public int OrdenesPagadas { get; set; }
    /// <summary>La ejecucion se considera fallida (SAP no respondio, se abandono o hubo una excepcion).</summary>
    public bool Fallo { get; set; }
    public string? MensajeFallo { get; set; }
}

/// <summary>
/// Factura en FACTURA_ORDEN_PAGO cuyo pago SAP ya informo como PAGADA y que aun no se marco como pagada en SHM.
/// </summary>
public class FacturaPorMarcarPagadaDto
{
    public int IdProduccion { get; set; }
    public string? GuidProduccion { get; set; }
    public int IdOrdenPago { get; set; }
    public string? NumeroOrdenPago { get; set; }
}
