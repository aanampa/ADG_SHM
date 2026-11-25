using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SHM.AppDomain.Interfaces.Services;

namespace SHM.AppWebHonorarioMedico.Controllers;

/// <summary>
/// Envia a las companias cargadas masivamente un correo de bienvenida con un enlace para crear su contrasena.
/// Flujo: listar los usuarios que aun no activaron su acceso, seleccionar y enviar por tandas.
/// Los reintentos usan la misma accion de tanda con los usuarios que fallaron.
///
/// <author>ADG Antonio</author>
/// <created>2026-11-22</created>
/// </summary>
[Authorize]
public class EnvioAccesoController : Controller
{
    private const int MaxUsuariosPorTanda = 10;

    private readonly ILogger<EnvioAccesoController> _logger;
    private readonly IEnvioAccesoService _envioAccesoService;

    public EnvioAccesoController(
        ILogger<EnvioAccesoController> logger,
        IEnvioAccesoService envioAccesoService)
    {
        _logger = logger;
        _envioAccesoService = envioAccesoService;
    }

    public IActionResult Index()
    {
        var (instancia, demo) = _envioAccesoService.GetInfoAmbiente();
        ViewBag.MaxPorTanda = MaxUsuariosPorTanda;
        ViewBag.EsPruebas = _envioAccesoService.EsAmbientePruebas;
        ViewBag.Instancia = instancia;
        ViewBag.CorreosDemo = demo;
        return View();
    }

    /// <summary>
    /// Usuarios creados por carga masiva que aun no crearon su contrasena, con su estado de envio.
    /// Filtros opcionales: fecha de creacion y texto.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Listar(DateTime? desde, DateTime? hasta, string? texto)
    {
        try
        {
            var lista = await _envioAccesoService.GetPendientesAsync(desde, hasta, texto);
            var activados = await _envioAccesoService.GetActivadosAsync();

            return Json(new
            {
                success = true,
                activados,
                filas = lista.Select(a => new
                {
                    guid = a.GuidUsuario,
                    ruc = a.Login,
                    razonSocial = a.RazonSocial,
                    correo = a.Email,
                    estado = a.Estado,
                    fechaCarga = a.FechaCreacion.ToString("dd/MM/yyyy"),
                    detalle = DetalleEstado(a)
                })
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al listar los accesos pendientes de enviar");
            return Json(new { success = false, message = "No se pudo obtener la lista. Verifique que el parche patch_20261122_envio_accesos.sql esté aplicado." });
        }
    }

    /// <summary>
    /// Envia el acceso a una tanda de usuarios (hasta 10), uno por uno, y devuelve el resultado de cada uno.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EnviarTanda([FromBody] EnviarTandaAccesoRequest request)
    {
        try
        {
            var idAdministrador = GetCurrentUserId();
            if (idAdministrador == 0)
                return Json(new { success = false, message = "Usuario no autenticado" });

            if (request?.Guids == null || request.Guids.Count == 0)
                return Json(new { success = false, message = "No hay usuarios para enviar." });

            if (request.Guids.Count > MaxUsuariosPorTanda)
                return Json(new { success = false, message = $"Máximo {MaxUsuariosPorTanda} usuarios por tanda." });

            var resultados = await _envioAccesoService.EnviarTandaAsync(request.Guids, idAdministrador);

            return Json(new
            {
                success = true,
                resultados = resultados.Select(r => new
                {
                    guid = r.GuidUsuario,
                    ruc = r.Login,
                    razonSocial = r.RazonSocial,
                    correo = r.Email,
                    estado = r.Estado,
                    detalle = r.Detalle,
                    vence = r.FechaVence?.ToString("dd/MM/yyyy")
                })
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al enviar una tanda de accesos");
            return Json(new { success = false, message = "Error inesperado al enviar la tanda." });
        }
    }

    private static string DetalleEstado(SHM.AppDomain.DTOs.EnvioAcceso.AccesoPendienteDto a) => a.Estado switch
    {
        SHM.AppDomain.DTOs.EnvioAcceso.EstadoAcceso.SinCorreo => "No tiene correo registrado. Corríjalo en Usuarios Externos",
        SHM.AppDomain.DTOs.EnvioAcceso.EstadoAcceso.Enviado => $"Enviado el {a.FechaEnvioBienvenida:dd/MM/yyyy} · el enlace vence el {a.FechaExpiracionToken:dd/MM/yyyy}",
        SHM.AppDomain.DTOs.EnvioAcceso.EstadoAcceso.Vencido => $"Enviado el {a.FechaEnvioBienvenida:dd/MM/yyyy} · el enlace ya no sirve (venció o fue reemplazado)",
        _ => string.Empty
    };

    private int GetCurrentUserId()
    {
        var userIdClaim = User.FindFirstValue("IdUsuario");
        return int.TryParse(userIdClaim, out var idUsuario) ? idUsuario : 0;
    }
}

public class EnviarTandaAccesoRequest
{
    public List<string> Guids { get; set; } = new();
}
