using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SHM.AppDomain.Interfaces.Services;

namespace SHM.AppWebHonorarioMedico.Controllers;

/// <summary>
/// Sincroniza con SAP las cuentas bancarias de las companias medicas que no tienen ninguna cuenta activa.
/// Flujo: ver el estado del catalogo de bancos, listar las companias pendientes y sincronizar por tandas.
/// Los reintentos usan la misma accion de tanda con las companias que fallaron.
///
/// <author>ADG Antonio</author>
/// <created>2026-11-22</created>
/// </summary>
[Authorize]
public class SincronizarCuentasController : Controller
{
    private const int MaxCompaniasPorTanda = 10;

    private readonly ILogger<SincronizarCuentasController> _logger;
    private readonly ISincronizacionCuentasService _sincronizacionCuentasService;

    public SincronizarCuentasController(
        ILogger<SincronizarCuentasController> logger,
        ISincronizacionCuentasService sincronizacionCuentasService)
    {
        _logger = logger;
        _sincronizacionCuentasService = sincronizacionCuentasService;
    }

    public IActionResult Index()
    {
        ViewBag.MaxPorTanda = MaxCompaniasPorTanda;
        return View();
    }

    /// <summary>
    /// Estado del catalogo de bancos (SHM_BANCO): la pantalla muestra un aviso y, si esta vacio, bloquea la sincronizacion.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> EstadoCatalogo()
    {
        try
        {
            var estado = await _sincronizacionCuentasService.GetEstadoCatalogoAsync();
            return Json(new { success = true, cantidadBancos = estado.CantidadBancos, vacio = estado.Vacio });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al consultar el estado del catalogo de bancos");
            return Json(new { success = false, message = "No se pudo consultar el catálogo de bancos." });
        }
    }

    /// <summary>
    /// Companias activas, con codigo de acreedor y sin ninguna cuenta bancaria activa.
    /// Filtros opcionales: fecha de creacion (carga) y texto.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Listar(DateTime? desde, DateTime? hasta, string? texto)
    {
        try
        {
            var lista = await _sincronizacionCuentasService.GetPendientesAsync(desde, hasta, texto);
            return Json(new
            {
                success = true,
                filas = lista.Select(p => new
                {
                    guid = p.GuidRegistro,
                    ruc = p.Ruc,
                    razonSocial = p.RazonSocial,
                    codigoAcreedor = p.CodigoAcreedor,
                    fechaCarga = p.FechaCreacion.ToString("dd/MM/yyyy")
                })
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al listar las companias sin cuenta bancaria");
            return Json(new { success = false, message = "No se pudo obtener la lista de compañías." });
        }
    }

    /// <summary>
    /// Sincroniza una tanda de companias (hasta 10), una por una, y devuelve el resultado de cada una.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SincronizarTanda([FromBody] SincronizarTandaRequest request)
    {
        try
        {
            var idUsuario = GetCurrentUserId();
            if (idUsuario == 0)
                return Json(new { success = false, message = "Usuario no autenticado" });

            if (request?.Guids == null || request.Guids.Count == 0)
                return Json(new { success = false, message = "No hay compañías para sincronizar." });

            if (request.Guids.Count > MaxCompaniasPorTanda)
                return Json(new { success = false, message = $"Máximo {MaxCompaniasPorTanda} compañías por tanda." });

            var estado = await _sincronizacionCuentasService.GetEstadoCatalogoAsync();
            if (estado.Vacio)
                return Json(new { success = false, message = "El catálogo de bancos está vacío. Cargue los bancos antes de sincronizar cuentas." });

            var resultados = await _sincronizacionCuentasService.SincronizarTandaAsync(request.Guids, idUsuario);

            return Json(new
            {
                success = true,
                resultados = resultados.Select(r => new
                {
                    guid = r.GuidRegistro,
                    ruc = r.Ruc,
                    razonSocial = r.RazonSocial,
                    estado = r.Estado,
                    detalle = r.Detalle,
                    cuentasCreadas = r.CuentasCreadas,
                    cuentasActivas = r.CuentasActivas
                })
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al sincronizar una tanda de cuentas bancarias");
            return Json(new { success = false, message = "Error inesperado al sincronizar la tanda." });
        }
    }

    private int GetCurrentUserId()
    {
        var userIdClaim = User.FindFirstValue("IdUsuario");
        return int.TryParse(userIdClaim, out var idUsuario) ? idUsuario : 0;
    }
}

public class SincronizarTandaRequest
{
    public List<string> Guids { get; set; } = new();
}
