using SHM.AppDomain.DTOs.PagoSincronizacion;
using SHM.AppDomain.Constants;
using Microsoft.Extensions.Logging;
using SHM.AppDomain.Interfaces.Repositories;
using SHM.AppDomain.Interfaces.Services;

namespace SHM.AppApplication.Services;

/// <summary>
/// Aviso de pago de una factura a la compania medica, a pedido de un usuario.
/// Mismo correo y mismos destinatarios que el proceso automatico. Deja la marca PAGO_FECHA_NOTIFICACION
/// (los dos caminos significan lo mismo: "a esta factura ya se le aviso") y la bitacora con el usuario.
/// Funciona aunque el aviso automatico este apagado (SINCRONIZACION_PAGOS_AVISO_ACTIVO).
///
/// <author>ADG Antonio</author>
/// <created>2026-11-21</created>
/// </summary>
public class AvisoPagoService : IAvisoPagoService
{
    private readonly IPagoSincronizacionRepository _repository;
    private readonly IProduccionRepository _produccionRepository;
    private readonly IUsuarioRepository _usuarioRepository;
    private readonly IEntidadContactoRepository _contactoRepository;
    private readonly IEmailService _emailService;
    private readonly IPagoBitacoraService _pagoBitacora;
    private readonly IProduccionPagoRepository _pagoRepository;
    private readonly ILogger<AvisoPagoService> _logger;

    public AvisoPagoService(
        IPagoSincronizacionRepository repository,
        IProduccionRepository produccionRepository,
        IUsuarioRepository usuarioRepository,
        IEntidadContactoRepository contactoRepository,
        IEmailService emailService,
        IPagoBitacoraService pagoBitacora,
        IProduccionPagoRepository pagoRepository,
        ILogger<AvisoPagoService> logger)
    {
        _pagoRepository = pagoRepository;
        _repository = repository;
        _produccionRepository = produccionRepository;
        _usuarioRepository = usuarioRepository;
        _contactoRepository = contactoRepository;
        _emailService = emailService;
        _pagoBitacora = pagoBitacora;
        _logger = logger;
    }

    public async Task<(List<(string Email, string Nombre)> To, List<(string Email, string Nombre)> Cc)>
        ConstruirDestinatariosAsync(int idEntidadMedica)
    {
        var usuarios = await _usuarioRepository.GetByIdEntidadMedicaAsync(idEntidadMedica);
        var contactos = await _contactoRepository.GetByEntidadMedicaAsync(idEntidadMedica, soloActivos: true);

        var to = usuarios
            .Where(u => u.Activo == 1 && !string.IsNullOrWhiteSpace(u.Email))
            .Select(u => (Email: u.Email!.Trim(), Nombre: $"{u.Nombres} {u.ApellidoPaterno}".Trim()))
            .GroupBy(x => x.Email, StringComparer.OrdinalIgnoreCase).Select(g => g.First())
            .ToList();

        var correosTo = to.Select(t => t.Email).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var cc = contactos
            .Where(c => !string.IsNullOrWhiteSpace(c.Email))
            .Select(c => (Email: c.Email!.Trim(), Nombre: $"{c.Nombres} {c.ApellidoPaterno}".Trim()))
            .Where(x => !correosTo.Contains(x.Email))
            .GroupBy(x => x.Email, StringComparer.OrdinalIgnoreCase).Select(g => g.First())
            .ToList();

        return (to, cc);
    }

    public async Task AgregarDetalleAsync(List<PagoPendienteNotificarDto> facturas)
    {
        var ids = facturas.Select(f => f.IdProduccion).ToList();
        var detalles = (await _pagoRepository.GetDetallesPagoAsync(ids)).ToDictionary(d => d.IdProduccion);
        if (detalles.Count == 0) return;

        var descuentos = (await _pagoRepository.GetDescuentosPorLoteAsync(detalles.Keys)).ToLookup(d => d.IdProduccion);

        foreach (var factura in facturas)
        {
            if (!detalles.TryGetValue(factura.IdProduccion, out var detalle)) continue;
            detalle.Descuentos = descuentos[factura.IdProduccion].ToList();
            factura.Detalle = detalle;
        }
    }

    public async Task<AvisoPagoInfoDto?> GetInfoAsync(int idProduccion)
    {
        var produccion = await _produccionRepository.GetByIdAsync(idProduccion);
        if (produccion == null || produccion.Activo != 1) return null;

        var info = new AvisoPagoInfoDto
        {
            Pagada = EstadoPagoSap.EsPagado(produccion.PagoEstado),
            Serie = produccion.Serie,
            Numero = produccion.Numero
        };

        if (!info.Pagada) return info;

        info.FechaAviso = await _repository.GetFechaNotificacionAsync(idProduccion);

        if (produccion.IdEntidadMedica > 0)
        {
            var (to, cc) = await ConstruirDestinatariosAsync(produccion.IdEntidadMedica);
            info.Destinatarios = to.Select(t => t.Email).ToList();
            info.EnCopia = cc.Select(c => c.Email).ToList();
        }

        return info;
    }

    public async Task<AvisoPagoResultadoDto> EnviarAsync(int idProduccion, int idUsuario, bool reenviar)
    {
        var info = await GetInfoAsync(idProduccion);
        if (info == null)
            return Falla("No se encontró la factura.");
        if (!info.Pagada)
            return Falla("La factura aún no figura como pagada.");
        if (info.FechaAviso.HasValue && !reenviar)
            return Falla($"Ya se avisó el pago el {info.FechaAviso.Value:dd/MM/yyyy HH:mm}.");
        if (info.Destinatarios.Count == 0)
            return Falla("La compañía no tiene usuarios activos con correo. Registre un correo para poder avisar.");

        var datos = (await _repository.GetDatosPagoAsync(new[] { idProduccion })).FirstOrDefault();
        if (datos == null)
            return Falla("No se encontraron los datos del pago de la factura.");

        var (to, cc) = await ConstruirDestinatariosAsync(datos.IdEntidadMedica);
        await AgregarDetalleAsync(new List<PagoPendienteNotificarDto> { datos });

        var enviado = await _emailService.EnviarEmailPagoFacturaAsync(
            to, cc, datos.RazonSocial ?? string.Empty, datos.Ruc, new List<PagoPendienteNotificarDto> { datos },
            datos.IdEntidadMedica);

        if (!enviado)
            return Falla("No se pudo enviar el correo. Revise el log o el registro de correos e intente nuevamente.");

        await _pagoBitacora.RegistrarAvisoPagoAsync(idProduccion, idUsuario);

        try
        {
            await _repository.MarcarNotificadasAsync(new[] { idProduccion });
        }
        catch (Exception ex)
        {
            // El correo ya salio: si no se marca, el proceso automatico podria repetirlo
            _logger.LogError(ex, "Aviso manual de pago: el correo se envio pero no se pudo marcar como avisado. IdProduccion {IdProduccion}", idProduccion);
        }

        _logger.LogInformation("Aviso manual de pago enviado. IdProduccion {IdProduccion}, usuario {IdUsuario}, para {Para} destinatario(s), reenvio {Reenvio}",
            idProduccion, idUsuario, to.Count, info.FechaAviso.HasValue);

        return new AvisoPagoResultadoDto
        {
            Exito = true,
            Mensaje = $"Aviso de pago enviado a {to.Count + cc.Count} destinatario(s)."
        };
    }

    private static AvisoPagoResultadoDto Falla(string mensaje) => new() { Exito = false, Mensaje = mensaje };
}
