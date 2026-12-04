namespace SHM.AppDomain.DTOs.PagoInterface;

/// <summary>
/// Registro del API de pagos: el pago de un comprobante y sus descuentos.
/// Todas las propiedades son anulables para que un dato faltante se informe como error
/// solo en su registro; la obligatoriedad se valida en el servicio.
///
/// <author>ADG Antonio</author>
/// <created>2026-12-02</created>
/// </summary>
public class InterfacePagoDto
{
    public InterfacePagoLiquidacionDto? Liquidacion { get; set; }
    public List<InterfacePagoDescuentoDto?>? Descuentos { get; set; }
}

/// <summary>
/// Datos del pago de un comprobante, informados por HHMM.
/// </summary>
public class InterfacePagoLiquidacionDto
{
    public string? CodigoSede { get; set; }
    public string? CodigoLiquidacion { get; set; }
    public string? NumeroLiquidacion { get; set; }

    /// <summary>"1" compania medica, "0" medico.</summary>
    public string? TipoEntidadMedica { get; set; }

    public string? CodigoEntidad { get; set; }

    /// <summary>Formato TIPO-SERIE-NUMERO.</summary>
    public string? NumeroComprobante { get; set; }

    /// <summary>6 = pagado.</summary>
    public int? FlgEstado { get; set; }

    public string? NumeroOperacion { get; set; }

    /// <summary>Formato dd/MM/yyyy.</summary>
    public string? FechaOperacion { get; set; }

    /// <summary>Banco de la cuenta de la compania medica.</summary>
    public string? DescripcionBanco { get; set; }

    /// <summary>Cuenta bancaria de la compania medica en la que se realizo el pago.</summary>
    public string? NumeroDeposito { get; set; }

    public decimal? MtoPago { get; set; }
    public string? NumeroRetencion { get; set; }
    public decimal? MtoRetencion { get; set; }
    public decimal? MtoDescuento { get; set; }
}

/// <summary>
/// Linea de descuento de un pago.
/// </summary>
public class InterfacePagoDescuentoDto
{
    public string? TipoDescuento { get; set; }
    public string? DescripcionDescuento { get; set; }
    public decimal? MtoItem { get; set; }
    public string? NumeroDocumento { get; set; }
}
