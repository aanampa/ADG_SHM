namespace SHM.AppDomain.Interfaces.Services;

/// <summary>
/// Interface del servicio para el envio de correos electronicos.
///
/// <author>ADG Antonio</author>
/// <created>2026-01-02</created>
/// </summary>
public interface IEmailService
{
    /// <summary>
    /// Envia un correo electronico para recuperacion de contrasena.
    /// </summary>
    Task<bool> EnviarEmailRecuperacionAsync(string email, string nombreUsuario, string token, string baseUrl);

    /// <summary>
    /// Envia un correo electronico de solicitud de factura a la Cia Medica.
    /// </summary>
    /// <param name="email">Correo del destinatario</param>
    /// <param name="nombreDestinatario">Nombre del destinatario</param>
    /// <param name="codigoProduccion">Codigo de la produccion</param>
    /// <param name="razonSocial">Razon social de la Cia Medica</param>
    /// <param name="mtoTotal">Monto total de la produccion</param>
    /// <param name="fechaLimite">Fecha limite para enviar la factura</param>
    /// <param name="idEntidadMedica">ID de la entidad medica (para log)</param>
    /// <param name="idProduccion">ID de la produccion (para log)</param>
    Task<bool> EnviarEmailSolicitudFacturaAsync(
        string email,
        string nombreDestinatario,
        string codigoProduccion,
        string razonSocial,
        decimal? mtoTotal,
        DateTime fechaLimite,
        int? idEntidadMedica,
        int idProduccion);

    /// <summary>
    /// Envia solicitud de factura a multiples destinatarios (TO) con copia a contactos (CC).
    /// Genera un unico correo y un unico registro en SHM_EMAIL_LOG.
    /// </summary>
    Task<bool> EnviarEmailSolicitudFacturaMultipleAsync(
        List<(string Email, string Nombre)> toRecipients,
        List<(string Email, string Nombre)> ccRecipients,
        string codigoProduccion,
        string razonSocial,
        decimal? mtoTotal,
        DateTime fechaLimite,
        int? idEntidadMedica,
        int idProduccion);

    /// <summary>
    /// Envia notificacion de factura devuelta a multiples destinatarios (TO) con copia a contactos (CC).
    /// </summary>
    Task<bool> EnviarEmailFacturaDevueltaMultipleAsync(
        List<(string Email, string Nombre)> toRecipients,
        List<(string Email, string Nombre)> ccRecipients,
        string codigoProduccion,
        string razonSocial,
        decimal? mtoTotal,
        DateTime fechaLimite,
        int? idEntidadMedica,
        int idProduccion);

    /// <summary>
    /// Envia un correo electronico notificando a la Cia Medica que su factura fue devuelta.
    /// </summary>
    Task<bool> EnviarEmailFacturaDevueltaAsync(
        string email,
        string nombreDestinatario,
        string codigoProduccion,
        string razonSocial,
        decimal? mtoTotal,
        DateTime fechaLimite,
        int? idEntidadMedica,
        int idProduccion);

    /// <summary>
    /// Envia un correo electronico notificando al usuario que su clave fue restablecida.
    /// </summary>
    /// <param name="email">Correo del usuario</param>
    /// <param name="nombreUsuario">Nombre completo del usuario</param>
    /// <param name="loginUsuario">Login del usuario</param>
    /// <param name="nuevaClave">Nueva clave generada</param>
    /// <param name="idUsuario">ID del usuario (para log)</param>
    /// <param name="tipoUsuario">Tipo de usuario: "I" = Interno (portal admin), "E" = Externo (portal cia medica)</param>
    Task<bool> EnviarEmailResetClaveAsync(string email, string nombreUsuario, string loginUsuario, string nuevaClave, int? idUsuario, string tipoUsuario = "I");

    /// <summary>
    /// Envia un correo electronico de bienvenida al nuevo usuario con sus credenciales de acceso.
    /// </summary>
    /// <param name="email">Correo del usuario</param>
    /// <param name="nombreUsuario">Nombre completo del usuario</param>
    /// <param name="loginUsuario">Login del usuario</param>
    /// <param name="claveUsuario">Clave generada</param>
    /// <param name="idUsuario">ID del usuario (para log)</param>
    /// <param name="tipoUsuario">Tipo de usuario: "I" = Interno (portal admin), "E" = Externo (portal cia medica)</param>
    Task<bool> EnviarEmailNuevoUsuarioAsync(string email, string nombreUsuario, string loginUsuario, string claveUsuario, int? idUsuario, string tipoUsuario = "I", string? razonSocial = null);

    /// <summary>
    /// Envia un correo electronico notificando al siguiente aprobador que tiene una orden de pago pendiente.
    /// </summary>
    /// <param name="email">Correo del aprobador</param>
    /// <param name="nombreAprobador">Nombre completo del aprobador</param>
    /// <param name="numeroOrdenPago">Numero de la orden de pago</param>
    /// <param name="fechaGeneracion">Fecha de generacion de la orden</param>
    /// <param name="montoTotal">Monto total de la orden</param>
    /// <param name="nombrePerfil">Nombre del perfil de aprobacion</param>
    /// <param name="idOrdenPago">ID de la orden de pago (para log)</param>
    Task<bool> EnviarEmailNotificacionAprobacionAsync(
        string email,
        string nombreAprobador,
        string numeroOrdenPago,
        DateTime? fechaGeneracion,
        decimal? montoTotal,
        string nombrePerfil,
        int idOrdenPago);

