namespace SHM.AppDomain.Interfaces.Services;

/// <summary>
/// Registros de bitacora del pago de facturas (Req 07). Los textos estan escritos para que los lea la
/// compania medica: se muestran en el historial de su factura.
/// Cuando lo hace el proceso automatico, el usuario es 0 y el portal muestra "Sistema".
/// Nunca lanzan excepcion: la bitacora no debe impedir el pago.
///
/// <author>ADG Antonio</author>
/// <created>2026-11-21</created>
/// </summary>
public interface IPagoBitacoraService
{
    /// <summary>Usuario que se guarda cuando lo hace el sistema (no corresponde a ningun usuario real).</summary>
    const int UsuarioSistema = 0;

    /// <summary>Accion FACTURA_PAGADA: "Factura pagada. Fecha de pago ..., operacion ..., monto ...".</summary>
    Task RegistrarFacturaPagadaAsync(int idProduccion, int idUsuario);

    /// <summary>Accion ACTUALIZAR_ESTADO_PAGO: "Pago informado por SAP: factura pagada el ...". Lo hace el sistema.</summary>
    Task RegistrarPagoInformadoSapAsync(int idProduccion);

    /// <summary>
    /// Accion AVISO_PAGO: "Se aviso el pago por correo a la compania". Por defecto lo hace el sistema;
    /// en el aviso manual se indica el usuario que lo envio.
    /// </summary>
    Task RegistrarAvisoPagoAsync(int idProduccion, int idUsuario = UsuarioSistema);

    /// <summary>Accion ORDEN_PAGADA en la orden de pago: "Orden de pago pagada: las N facturas ...".</summary>
    Task RegistrarOrdenPagadaAsync(int idOrdenPago, int idUsuario);
}
