namespace SHM.AppDomain.Interfaces.Services;

/// <summary>
/// Datos para mostrar antes de enviar el aviso de pago de una factura.
/// </summary>
public class AvisoPagoInfoDto
{
    /// <summary>SAP informa la factura como PAGADA (condicion para poder avisar).</summary>
    public bool Pagada { get; set; }
    /// <summary>Fecha en que ya se avisó (automatico o manual). Nula si nunca se avisó.</summary>
    public DateTime? FechaAviso { get; set; }
    public List<string> Destinatarios { get; set; } = new();
    public List<string> EnCopia { get; set; } = new();
    public string? Serie { get; set; }
    public string? Numero { get; set; }
}

public class AvisoPagoResultadoDto
{
    public bool Exito { get; set; }
    public string Mensaje { get; set; } = string.Empty;
}

/// <summary>
/// Aviso de pago de una factura a la compania medica, a pedido de un usuario (boton del detalle de la produccion).
/// Usa el mismo correo y los mismos destinatarios que el proceso automatico, y deja la misma marca
/// (PAGO_FECHA_NOTIFICACION) para que el proceso automatico no vuelva a avisar la factura.
///
/// <author>ADG Antonio</author>
/// <created>2026-11-21</created>
/// </summary>
public interface IAvisoPagoService
{
    /// <summary>
    /// Usuarios activos con correo (Para) y contactos activos con correo (CC), sin repetidos.
    /// </summary>
    Task<(List<(string Email, string Nombre)> To, List<(string Email, string Nombre)> Cc)>
        ConstruirDestinatariosAsync(int idEntidadMedica);

    Task<AvisoPagoInfoDto?> GetInfoAsync(int idProduccion);

    /// <summary>
    /// Envia el aviso de una factura. Si ya se aviso antes, solo lo reenvia cuando reenviar = true.
    /// </summary>
    Task<AvisoPagoResultadoDto> EnviarAsync(int idProduccion, int idUsuario, bool reenviar);

    /// <summary>
    /// Completa el pago informado por HHMM (importes y descuentos) de las facturas que lo tengan.
    /// Lanza excepcion si no se puede leer: es preferible no avisar a enviar un correo incompleto.
    /// </summary>
    Task AgregarDetalleAsync(List<SHM.AppDomain.DTOs.PagoSincronizacion.PagoPendienteNotificarDto> facturas);
}
