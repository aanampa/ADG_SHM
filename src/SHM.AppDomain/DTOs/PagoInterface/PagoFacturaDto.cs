using SHM.AppDomain.Entities;

namespace SHM.AppDomain.DTOs.PagoInterface;

/// <summary>
/// Datos para ubicar la factura a la que corresponde un pago.
///
/// <author>ADG Antonio</author>
/// <created>2026-12-02</created>
/// </summary>
public class FiltroFacturaPagoDto
{
    public int IdSede { get; set; }
    public int IdEntidadMedica { get; set; }
    public string TipoEntidadMedica { get; set; } = string.Empty;
    public string CodigoLiquidacion { get; set; } = string.Empty;
    public string NumeroLiquidacion { get; set; } = string.Empty;
    public string Serie { get; set; } = string.Empty;

    /// <summary>Numero del comprobante sin ceros a la izquierda.</summary>
    public string NumeroSinCeros { get; set; } = string.Empty;
}

/// <summary>
/// Factura encontrada para un pago.
/// </summary>
public class FacturaPagoDto
{
    public int IdProduccion { get; set; }
    public string? GuidRegistro { get; set; }
    public string? Estado { get; set; }
    public string? TipoComprobante { get; set; }
    public decimal? MtoSubtotal { get; set; }
    public decimal? MtoRenta { get; set; }
    public decimal? MtoTotal { get; set; }

    /// <summary>Orden de pago activa en estado APROBADO o PAGADO. Null si no tiene.</summary>
    public int? IdOrdenPago { get; set; }
}

/// <summary>
/// Pago ya validado, listo para guardar.
/// </summary>
public class PagoFacturaDto
{
    public int IdProduccion { get; set; }
    public int FlgEstado { get; set; }
    public DateTime FechaPago { get; set; }
    public string NumeroOperacion { get; set; } = string.Empty;
    /// <summary>Banco de la cuenta de la compania.</summary>
    public string? Banco { get; set; }

    /// <summary>Cuenta de la compania en la que se realizo el pago.</summary>
    public string? CuentaDeposito { get; set; }

    public decimal MontoPagado { get; set; }
    public string? NumeroRetencion { get; set; }
    public decimal MontoRetencion { get; set; }
    public decimal MontoDescuento { get; set; }
    public List<ProduccionPagoDescuento> Descuentos { get; set; } = new();
}

/// <summary>Que ocurrio al guardar un pago.</summary>
public enum AccionGuardarPago
{
    Creado,
    Actualizado,
    SinCambios,
    /// <summary>La factura no esta (o dejo de estar) en un estado que admita el pago.</summary>
    EstadoNoPermitido
}

/// <summary>
/// Resultado de guardar un pago.
/// </summary>
public class ResultadoGuardarPagoDto
{
    public AccionGuardarPago Accion { get; set; }

    /// <summary>True si la factura paso a FACTURA_PAGADA en esta operacion.</summary>
    public bool CambioEstado { get; set; }

    /// <summary>Estado de la factura cuando no se admite el pago.</summary>
    public string? EstadoActual { get; set; }
}
