using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SHM.AppDomain.Configurations;
using SHM.AppDomain.Entities;
using SHM.AppDomain.Interfaces.Repositories;
using SHM.AppDomain.Interfaces.Services;

namespace SHM.AppApplication.Services;

/// <summary>
/// Servicio para el envio de correos electronicos del sistema, incluyendo emails de recuperacion de clave con plantillas HTML.
/// Registra cada envio en la tabla SHM_EMAIL_LOG.
///
/// <author>ADG Antonio</author>
/// <created>2026-01-02</created>
/// <modified>ADG Antonio - 2026-01-25 - Agregado logging de emails en base de datos</modified>
/// <modified>ADG Vladimir D - 2026-04-11 - URLs de portales desde appsettings.json</modified>
/// </summary>
public class EmailService : IEmailService
{
    private readonly SmtpSettings _smtpSettings;
    private readonly ILogger<EmailService> _logger;
    private readonly IEmailLogRepository _emailLogRepository;
    private readonly IConfiguration _configuration;

    public EmailService(
        IOptions<SmtpSettings> smtpSettings,
        ILogger<EmailService> logger,
        IEmailLogRepository emailLogRepository,
        IConfiguration configuration)
    {
        _smtpSettings = smtpSettings.Value;
        _logger = logger;
        _emailLogRepository = emailLogRepository;
        _configuration = configuration;
    }

    /// <summary>
    /// Envia un correo electronico de recuperacion de clave al usuario
    /// </summary>
    public async Task<bool> EnviarEmailRecuperacionAsync(string email, string nombreUsuario, string token, string baseUrl)
    {
        var resetUrl = $"{baseUrl}/Auth/RestablecerClave?token={token}";
        var subject = "Recuperación de Contraseña - Portal de Honorarios";
        string body;

        try
        {
            // Intentar cargar plantilla desde archivo
            var templatePath = Path.Combine(baseUrl.Contains("localhost")
                ? Directory.GetCurrentDirectory()
                : System.AppDomain.CurrentDomain.BaseDirectory,
                "wwwroot", "archivos", "plantillas_html", "RecuperarClave.html");

            if (File.Exists(templatePath))
            {
                body = await File.ReadAllTextAsync(templatePath);
                body = body.Replace("{{NOMBRE_USUARIO}}", nombreUsuario)
                          .Replace("{{URL_RECUPERACION}}", resetUrl)
                          .Replace("{{ANIO}}", DateTime.Now.Year.ToString());
            }
            else
            {
                // Usar plantilla embebida si no existe el archivo
                body = GenerarPlantillaRecuperacion(nombreUsuario, resetUrl);
            }

            await EnviarEmailConLogAsync(
                toEmail: email,
                nombreDestino: nombreUsuario,
                subject: subject,
                body: body,
                tipoEmail: "RECUPERACION_CLAVE",
                isHtml: true,
                idUsuario: null,
                idEntidadMedica: null,
                entidadReferencia: null,
                idReferencia: null);

            _logger.LogInformation("Email de recuperación enviado a: {Email}", email);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al enviar email de recuperación a: {Email}", email);
            return false;
        }
    }

    /// <summary>
    /// Envia un email y guarda el log en la base de datos.
    /// </summary>
    private async Task EnviarEmailConLogAsync(
        string toEmail,
        string? nombreDestino,
        string subject,
        string body,
        string tipoEmail,
        bool isHtml = false,
        int? idUsuario = null,
        int? idEntidadMedica = null,
        string? entidadReferencia = null,
        int? idReferencia = null)
    {
        var emailLog = new EmailLog
        {
            GuidRegistro = Guid.NewGuid().ToString(),
            EmailOrigen = _smtpSettings.FromEmail,
            NombreOrigen = _smtpSettings.FromName,
            EmailDestino = toEmail,
            NombreDestino = nombreDestino,
            Asunto = subject,
            TipoEmail = tipoEmail,
            Contenido = body,
            EsHtml = isHtml ? 1 : 0,
            IdUsuario = idUsuario,
            IdEntidadMedica = idEntidadMedica,
            EntidadReferencia = entidadReferencia,
            IdReferencia = idReferencia,
            ServidorSmtp = $"{_smtpSettings.Host}:{_smtpSettings.Port}",
            Activo = 1
        };

        try
        {
            using var client = new SmtpClient(_smtpSettings.Host, _smtpSettings.Port)
            {
                EnableSsl = _smtpSettings.EnableSsl,
                Credentials = new NetworkCredential(_smtpSettings.UserName, _smtpSettings.Password)
            };

            var mailMessage = new MailMessage
            {
                From = new MailAddress(_smtpSettings.FromEmail, _smtpSettings.FromName),
                Subject = subject,
                Body = body,
                IsBodyHtml = isHtml
            };

            mailMessage.To.Add(toEmail);

            await client.SendMailAsync(mailMessage);

            // Email enviado exitosamente
            emailLog.Estado = "ENVIADO";
        }
        catch (Exception ex)
        {
            // Error al enviar email
            emailLog.Estado = "ERROR";
            emailLog.MensajeError = ex.Message.Length > 4000
                ? ex.Message.Substring(0, 4000)
                : ex.Message;

            // Re-lanzar la excepcion despues de guardar el log
            try
            {
                await _emailLogRepository.CreateAsync(emailLog);
            }
            catch (Exception logEx)
            {
                _logger.LogError(logEx, "Error al guardar log de email fallido");
            }

            throw;
        }

        // Guardar log de email exitoso
        try
        {
            await _emailLogRepository.CreateAsync(emailLog);
        }
        catch (Exception logEx)
        {
            _logger.LogError(logEx, "Error al guardar log de email enviado");
        }
    }

