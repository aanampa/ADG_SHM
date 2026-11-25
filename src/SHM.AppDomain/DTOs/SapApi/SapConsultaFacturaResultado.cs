namespace SHM.AppDomain.DTOs.SapApi;

/// <summary>
/// Resultado de consultar los datos de una factura en SAP (DatosFacturaSet).
/// Distingue "SAP respondio que no existe" (la consulta funciono) de una falla real de comunicacion.
///
/// <author>ADG Antonio</author>
/// <created>2026-11-22</created>
/// </summary>
public class SapConsultaFacturaResultado
{
    /// <summary>Datos de la factura. Solo viene si SAP los devolvio.</summary>
    public SapDatosFacturaDto? Datos { get; set; }

    /// <summary>
    /// SAP respondio que no hay datos para ese comprobante (HTTP 404 o codigo ZFI/016
    /// "No se encontro datos con los parametros ingresados"). No es una falla: SAP esta funcionando.
    /// </summary>
    public bool NoEncontrado { get; set; }

    /// <summary>Falla real: sin token, sin conexion, tiempo agotado, error 5xx, etc.</summary>
    public bool Error { get; set; }

    public string? Detalle { get; set; }

    public static SapConsultaFacturaResultado Encontrado(SapDatosFacturaDto datos) => new() { Datos = datos };
    public static SapConsultaFacturaResultado SinDatos(string? detalle) => new() { NoEncontrado = true, Detalle = detalle };
    public static SapConsultaFacturaResultado Falla(string? detalle) => new() { Error = true, Detalle = detalle };
}
