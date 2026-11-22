using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SHM.AppDomain.DTOs.CargaMasiva;
using SHM.AppDomain.Interfaces.Services;

namespace SHM.AppWebHonorarioMedico.Controllers;

/// <summary>
/// Carga masiva de companias medicas y su usuario desde un archivo CSV.
/// Flujo: validar el archivo (no guarda nada) y luego crear por tandas.
///
/// <author>ADG Antonio</author>
/// <created>2026-11-20</created>
/// </summary>
[Authorize]
public class CargaMasivaCompaniaController : Controller
{
    private const long MaxBytesArchivo = 1024 * 1024; // 1 MB
    private const int MaxFilasPorTanda = 100;

    private readonly ILogger<CargaMasivaCompaniaController> _logger;
    private readonly ICargaMasivaCompaniaService _cargaMasivaService;

    public CargaMasivaCompaniaController(
        ILogger<CargaMasivaCompaniaController> logger,
        ICargaMasivaCompaniaService cargaMasivaService)
    {
        _logger = logger;
        _cargaMasivaService = cargaMasivaService;
    }

    public IActionResult Index()
    {
        ViewBag.MaxFilas = _cargaMasivaService.MaxFilas;
        return View();
    }

    /// <summary>
    /// Descarga la plantilla CSV (UTF-8 con BOM para que Excel respete las tildes).
    /// </summary>
    [HttpGet]
    public IActionResult DescargarPlantilla()
    {
        var contenido = Encoding.UTF8.GetPreamble()
            .Concat(Encoding.UTF8.GetBytes(_cargaMasivaService.GenerarPlantillaCsv()))
            .ToArray();
        return File(contenido, "text/csv; charset=utf-8", "plantilla_companias.csv");
    }

    /// <summary>
    /// Lee y valida el archivo. No guarda nada.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Validar(IFormFile? archivo)
    {
        try
        {
            if (archivo == null || archivo.Length == 0)
                return Json(new { success = false, message = "Seleccione un archivo CSV." });

            if (archivo.Length > MaxBytesArchivo)
                return Json(new { success = false, message = "El archivo excede el tamaño máximo de 1 MB." });

            var extension = Path.GetExtension(archivo.FileName).ToLowerInvariant();
            if (extension != ".csv" && extension != ".txt")
                return Json(new { success = false, message = "El archivo debe ser de tipo CSV." });

            await using var stream = archivo.OpenReadStream();
            var resultado = await _cargaMasivaService.LeerYValidarAsync(stream);

            if (resultado.ErrorArchivo != null)
                return Json(new { success = false, message = resultado.ErrorArchivo });

            _logger.LogInformation("Carga masiva: archivo validado. Filas: {Filas}, usuario {IdUsuario}",
                resultado.Filas.Count, GetCurrentUserId());

            return Json(new { success = true, nombreArchivo = archivo.FileName, filas = resultado.Filas });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Carga masiva: error al validar el archivo");
            return Json(new { success = false, message = "Error al leer el archivo. Verifique que sea un CSV válido." });
        }
    }

    /// <summary>
    /// Crea una tanda de filas (compania y usuario). Vuelve a validar cada fila en el servidor.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CrearTanda([FromBody] CrearTandaRequest request)
    {
        try
        {
            var idCreador = GetCurrentUserId();
            if (idCreador == 0)
                return Json(new { success = false, message = "Usuario no autenticado" });

            if (request?.Filas == null || request.Filas.Count == 0)
                return Json(new { success = false, message = "No hay filas para crear." });

            if (request.Filas.Count > MaxFilasPorTanda)
                return Json(new { success = false, message = $"Máximo {MaxFilasPorTanda} filas por tanda." });

            var filas = await _cargaMasivaService.CrearAsync(request.Filas, idCreador);
            return Json(new { success = true, filas });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Carga masiva: error al crear una tanda");
            return Json(new { success = false, message = "Error inesperado al crear las compañías de la tanda." });
        }
    }

    private int GetCurrentUserId()
    {
        var userIdClaim = User.FindFirstValue("IdUsuario");
        return int.TryParse(userIdClaim, out var idUsuario) ? idUsuario : 0;
    }
}

public class CrearTandaRequest
{
    public List<CargaMasivaCompaniaFilaDto> Filas { get; set; } = new();
}