    /// <summary>
    /// Envia un correo electronico al creador de la orden de pago notificando que fue rechazada.
    /// </summary>
    /// <param name="email">Correo del creador</param>
    /// <param name="nombreCreador">Nombre del creador</param>
    /// <param name="numeroOrdenPago">Numero de la orden de pago</param>
    /// <param name="fechaGeneracion">Fecha de generacion de la orden</param>
    /// <param name="montoTotal">Monto total de la orden</param>
    /// <param name="perfilRechazo">Nombre del perfil que rechazo</param>
    /// <param name="nombreAprobador">Nombre del aprobador que rechazo</param>
    /// <param name="comentario">Motivo del rechazo (opcional)</param>
    /// <param name="idOrdenPago">ID de la orden de pago (para log)</param>
    Task<bool> EnviarEmailNotificacionRechazoAsync(
        string email,
        string nombreCreador,
        string numeroOrdenPago,
        DateTime? fechaGeneracion,
        decimal? montoTotal,
        string perfilRechazo,
        string nombreAprobador,
        string? comentario,
        int idOrdenPago);

    /// <summary>
    /// Envia un correo electronico al area de Tesoreria notificando que una orden de pago fue completamente aprobada.
    /// </summary>
    /// <param name="email">Correo del destinatario en Tesoreria</param>
    /// <param name="numeroOrdenPago">Numero de la orden de pago</param>
    /// <param name="nombreSede">Nombre de la sede</param>
    /// <param name="nombreBanco">Nombre del banco</param>
    /// <param name="fechaGeneracion">Fecha de generacion de la orden</param>
    /// <param name="montoTotal">Monto total de la orden</param>
    /// <param name="tablaAprobadoresHtml">HTML con las filas de la tabla de aprobadores</param>
    /// <param name="idOrdenPago">ID de la orden de pago (para log)</param>
    Task<bool> EnviarEmailNotificacionTesoreriaAsync(
        string email,
        string numeroOrdenPago,
        string nombreSede,
        string nombreBanco,
        DateTime? fechaGeneracion,
        decimal? montoTotal,
        string tablaAprobadoresHtml,
        int idOrdenPago);

    /// <summary>
    /// Avisa a una compania medica que una o varias de sus facturas fueron pagadas.
    /// Un solo correo (usuarios en Para, contactos en CC) y un solo registro en SHM_EMAIL_LOG (tipo PAGO_FACTURA).
    /// </summary>
    Task<bool> EnviarEmailPagoFacturaAsync(
        List<(string Email, string Nombre)> toRecipients,
        List<(string Email, string Nombre)> ccRecipients,
        string razonSocial,
        string? ruc,
        List<SHM.AppDomain.DTOs.PagoSincronizacion.PagoPendienteNotificarDto> facturas,
        int idEntidadMedica,
        string? notaPrueba = null);

    /// <summary>
    /// Envia un aviso simple (por ejemplo, una falla de un proceso automatico) a una lista de correos.
    /// Queda registrado en SHM_EMAIL_LOG (tipo ALERTA_PROCESO).
    /// </summary>
    Task<bool> EnviarEmailAlertaProcesoAsync(List<string> destinatarios, string asunto, string mensaje);

    /// <summary>
    /// Avisa a Honorarios Medicos que una compania medica envio una factura o recibo.
    /// Los destinatarios vienen del parametro NOTIFICACION_FACTURA_ENVIADA_EMAILS (separados por ; o ,).
    /// En ambientes distintos de PROD el correo va a AppSettings:EmailsDemo con asunto [PRUEBA].
    /// Queda registrado en SHM_EMAIL_LOG (tipo FACTURA_RECIBIDA).
    /// </summary>
    Task<bool> EnviarEmailFacturaRecibidaAsync(
        string destinatarios,
        string razonSocial,
        string? ruc,
        string? tipoComprobante,
        string? serie,
        string? numero,
        DateTime? fechaEmision,
        string? numeroProduccion,
        string? nombreSede,
        string? guidProduccion,
        int idEntidadMedica,
        int idProduccion);

    /// <summary>
    /// Correo de bienvenida de una compania cargada masivamente, con un enlace para crear su contrasena (token de recuperacion).
    /// Registra el envio en SHM_EMAIL_LOG (tipo BIENVENIDA_ACCESO).
    /// </summary>
    Task<bool> EnviarEmailBienvenidaAccesoAsync(
        string emailDestino,
        string nombreUsuario,
        string razonSocial,
        string loginUsuario,
        string token,
        int diasVigencia,
        DateTime fechaVence,
        int idUsuario,
        int idEntidadMedica,
        string? notaPrueba = null);
}
