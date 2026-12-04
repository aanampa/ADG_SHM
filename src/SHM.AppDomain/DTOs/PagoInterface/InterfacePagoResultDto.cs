namespace SHM.AppDomain.DTOs.PagoInterface;

/// <summary>
/// Resultado del registro de pagos a traves de la interface.
///
/// <author>ADG Antonio</author>
/// <created>2026-12-02</created>
/// </summary>
public class InterfacePagoResultDto
{
    public int CantidadCreados { get; set; }
    public int CantidadActualizados { get; set; }
    public int CantidadObviados { get; set; }
    public int CantidadErrores { get; set; }
    public int TotalProcesados => CantidadCreados + CantidadActualizados + CantidadObviados + CantidadErrores;

    /// <summary>Un elemento por cada registro recibido, en el mismo orden.</summary>
    public List<InterfacePagoDetalleDto> Detalle { get; set; } = new();
}

/// <summary>
/// Resultado de un registro.
/// </summary>
public class InterfacePagoDetalleDto
{
    public string CodigoSede { get; set; } = string.Empty;
    public string CodigoEntidad { get; set; } = string.Empty;
    public string CodigoLiquidacion { get; set; } = string.Empty;
    public string NumeroLiquidacion { get; set; } = string.Empty;
    public string NumeroComprobante { get; set; } = string.Empty;

    /// <summary>OK (procesado) o ER (error; no se guardo).</summary>
    public string Estado { get; set; } = string.Empty;

    public string? Mensaje { get; set; }
}