    /// <summary>
    /// Envia un correo electronico de solicitud de factura a la Cia Medica.
    /// Intenta cargar la plantilla desde archivo HTML externo, si no existe usa plantilla embebida.
    ///
    /// <author>ADG Vladimir D</author>
    /// <created>2026-01-26</created>
    /// </summary>
    public async Task<bool> EnviarEmailSolicitudFacturaAsync(
        string email,
        string nombreDestinatario,
        string codigoProduccion,
        string razonSocial,
        decimal? mtoTotal,
        DateTime fechaLimite,
        int? idEntidadMedica,
        int idProduccion)
    {
        var subject = $"Solicitud de Factura - Producción {codigoProduccion}";
        var montoFormateado = mtoTotal?.ToString("N2") ?? "0.00";
        var fechaFormateada = fechaLimite.ToString("dd/MM/yyyy");
        var horaFormateada = fechaLimite.ToString("hh:mm tt", System.Globalization.CultureInfo.InvariantCulture);
        string body;

        try
        {
            // Intentar cargar plantilla desde archivo
            var templatePath = ObtenerRutaPlantilla("SolicitudFactura.html");

            if (!File.Exists(templatePath))
            {
                _logger.LogError("No se encontro la plantilla de email: {TemplatePath}", templatePath);
                return false;
            }

            body = await File.ReadAllTextAsync(templatePath);
            body = body.Replace("{{NOMBRE_DESTINATARIO}}", nombreDestinatario)
                      .Replace("{{CODIGO_PRODUCCION}}", codigoProduccion)
                      .Replace("{{RAZON_SOCIAL}}", razonSocial)
                      .Replace("{{MONTO_TOTAL}}", montoFormateado)
                      .Replace("{{FECHA_LIMITE}}", fechaFormateada)
                      .Replace("{{HORA_LIMITE}}", horaFormateada)
                      .Replace("{{URL_SISTEMA}}", _configuration["AppSettings:UrlPortalCompaniaMedica"] ?? "")
                      .Replace("{{ANIO}}", DateTime.Now.Year.ToString());

            await EnviarEmailConLogAsync(
                toEmail: email,
                nombreDestino: nombreDestinatario,
                subject: subject,
                body: body,
                tipoEmail: "SOLICITUD_FACTURA",
                isHtml: true,
                idUsuario: null,
                idEntidadMedica: idEntidadMedica,
                entidadReferencia: "SHM_PRODUCCION",
                idReferencia: idProduccion);

            _logger.LogInformation("Email de solicitud de factura enviado a: {Email}, Produccion: {Codigo}",
                email, codigoProduccion);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al enviar email de solicitud de factura a: {Email}, Produccion: {Codigo}",
                email, codigoProduccion);
            return false;
        }
    }

    /// <summary>
    /// Envia un correo electronico notificando a la Cia Medica que su factura fue devuelta.
    ///
    /// <author>ADG Vladimir D</author>
    /// <created>2026-04-23</created>
    /// </summary>
    public async Task<bool> EnviarEmailFacturaDevueltaAsync(
        string email,
        string nombreDestinatario,
        string codigoProduccion,
        string razonSocial,
        decimal? mtoTotal,
        DateTime fechaLimite,
        int? idEntidadMedica,
        int idProduccion)
    {
        var subject = $"Factura Devuelta - Producción {codigoProduccion}";
        var montoFormateado = mtoTotal?.ToString("N2") ?? "0.00";
        var fechaFormateada = fechaLimite.ToString("dd/MM/yyyy");
        var horaFormateada  = fechaLimite.ToString("hh:mm tt", System.Globalization.CultureInfo.InvariantCulture);
        string body;

        try
        {
            var templatePath = ObtenerRutaPlantilla("FacturaDevuelta.html");

            if (!File.Exists(templatePath))
            {
                _logger.LogError("No se encontro la plantilla de email: {TemplatePath}", templatePath);
                return false;
            }

            body = await File.ReadAllTextAsync(templatePath);
            body = body.Replace("{{NOMBRE_DESTINATARIO}}", nombreDestinatario)
                       .Replace("{{CODIGO_PRODUCCION}}", codigoProduccion)
                       .Replace("{{RAZON_SOCIAL}}", razonSocial)
                       .Replace("{{MONTO_TOTAL}}", montoFormateado)
                       .Replace("{{FECHA_LIMITE}}", fechaFormateada)
                       .Replace("{{HORA_LIMITE}}", horaFormateada)
                       .Replace("{{URL_SISTEMA}}", _configuration["AppSettings:UrlPortalCompaniaMedica"] ?? "")
                       .Replace("{{ANIO}}", DateTime.Now.Year.ToString());

            await EnviarEmailConLogAsync(
                toEmail: email,
                nombreDestino: nombreDestinatario,
                subject: subject,
                body: body,
                tipoEmail: "FACTURA_DEVUELTA",
                isHtml: true,
                idUsuario: null,
                idEntidadMedica: idEntidadMedica,
                entidadReferencia: "SHM_PRODUCCION",
                idReferencia: idProduccion);

            _logger.LogInformation("Email de factura devuelta enviado a: {Email}, Produccion: {Codigo}",
                email, codigoProduccion);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al enviar email de factura devuelta a: {Email}, Produccion: {Codigo}",
                email, codigoProduccion);
            return false;
        }
    }

    /// <summary>
    /// Envia solicitud de factura a multiples destinatarios TO con copia CC. Un solo correo, un solo log.
    ///
    /// <author>ADG Vladimir D</author>
    /// <created>2026-05-16</created>
    /// </summary>
    public async Task<bool> EnviarEmailSolicitudFacturaMultipleAsync(
        List<(string Email, string Nombre)> toRecipients,
        List<(string Email, string Nombre)> ccRecipients,
        string codigoProduccion,
        string razonSocial,
        decimal? mtoTotal,
        DateTime fechaLimite,
        int? idEntidadMedica,
        int idProduccion)
    {
        if (toRecipients.Count == 0) return false;

        var subject = $"Solicitud de Factura - Producción {codigoProduccion}";
        var montoFormateado = mtoTotal?.ToString("N2") ?? "0.00";

        try
        {
            var templatePath = ObtenerRutaPlantilla("SolicitudFactura.html");
            if (!File.Exists(templatePath))
            {
                _logger.LogError("No se encontro la plantilla de email: {TemplatePath}", templatePath);
                return false;
            }

            var body = await File.ReadAllTextAsync(templatePath);
            body = body.Replace("{{NOMBRE_DESTINATARIO}}", razonSocial)
                       .Replace("{{CODIGO_PRODUCCION}}", codigoProduccion)
                       .Replace("{{RAZON_SOCIAL}}", razonSocial)
                       .Replace("{{MONTO_TOTAL}}", montoFormateado)
                       .Replace("{{FECHA_LIMITE}}", fechaLimite.ToString("dd/MM/yyyy"))
                       .Replace("{{HORA_LIMITE}}", fechaLimite.ToString("hh:mm tt", System.Globalization.CultureInfo.InvariantCulture))
                       .Replace("{{URL_SISTEMA}}", _configuration["AppSettings:UrlPortalCompaniaMedica"] ?? "")
                       .Replace("{{ANIO}}", DateTime.Now.Year.ToString());

            await EnviarEmailMultipleConLogAsync(
                toRecipients, ccRecipients, subject, body,
                tipoEmail: "SOLICITUD_FACTURA",
                idEntidadMedica: idEntidadMedica,
                entidadReferencia: "SHM_PRODUCCION",
                idReferencia: idProduccion);

            _logger.LogInformation("Email SOLICITUD_FACTURA multi enviado. Produccion: {Codigo}, TO: {N} usuarios, CC: {C} contactos",
                codigoProduccion, toRecipients.Count, ccRecipients.Count);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al enviar email solicitud factura multiple. Produccion: {Codigo}", codigoProduccion);
            return false;
        }
    }

    /// <summary>
    /// Envia notificacion de factura devuelta a multiples destinatarios TO con copia CC. Un solo correo, un solo log.
    ///
    /// <author>ADG Vladimir D</author>
    /// <created>2026-05-16</created>
    /// </summary>
    public async Task<bool> EnviarEmailFacturaDevueltaMultipleAsync(
        List<(string Email, string Nombre)> toRecipients,
        List<(string Email, string Nombre)> ccRecipients,
        string codigoProduccion,
        string razonSocial,
        decimal? mtoTotal,
        DateTime fechaLimite,
        int? idEntidadMedica,
        int idProduccion)
    {
        if (toRecipients.Count == 0) return false;

        var subject = $"Factura Devuelta - Producción {codigoProduccion}";
        var montoFormateado = mtoTotal?.ToString("N2") ?? "0.00";

        try
        {
            var templatePath = ObtenerRutaPlantilla("FacturaDevuelta.html");
            if (!File.Exists(templatePath))
            {
                _logger.LogError("No se encontro la plantilla de email: {TemplatePath}", templatePath);
                return false;
            }

            var body = await File.ReadAllTextAsync(templatePath);
            body = body.Replace("{{NOMBRE_DESTINATARIO}}", razonSocial)
                       .Replace("{{CODIGO_PRODUCCION}}", codigoProduccion)
                       .Replace("{{RAZON_SOCIAL}}", razonSocial)
                       .Replace("{{MONTO_TOTAL}}", montoFormateado)
                       .Replace("{{FECHA_LIMITE}}", fechaLimite.ToString("dd/MM/yyyy"))
                       .Replace("{{HORA_LIMITE}}", fechaLimite.ToString("hh:mm tt", System.Globalization.CultureInfo.InvariantCulture))
                       .Replace("{{URL_SISTEMA}}", _configuration["AppSettings:UrlPortalCompaniaMedica"] ?? "")
                       .Replace("{{ANIO}}", DateTime.Now.Year.ToString());

            await EnviarEmailMultipleConLogAsync(
                toRecipients, ccRecipients, subject, body,
                tipoEmail: "FACTURA_DEVUELTA",
                idEntidadMedica: idEntidadMedica,
                entidadReferencia: "SHM_PRODUCCION",
                idReferencia: idProduccion);

            _logger.LogInformation("Email FACTURA_DEVUELTA multi enviado. Produccion: {Codigo}, TO: {N} usuarios, CC: {C} contactos",
                codigoProduccion, toRecipients.Count, ccRecipients.Count);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al enviar email factura devuelta multiple. Produccion: {Codigo}", codigoProduccion);
            return false;
        }
    }

    /// <summary>
    /// Envia un email a multiples TO con CC y guarda un unico registro en el log.
    /// </summary>
    private async Task EnviarEmailMultipleConLogAsync(
        List<(string Email, string Nombre)> toRecipients,
        List<(string Email, string Nombre)> ccRecipients,
        string subject,
        string body,
        string tipoEmail,
        bool isHtml = true,
        int? idEntidadMedica = null,
        string? entidadReferencia = null,
        int? idReferencia = null)
    {
        var emailLog = new EmailLog
        {
            GuidRegistro      = Guid.NewGuid().ToString(),
            EmailOrigen       = _smtpSettings.FromEmail,
            NombreOrigen      = _smtpSettings.FromName,
            EmailDestino      = string.Join(", ", toRecipients.Select(r => r.Email)),
            NombreDestino     = string.Join(", ", toRecipients.Select(r => r.Nombre)),
            EmailCcLista      = ccRecipients.Count > 0 ? string.Join(", ", ccRecipients.Select(r => r.Email)) : null,
            NombreCcLista     = ccRecipients.Count > 0 ? string.Join(", ", ccRecipients.Select(r => r.Nombre)) : null,
            Asunto            = subject,
            TipoEmail         = tipoEmail,
            Contenido         = body,
            EsHtml            = isHtml ? 1 : 0,
            IdEntidadMedica   = idEntidadMedica,
            EntidadReferencia = entidadReferencia,
            IdReferencia      = idReferencia,
            ServidorSmtp      = $"{_smtpSettings.Host}:{_smtpSettings.Port}",
            Activo            = 1
        };

        try
        {
            using var client = new SmtpClient(_smtpSettings.Host, _smtpSettings.Port)
            {
                EnableSsl   = _smtpSettings.EnableSsl,
                Credentials = new NetworkCredential(_smtpSettings.UserName, _smtpSettings.Password)
            };

            var mailMessage = new MailMessage
            {
                From       = new MailAddress(_smtpSettings.FromEmail, _smtpSettings.FromName),
                Subject    = subject,
                Body       = body,
                IsBodyHtml = isHtml
            };

            foreach (var (email, _) in toRecipients)
                mailMessage.To.Add(email);

            foreach (var (email, _) in ccRecipients)
                mailMessage.CC.Add(email);

            await client.SendMailAsync(mailMessage);
            emailLog.Estado = "ENVIADO";
        }
        catch (Exception ex)
        {
            emailLog.Estado       = "ERROR";
            emailLog.MensajeError = ex.Message.Length > 4000 ? ex.Message[..4000] : ex.Message;
            try { await _emailLogRepository.CreateAsync(emailLog); } catch (Exception logEx) { _logger.LogError(logEx, "Error al guardar log de email fallido"); }
            throw;
        }

        try { await _emailLogRepository.CreateAsync(emailLog); }
        catch (Exception logEx) { _logger.LogError(logEx, "Error al guardar log de email enviado"); }
    }

    /// <summary>
    /// Envia un correo electronico notificando al usuario que su clave fue restablecida por un administrador.
    /// <modified>ADG Vladimir D - 2026-04-10 - Usar URL de portal segun tipo de usuario</modified>
    /// </summary>
    public async Task<bool> EnviarEmailResetClaveAsync(string email, string nombreUsuario, string loginUsuario, string nuevaClave, int? idUsuario, string tipoUsuario = "I")
    {
        var subject = "Clave Restablecida - Sistema de Honorarios Medicos";
        string body;

        try
        {
            var templatePath = ObtenerRutaPlantilla("ResetClave.html");

            if (!File.Exists(templatePath))
            {
                _logger.LogError("No se encontro la plantilla de email: {TemplatePath}", templatePath);
                return false;
            }

            body = await File.ReadAllTextAsync(templatePath);
            var urlSistema = tipoUsuario == "E"
                ? _configuration["AppSettings:UrlPortalCompaniaMedica"] ?? ""
                : _configuration["AppSettings:UrlPortalAdministrativo"] ?? "";

            body = body.Replace("{{NOMBRE_USUARIO}}", nombreUsuario)
                      .Replace("{{LOGIN_USUARIO}}", loginUsuario)
                      .Replace("{{NUEVA_CLAVE}}", nuevaClave)
                      .Replace("{{URL_SISTEMA}}", urlSistema)
                      .Replace("{{ANIO}}", DateTime.Now.Year.ToString());

            await EnviarEmailConLogAsync(
                toEmail: email,
                nombreDestino: nombreUsuario,
                subject: subject,
                body: body,
                tipoEmail: "RESET_CLAVE",
                isHtml: true,
                idUsuario: idUsuario,
                idEntidadMedica: null,
                entidadReferencia: "SHM_SEG_USUARIO",
                idReferencia: idUsuario);

            _logger.LogInformation("Email de reset de clave enviado a: {Email}, Usuario: {Login}", email, loginUsuario);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al enviar email de reset de clave a: {Email}, Usuario: {Login}", email, loginUsuario);
            return false;
        }
    }

    /// <summary>
    /// Envia un correo electronico de bienvenida al nuevo usuario con sus credenciales de acceso.
    /// <modified>ADG Vladimir D - 2026-04-10 - Usar URL de portal segun tipo de usuario</modified>
    /// </summary>
    public async Task<bool> EnviarEmailNuevoUsuarioAsync(string email, string nombreUsuario, string loginUsuario, string claveUsuario, int? idUsuario, string tipoUsuario = "I", string? razonSocial = null)
    {
        var subject = "Credenciales de Acceso - Sistema de Honorarios Medicos";
        string body;

        try
        {
            var templatePath = ObtenerRutaPlantilla("NuevoUsuario.html");

            if (!File.Exists(templatePath))
            {
                _logger.LogError("No se encontro la plantilla de email: {TemplatePath}", templatePath);
                return false;
            }

            body = await File.ReadAllTextAsync(templatePath);
            var urlSistema = tipoUsuario == "E"
                ? _configuration["AppSettings:UrlPortalCompaniaMedica"] ?? ""
                : _configuration["AppSettings:UrlPortalAdministrativo"] ?? "";

            var razonSocialBloque = !string.IsNullOrEmpty(razonSocial)
                ? $"<p style=\"margin: 0 0 20px 0; font-size: 14px; color: #777777;\"><i>{razonSocial}</i></p>"
                : "";

            var urlGuiaPrimerAccesoPortal = "";
            if (tipoUsuario == "E")
                urlGuiaPrimerAccesoPortal = $"{urlSistema}/archivos/manuales/guia_registro_usuario_compania_medica.pdf";

            body = body.Replace("{{NOMBRE_USUARIO}}", nombreUsuario)
                      .Replace("{{LOGIN_USUARIO}}", loginUsuario)
                      .Replace("{{CLAVE_USUARIO}}", claveUsuario)
                      .Replace("{{URL_SISTEMA}}", urlSistema)
                      .Replace("{{RAZON_SOCIAL_BLOQUE}}", razonSocialBloque)
                      .Replace("{{URL_GUIA_PRIMER_ACCESO_PORTAL}}", urlGuiaPrimerAccesoPortal)
                      .Replace("{{ANIO}}", DateTime.Now.Year.ToString());

            await EnviarEmailConLogAsync(
                toEmail: email,
                nombreDestino: nombreUsuario,
                subject: subject,
                body: body,
                tipoEmail: "NUEVO_USUARIO",
                isHtml: true,
                idUsuario: idUsuario,
                idEntidadMedica: null,
                entidadReferencia: "SHM_SEG_USUARIO",
                idReferencia: idUsuario);

            _logger.LogInformation("Email de nuevo usuario enviado a: {Email}, Usuario: {Login}", email, loginUsuario);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al enviar email de nuevo usuario a: {Email}, Usuario: {Login}", email, loginUsuario);
            return false;
        }
    }

    /// <summary>
    /// Envia un correo electronico notificando al siguiente aprobador que tiene una orden de pago pendiente.
    /// <modified>ADG Vladimir D - 2026-04-10 - Usar URL del portal administrativo</modified>
    /// </summary>
    public async Task<bool> EnviarEmailNotificacionAprobacionAsync(
        string email,
        string nombreAprobador,
        string numeroOrdenPago,
        DateTime? fechaGeneracion,
        decimal? montoTotal,
        string nombrePerfil,
        int idOrdenPago)
    {
        var subject = $"Orden de Pago {numeroOrdenPago} - Pendiente de Aprobacion";
        string body;

        try
        {
            var templatePath = ObtenerRutaPlantilla("NotificacionAprobacion.html");

            if (!File.Exists(templatePath))
            {
                _logger.LogError("No se encontro la plantilla de email: {TemplatePath}", templatePath);
                return false;
            }

            body = await File.ReadAllTextAsync(templatePath);

            body = body.Replace("{{NOMBRE_USUARIO}}", nombreAprobador)
                      .Replace("{{NUMERO_ORDEN_PAGO}}", numeroOrdenPago ?? "-")
                      .Replace("{{FECHA_GENERACION}}", fechaGeneracion?.ToString("dd/MM/yyyy") ?? "-")
                      .Replace("{{MONTO_TOTAL}}", montoTotal?.ToString("N2") ?? "0.00")
                      .Replace("{{NOMBRE_PERFIL}}", nombrePerfil ?? "-")
                      .Replace("{{URL_SISTEMA}}", _configuration["AppSettings:UrlPortalAdministrativo"] ?? "")
                      .Replace("{{ANIO}}", DateTime.Now.Year.ToString());

            await EnviarEmailConLogAsync(
                toEmail: email,
                nombreDestino: nombreAprobador,
                subject: subject,
                body: body,
                tipoEmail: "NOTIFICACION_APROBACION",
                isHtml: true,
                idUsuario: null,
                idEntidadMedica: null,
                entidadReferencia: "SHM_ORDEN_PAGO",
                idReferencia: idOrdenPago);

            _logger.LogInformation("Email de notificacion de aprobacion enviado a: {Email}, OrdenPago: {NumeroOP}, Perfil: {Perfil}",
                email, numeroOrdenPago, nombrePerfil);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al enviar email de notificacion de aprobacion a: {Email}, OrdenPago: {NumeroOP}",
                email, numeroOrdenPago);
            return false;
        }
    }

    /// <summary>
    /// Envia un correo electronico al creador de la orden de pago notificando que fue rechazada.
    /// </summary>
    public async Task<bool> EnviarEmailNotificacionRechazoAsync(
        string email,
        string nombreCreador,
        string numeroOrdenPago,
        DateTime? fechaGeneracion,
        decimal? montoTotal,
        string perfilRechazo,
        string nombreAprobador,
        string? comentario,
        int idOrdenPago)
    {
        var subject = $"Orden de Pago {numeroOrdenPago} - Rechazada";
        string body;

        try
        {
            var templatePath = ObtenerRutaPlantilla("NotificacionRechazo.html");

            if (!File.Exists(templatePath))
            {
                _logger.LogError("No se encontro la plantilla de email: {TemplatePath}", templatePath);
                return false;
            }

            body = await File.ReadAllTextAsync(templatePath);

            var bloqueComentario = string.IsNullOrWhiteSpace(comentario)
                ? ""
                : $"""
                    <div style="background-color: #fdf2f3; border-left: 4px solid #dc3545; padding: 15px; margin: 20px 0; border-radius: 0 5px 5px 0;">
                        <p style="margin: 0 0 6px 0; font-weight: 600; color: #a71c2a; font-size: 14px;">Motivo del rechazo:</p>
                        <p style="margin: 0; color: #555555; font-size: 14px;">{System.Net.WebUtility.HtmlEncode(comentario)}</p>
                    </div>
                    """;

            body = body.Replace("{{NOMBRE_USUARIO}}", nombreCreador)
                      .Replace("{{NUMERO_ORDEN_PAGO}}", numeroOrdenPago ?? "-")
                      .Replace("{{FECHA_GENERACION}}", fechaGeneracion?.ToString("dd/MM/yyyy") ?? "-")
                      .Replace("{{MONTO_TOTAL}}", montoTotal?.ToString("N2") ?? "0.00")
                      .Replace("{{PERFIL_RECHAZO}}", perfilRechazo ?? "-")
                      .Replace("{{NOMBRE_APROBADOR}}", nombreAprobador ?? "-")
                      .Replace("{{BLOQUE_COMENTARIO}}", bloqueComentario)
                      .Replace("{{URL_SISTEMA}}", _configuration["AppSettings:UrlPortalAdministrativo"] ?? "")
                      .Replace("{{FECHA_ENVIO}}", DateTime.Now.ToString("dd/MM/yyyy HH:mm"))
                      .Replace("{{ANIO}}", DateTime.Now.Year.ToString());

            await EnviarEmailConLogAsync(
                toEmail: email,
                nombreDestino: nombreCreador,
                subject: subject,
                body: body,
                tipoEmail: "NOTIFICACION_RECHAZO",
                isHtml: true,
                idUsuario: null,
                idEntidadMedica: null,
                entidadReferencia: "SHM_ORDEN_PAGO",
                idReferencia: idOrdenPago);

            _logger.LogInformation("Email de rechazo enviado a: {Email}, OrdenPago: {NumeroOP}", email, numeroOrdenPago);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al enviar email de rechazo a: {Email}, OrdenPago: {NumeroOP}", email, numeroOrdenPago);
            return false;
        }
    }

    /// <summary>
    /// Envia un correo electronico al area de Tesoreria notificando que una orden de pago fue completamente aprobada.
    /// </summary>
    public async Task<bool> EnviarEmailNotificacionTesoreriaAsync(
        string email,
        string numeroOrdenPago,
        string nombreSede,
        string nombreBanco,
        DateTime? fechaGeneracion,
        decimal? montoTotal,
        string tablaAprobadoresHtml,
        int idOrdenPago)
    {
        var subject = $"Orden de Pago {numeroOrdenPago} - Aprobada y Lista para Procesamiento";
        string body;

        try
        {
            var templatePath = ObtenerRutaPlantilla("NotificacionTesoreria.html");

            if (!File.Exists(templatePath))
            {
                _logger.LogError("No se encontro la plantilla de email: {TemplatePath}", templatePath);
                return false;
            }

            body = await File.ReadAllTextAsync(templatePath);

            body = body.Replace("{{NUMERO_ORDEN_PAGO}}", numeroOrdenPago ?? "-")
                      .Replace("{{NOMBRE_SEDE}}", nombreSede ?? "-")
                      .Replace("{{NOMBRE_BANCO}}", nombreBanco ?? "-")
                      .Replace("{{FECHA_GENERACION}}", fechaGeneracion?.ToString("dd/MM/yyyy") ?? "-")
                      .Replace("{{MONTO_TOTAL}}", montoTotal?.ToString("N2") ?? "0.00")
                      .Replace("{{TABLA_APROBADORES}}", tablaAprobadoresHtml)
                      .Replace("{{URL_SISTEMA}}", _configuration["AppSettings:UrlPortalAdministrativo"] ?? "")
                      .Replace("{{FECHA_ENVIO}}", DateTime.Now.ToString("dd/MM/yyyy HH:mm"))
                      .Replace("{{ANIO}}", DateTime.Now.Year.ToString());

            await EnviarEmailConLogAsync(
                toEmail: email,
                nombreDestino: "Tesorería",
                subject: subject,
                body: body,
                tipoEmail: "NOTIFICACION_TESORERIA",
                isHtml: true,
                idUsuario: null,
                idEntidadMedica: null,
                entidadReferencia: "SHM_ORDEN_PAGO",
                idReferencia: idOrdenPago);

            _logger.LogInformation("Email de notificacion a Tesoreria enviado a: {Email}, OrdenPago: {NumeroOP}",
                email, numeroOrdenPago);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al enviar email de notificacion a Tesoreria: {Email}, OrdenPago: {NumeroOP}",
                email, numeroOrdenPago);
            return false;
        }
    }

    /// <summary>
    /// Avisa a una compania medica que una o varias de sus facturas fueron pagadas.
    /// Un solo correo con un bloque por comprobante y un solo registro de log.
    ///
    /// <author>ADG Antonio</author>
    /// <created>2026-11-20</created>
    /// </summary>
    public async Task<bool> EnviarEmailPagoFacturaAsync(
        List<(string Email, string Nombre)> toRecipients,
        List<(string Email, string Nombre)> ccRecipients,
        string razonSocial,
        string? ruc,
        List<SHM.AppDomain.DTOs.PagoSincronizacion.PagoPendienteNotificarDto> facturas,
        int idEntidadMedica)
    {
        if (toRecipients.Count == 0 || facturas.Count == 0) return false;

        var subject = facturas.Count == 1
            ? $"Pago de factura {EtiquetaComprobante(facturas[0], incluirTipo: false)}"
            : $"Pago de {facturas.Count} facturas - {razonSocial}";

        try
        {
            var templatePath = ObtenerRutaPlantilla("PagoFactura.html");
            if (!File.Exists(templatePath))
            {
                _logger.LogError("No se encontro la plantilla de email: {TemplatePath}", templatePath);
                return false;
            }

            var plural = facturas.Count > 1;
            var body = await File.ReadAllTextAsync(templatePath);
            body = body.Replace("{{TITULO}}", plural ? "Pago de Facturas Realizado" : "Pago de Factura Realizado")
                       .Replace("{{NOMBRE_DESTINATARIO}}", WebUtility.HtmlEncode(razonSocial))
                       .Replace("{{INTRO}}", plural
                           ? "Le informamos que se ha realizado el pago de los siguientes comprobantes"
                           : "Le informamos que se ha realizado el pago del siguiente comprobante")
                       .Replace("{{RUC_TEXTO}}", string.IsNullOrWhiteSpace(ruc) ? "" : $" (RUC <strong>{WebUtility.HtmlEncode(ruc)}</strong>)")
                       .Replace("{{COMPROBANTES}}", string.Concat(facturas.Select(ConstruirBloquePago)))
                       .Replace("{{TOTAL}}", ConstruirTotalPagado(facturas))
                       .Replace("{{URL_SISTEMA}}", _configuration["AppSettings:UrlPortalCompaniaMedica"] ?? "")
                       .Replace("{{ANIO}}", DateTime.Now.Year.ToString());

            await EnviarEmailMultipleConLogAsync(
                toRecipients, ccRecipients, subject, body,
                tipoEmail: "PAGO_FACTURA",
                idEntidadMedica: idEntidadMedica,
                entidadReferencia: "SHM_ENTIDAD_MEDICA",
                idReferencia: idEntidadMedica);

            _logger.LogInformation("Email PAGO_FACTURA enviado. Entidad: {IdEntidad}, Facturas: {N}, TO: {To}, CC: {Cc}",
                idEntidadMedica, facturas.Count, toRecipients.Count, ccRecipients.Count);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al enviar email de pago de factura. Entidad: {IdEntidad}", idEntidadMedica);
            return false;
        }
    }

    /// <summary>
    /// Envia un aviso simple a una lista de correos (por ejemplo, la falla de un proceso automatico).
    /// </summary>
    public async Task<bool> EnviarEmailAlertaProcesoAsync(List<string> destinatarios, string asunto, string mensaje)
    {
        var to = destinatarios
            .Where(d => !string.IsNullOrWhiteSpace(d))
            .Select(d => (Email: d.Trim(), Nombre: d.Trim()))
            .ToList();
        if (to.Count == 0) return false;

        try
        {
            var body = "<div style=\"font-family: 'Segoe UI', Arial, sans-serif; font-size: 14px; color: #333333;\">" +
                       "<h3 style=\"color: #5d1665; margin: 0 0 12px 0;\">Sistema de Honorarios Médicos</h3>" +
                       $"<p style=\"margin: 0 0 12px 0;\">{WebUtility.HtmlEncode(mensaje).Replace("\n", "<br>")}</p>" +
                       $"<p style=\"margin: 0; color: #888888; font-size: 12px;\">Aviso automático - {DateTime.Now:dd/MM/yyyy HH:mm}</p>" +
                       "</div>";

            await EnviarEmailMultipleConLogAsync(
                to, new List<(string Email, string Nombre)>(), asunto, body,
                tipoEmail: "ALERTA_PROCESO");
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al enviar el aviso del proceso: {Asunto}", asunto);
            return false;
        }
    }

    private static string TipoComprobanteTexto(string? tipo) => tipo?.Trim() switch
    {
        "1" => "Factura",
        "22" => "Recibo por honorarios",
        _ => "Comprobante"
    };

    private static string EtiquetaComprobante(SHM.AppDomain.DTOs.PagoSincronizacion.PagoPendienteNotificarDto f, bool incluirTipo)
    {
        var numero = (f.Numero ?? string.Empty).Trim();
        if (numero.Length > 0) numero = numero.TrimStart('0').PadLeft(7, '0');
        var serieNumero = $"{f.Serie?.Trim()}-{numero}";
        return incluirTipo ? $"{TipoComprobanteTexto(f.TipoComprobante)} {serieNumero}" : serieNumero;
    }

    private static string SimboloMoneda(string? moneda) => moneda?.Trim().ToUpperInvariant() == "USD" ? "US$" : "S/";

    private static string Monto(decimal valor, string? moneda)
        => $"{SimboloMoneda(moneda)} {valor.ToString("N2", System.Globalization.CultureInfo.InvariantCulture)}";

    private static string FilaPago(string etiqueta, string valor, bool negrita = false)
        => "<tr><td style=\"padding: 8px 15px; color: #777; width: 46%; border-bottom: 1px solid #f0f0f0;\">" + WebUtility.HtmlEncode(etiqueta) + "</td>" +
           "<td style=\"padding: 8px 15px; border-bottom: 1px solid #f0f0f0;" + (negrita ? " font-weight: 600;" : "") + "\">" + WebUtility.HtmlEncode(valor) + "</td></tr>";

    /// <summary>
    /// Bloque HTML de una factura pagada. Solo muestra los datos que tiene (nada en blanco).
    /// </summary>
    private static string ConstruirBloquePago(SHM.AppDomain.DTOs.PagoSincronizacion.PagoPendienteNotificarDto f)
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        var esRecibo = f.TipoComprobante?.Trim() == "22";
        var sb = new System.Text.StringBuilder();

        sb.Append("<div style=\"border: 1px solid #e8e0ea; border-radius: 8px; overflow: hidden; margin: 0 0 18px 0;\">");
        sb.Append("<div style=\"background-color: #f8f4f9; padding: 10px 15px; border-bottom: 1px solid #e8e0ea;\">");
        sb.Append("<table style=\"width:100%; border-collapse: collapse;\"><tr>");
        sb.Append("<td style=\"font-weight: 700; color: #5d1665; font-size: 15px;\">").Append(WebUtility.HtmlEncode(EtiquetaComprobante(f, incluirTipo: true))).Append("</td>");
        sb.Append("<td style=\"text-align: right;\"><span style=\"background-color: #28a745; color: #ffffff; font-size: 11px; font-weight: 700; padding: 3px 10px; border-radius: 10px;\">PAGADA</span></td>");
        sb.Append("</tr></table></div>");
        sb.Append("<table style=\"width: 100%; border-collapse: collapse; font-size: 14px;\">");

        if (f.FechaEmision.HasValue) sb.Append(FilaPago("Fecha de emisión", f.FechaEmision.Value.ToString("dd/MM/yyyy", inv)));

        var produccion = string.Join(" · ", new[] { f.NumeroProduccion, f.NombreSede }.Where(s => !string.IsNullOrWhiteSpace(s)));
        if (produccion.Length > 0) sb.Append(FilaPago("Producción", produccion));

        if (f.MtoSubtotal.HasValue) sb.Append(FilaPago("Subtotal", Monto(f.MtoSubtotal.Value, f.Moneda)));
        if (!esRecibo && f.MtoIgv.HasValue && f.MtoIgv.Value != 0) sb.Append(FilaPago("IGV", Monto(f.MtoIgv.Value, f.Moneda)));
        if (esRecibo && f.MtoRenta.HasValue && f.MtoRenta.Value != 0) sb.Append(FilaPago("Retención de renta", Monto(f.MtoRenta.Value, f.Moneda)));
        if (f.MtoTotal.HasValue) sb.Append(FilaPago("Importe total", Monto(f.MtoTotal.Value, f.Moneda), negrita: true));

        if (f.MtoDetraccion.HasValue && f.MtoDetraccion.Value != 0)
        {
            var porc = f.PorcDetraccion.HasValue && f.PorcDetraccion.Value != 0
                ? $" ({f.PorcDetraccion.Value.ToString("0.##", inv)}%)" : "";
            sb.Append(FilaPago("Detracción" + porc, Monto(f.MtoDetraccion.Value, f.Moneda)));
        }

        if (f.PagoFecha.HasValue) sb.Append(FilaPago("Fecha de pago", f.PagoFecha.Value.ToString("dd/MM/yyyy", inv)));

        var bancoCuenta = string.Join(" · ", new[] { f.PagoBanco, f.PagoCuentaDeposito }.Where(s => !string.IsNullOrWhiteSpace(s)));
        if (bancoCuenta.Length > 0) sb.Append(FilaPago("Banco / Cuenta de depósito", bancoCuenta));

        if (!string.IsNullOrWhiteSpace(f.PagoNumeroOperacion)) sb.Append(FilaPago("N° de operación", f.PagoNumeroOperacion!.Trim()));

        if (f.PagoMontoPagado.HasValue)
        {
            sb.Append("<tr><td style=\"padding: 10px 15px; color: #155724; font-weight: 700; background-color: #eaf6ec;\">Monto pagado</td>");
            sb.Append("<td style=\"padding: 10px 15px; color: #155724; font-weight: 700; background-color: #eaf6ec;\">")
              .Append(WebUtility.HtmlEncode(Monto(f.PagoMontoPagado.Value, f.Moneda))).Append("</td></tr>");
        }

        sb.Append("</table></div>");
        return sb.ToString();
    }

    /// <summary>
    /// Total pagado (solo si hay mas de un comprobante), un total por moneda.
    /// </summary>
    private static string ConstruirTotalPagado(List<SHM.AppDomain.DTOs.PagoSincronizacion.PagoPendienteNotificarDto> facturas)
    {
        if (facturas.Count < 2) return string.Empty;

        var porMoneda = facturas
            .Where(f => f.PagoMontoPagado.HasValue)
            .GroupBy(f => SimboloMoneda(f.Moneda))
            .Select(g => (Simbolo: g.Key, Total: g.Sum(f => f.PagoMontoPagado!.Value), Cantidad: g.Count()))
            .ToList();
        if (porMoneda.Count == 0) return string.Empty;

        var sb = new System.Text.StringBuilder();
        sb.Append("<table style=\"width: 100%; border-collapse: collapse; margin: 5px 0 20px 0;\">");
        foreach (var (simbolo, total, cantidad) in porMoneda)
        {
            sb.Append("<tr><td style=\"padding: 12px 15px; background-color: #5d1665; color: #ffffff; font-weight: 600; border-radius: 8px 0 0 8px;\">")
              .Append($"Total pagado ({cantidad} comprobante{(cantidad > 1 ? "s" : "")})</td>")
              .Append("<td style=\"padding: 12px 15px; background-color: #5d1665; color: #ffffff; font-weight: 700; text-align: right; border-radius: 0 8px 8px 0;\">")
              .Append(WebUtility.HtmlEncode($"{simbolo} {total.ToString("N2", System.Globalization.CultureInfo.InvariantCulture)}"))
              .Append("</td></tr>");
        }
        sb.Append("</table>");
        return sb.ToString();
    }

    /// <summary>
    /// Obtiene la ruta completa de una plantilla HTML, buscando primero en el directorio actual
    /// (desarrollo) y luego en el directorio base de la aplicacion (publicado).
    /// </summary>
    private static string ObtenerRutaPlantilla(string nombreArchivo)
    {
        // Buscar primero en el directorio actual (desarrollo)
        var rutaDesarrollo = Path.Combine(
            Directory.GetCurrentDirectory(),
            "wwwroot", "archivos", "plantillas_html", nombreArchivo);

        if (File.Exists(rutaDesarrollo))
            return rutaDesarrollo;

        // Buscar en el directorio base de la aplicacion (publicado)
        return Path.Combine(
            System.AppDomain.CurrentDomain.BaseDirectory,
            "wwwroot", "archivos", "plantillas_html", nombreArchivo);
    }

    private static string GenerarPlantillaRecuperacion(string nombreUsuario, string resetUrl)
    {
        return $@"
<!DOCTYPE html>
<html>
<head>
    <meta charset='utf-8'>
    <meta name='viewport' content='width=device-width, initial-scale=1.0'>
</head>
<body style='font-family: Arial, sans-serif; line-height: 1.6; color: #333; max-width: 600px; margin: 0 auto; padding: 20px;'>
    <div style='background: linear-gradient(135deg, #5a1160 0%, #f26522 100%); padding: 30px; text-align: center; border-radius: 10px 10px 0 0;'>
        <h1 style='color: white; margin: 0; font-size: 24px;'>Portal de Honorarios Médicos</h1>
    </div>

    <div style='background: #ffffff; padding: 30px; border: 1px solid #e0e0e0; border-top: none; border-radius: 0 0 10px 10px;'>
        <h2 style='color: #333; margin-top: 0;'>Recuperación de Contraseña</h2>

        <p>Hola <strong>{nombreUsuario}</strong>,</p>

        <p>Hemos recibido una solicitud para restablecer la contraseña de tu cuenta en el Portal de Honorarios Médicos.</p>

        <p>Haz clic en el siguiente botón para crear una nueva contraseña:</p>

        <div style='text-align: center; margin: 30px 0;'>
            <a href='{resetUrl}' style='background: linear-gradient(135deg, #5a1160 0%, #f26522 100%); color: white; padding: 15px 30px; text-decoration: none; border-radius: 5px; font-weight: bold; display: inline-block;'>
                Restablecer Contraseña
            </a>
        </div>

        <p style='color: #666; font-size: 14px;'>
            <strong>Importante:</strong> Este enlace expirará en <strong>1 hora</strong> por motivos de seguridad.
        </p>

        <p style='color: #666; font-size: 14px;'>
            Si no solicitaste restablecer tu contraseña, puedes ignorar este correo. Tu cuenta permanecerá segura.
        </p>

        <hr style='border: none; border-top: 1px solid #e0e0e0; margin: 30px 0;'>

        <p style='color: #999; font-size: 12px; text-align: center;'>
            Si el botón no funciona, copia y pega el siguiente enlace en tu navegador:<br>
            <a href='{resetUrl}' style='color: #5a1160; word-break: break-all;'>{resetUrl}</a>
        </p>

        <p style='color: #999; font-size: 12px; text-align: center; margin-top: 20px;'>
            Este es un correo automático, por favor no respondas a este mensaje.
        </p>
    </div>
</body>
</html>";
    }
}
