namespace SHM.AppDomain.DTOs.SapApi;

/// <summary>
/// Resultado de consultar las cuentas bancarias de un acreedor en SAP (CTA_ACREEDORSet).
/// Distingue "SAP respondio y no tiene cuentas" de una falla real de comunicacion.
///
/// <author>ADG Antonio</author>
/// <created>2026-11-22</created>
/// </summary>
public class SapConsultaCuentasResultado
{
    public List<SapAcreedorCuentaBancariaDto> Cuentas { get; set; } = new();

    /// <summary>Falla real: sin token, sin conexion, tiempo agotado, error HTTP.</summary>
    public bool Error { get; set; }

    public string? Detalle { get; set; }

    public static SapConsultaCuentasResultado Con(List<SapAcreedorCuentaBancariaDto> cuentas) => new() { Cuentas = cuentas };
    public static SapConsultaCuentasResultado Falla(string detalle) => new() { Error = true, Detalle = detalle };
}
