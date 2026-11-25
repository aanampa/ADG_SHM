namespace SHM.AppDomain.DTOs.Banco;

/// <summary>
/// Resultado de la sincronizacion de bancos desde SAP.
/// </summary>
public class SincronizarBancosResultDto
{
    public int TotalProcesados { get; set; }
    public int CantidadCreados { get; set; }
    public int CantidadObviados { get; set; }
    public int CantidadErrores { get; set; }
    public List<SincronizarBancoDetalleDto> Detalle { get; set; } = new();

    /// <summary>Mensaje cuando no se pudo realizar la sincronizacion (por ejemplo, SAP no devolvio bancos).</summary>
    public string? MensajeError { get; set; }
}

/// <summary>
/// Detalle de cada banco procesado.
/// </summary>
public class SincronizarBancoDetalleDto
{
    public string? CodigoBanco { get; set; }
    public string? NombreBanco { get; set; }
    public string Estado { get; set; } = string.Empty;
    public string Mensaje { get; set; } = string.Empty;
}
