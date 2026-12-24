using System.Security.Claims;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SHM.AppDomain.Constants;
using SHM.AppDomain.Entities;
using SHM.AppDomain.Interfaces.Repositories;
using SHM.AppDomain.Interfaces.Services;
using SHM.AppWebHonorarioMedico.Models;

namespace SHM.AppWebHonorarioMedico.Controllers;

/// <summary>
/// Controlador para la bandeja de liquidaciones en el portal administrativo.
/// Muestra producciones con estado FACTURA_LIQUIDADA.
/// Permite generar ordenes de pago agrupando liquidaciones por banco.
///
/// <author>ADG Vladimir D</author>
/// <created>2026-02-03</created>
/// <modified>ADG Vladimir D - 2026-02-06 - Agregado soporte para generar ordenes de pago</modified>
/// </summary>
[Authorize]
public class LiquidacionController : Controller
{
    private readonly ILogger<LiquidacionController> _logger;
    private readonly ILiquidacionService _liquidacionService;
    private readonly IBancoService _bancoService;
    private readonly IOrdenPagoRepository _ordenPagoRepository;
    private readonly IOrdenPagoProduccionRepository _ordenPagoProduccionRepository;
    private readonly IOrdenPagoLiquidacionRepository _ordenPagoLiquidacionRepository;
    private readonly IOrdenPagoAprobacionRepository _ordenPagoAprobacionRepository;
    private readonly IPerfilAprobacionRepository _perfilAprobacionRepository;
    private readonly IArchivoComprobanteService _archivoComprobanteService;
    private readonly IArchivoService _archivoService;
    private readonly IOrdenPagoAprobacionService _ordenPagoAprobacionService;
    private readonly IBitacoraService _bitacoraService;
    private readonly ISedeRepository _sedeRepository;

    public LiquidacionController(
        ILogger<LiquidacionController> logger,
        ILiquidacionService liquidacionService,
        IBancoService bancoService,
        IOrdenPagoRepository ordenPagoRepository,
        IOrdenPagoProduccionRepository ordenPagoProduccionRepository,
        IOrdenPagoLiquidacionRepository ordenPagoLiquidacionRepository,
        IOrdenPagoAprobacionRepository ordenPagoAprobacionRepository,
        IPerfilAprobacionRepository perfilAprobacionRepository,
        IArchivoComprobanteService archivoComprobanteService,
        IArchivoService archivoService,
        IOrdenPagoAprobacionService ordenPagoAprobacionService,
        IBitacoraService bitacoraService,
        ISedeRepository sedeRepository)
    {
        _logger = logger;
        _liquidacionService = liquidacionService;
        _bancoService = bancoService;
        _ordenPagoRepository = ordenPagoRepository;
        _ordenPagoProduccionRepository = ordenPagoProduccionRepository;
        _ordenPagoLiquidacionRepository = ordenPagoLiquidacionRepository;
        _ordenPagoAprobacionRepository = ordenPagoAprobacionRepository;
        _perfilAprobacionRepository = perfilAprobacionRepository;
        _archivoComprobanteService = archivoComprobanteService;
        _archivoService = archivoService;
        _ordenPagoAprobacionService = ordenPagoAprobacionService;
        _bitacoraService = bitacoraService;
        _sedeRepository = sedeRepository;
    }

    /// <summary>
    /// Vista principal de la bandeja de liquidaciones.
    ///
    /// <author>ADG Vladimir D</author>
    /// <created>2026-02-03</created>
    /// </summary>
    [HttpGet]
    [Route("Liquidacion")]
    [Route("Liquidacion/Index")]
    public async Task<IActionResult> Index()
    {
        // Cargar bancos para el filtro Select2 (solo bancos con cuenta bancaria registrada)
        var bancos = await _bancoService.GetBancosConCuentasAsync();
        ViewBag.Bancos = bancos
            .OrderBy(b => b.NombreBanco)
            .Select(b => new { id = b.IdBanco, text = b.NombreBanco })
            .ToList();

        return View();
    }

    /// <summary>
    /// Obtiene el listado paginado de liquidaciones (AJAX).
    ///
    /// <author>ADG Vladimir D</author>
    /// <created>2026-02-03</created>
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetList(int? idBanco, int pageNumber = 1, int pageSize = 10)
    {
        try
        {
            // Obtener IdSede del usuario logueado desde los claims
            var idSede = GetCurrentUserIdSede();

            var (items, totalCount) = await _liquidacionService.GetPaginatedListAsync(idBanco, idSede, pageNumber, pageSize);

            var model = new LiquidacionListViewModel
            {
                Items = items.Select(l => new LiquidacionItemViewModel
                {
                    GuidRegistro = l.GuidRegistro ?? "",
                    CodigoProduccion = l.CodigoProduccion,
                    TipoProduccion = l.TipoProduccion,
                    DesTipoProduccion = l.DesTipoProduccion,
                    Descripcion = l.Descripcion,
                    Periodo = l.Periodo,
                    Estado = l.Estado,
                    DesEstado = l.DesEstado,
                    Ruc = l.Ruc,
                    RazonSocial = l.RazonSocial,
                    NombreSede = l.NombreSede,
                    MtoTotal = l.MtoTotal,
                    Serie = l.Serie,
                    Numero = l.Numero,
                    FechaEmision = l.FechaEmision,
                    // Liquidacion
                    NumeroLiquidacion = l.NumeroLiquidacion,
                    CodigoLiquidacion = l.CodigoLiquidacion,
                    PeriodoLiquidacion = l.PeriodoLiquidacion,
                    EstadoLiquidacion = l.EstadoLiquidacion,
                    FechaLiquidacion = l.FechaLiquidacion,
                    DescripcionLiquidacion = l.DescripcionLiquidacion,
                    // Banco
                    NombreBanco = l.NombreBanco,
                    CuentaCorriente = l.CuentaCorriente,
                    CuentaCci = l.CuentaCci,
                    Moneda = l.Moneda,
                    Activo = l.Activo
                }).ToList(),
                TotalCount = totalCount,
                PageNumber = pageNumber,
                PageSize = pageSize,
                IdBanco = idBanco
            };

            _logger.LogInformation("Listando liquidaciones. Total: {Total}, Pagina: {Page}, Banco: {Banco}",
                totalCount, pageNumber, idBanco?.ToString() ?? "Todos");

            return PartialView("_ListPartial", model);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al listar liquidaciones");
            return PartialView("_ListPartial", new LiquidacionListViewModel());
        }
    }

    /// <summary>
    /// Ver detalle de una liquidacion.
    /// Redirige al detalle de Produccion ya que comparten la misma estructura.
    ///
    /// <author>ADG Vladimir D</author>
    /// <created>2026-02-03</created>
    /// </summary>
    [HttpGet]
    [Route("Liquidacion/Detalle/{guid}")]
    public IActionResult Detalle(string guid)
    {
        // Redirigir a la vista de detalle de Produccion
        return RedirectToAction("Detalle", "Produccion", new { guid });
    }

    /// <summary>
    /// Obtiene el listado agrupado de liquidaciones por codigo y banco (AJAX).
    /// Para seleccion multiple y generacion de ordenes de pago.
    ///
    /// <author>ADG Vladimir D</author>
    /// <created>2026-02-06</created>
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetListGrupos(int? idBanco)
    {
        try
        {
            var idSede = GetCurrentUserIdSede();
            if (!idSede.HasValue || idSede.Value <= 0)
            {
                return PartialView("_ListGruposPartial", new LiquidacionGrupoListViewModel());
            }

            var grupos = await _liquidacionService.GetGruposAsync(idBanco, idSede.Value);

            var model = new LiquidacionGrupoListViewModel
            {
                Items = grupos.Select(g => new LiquidacionGrupoItemViewModel
                {
                    CodigoLiquidacion = g.CodigoLiquidacion ?? "",
                    NumeroLiquidacion = g.NumeroLiquidacion,
                    IdBanco = g.IdBanco,
                    CodigoBanco = g.CodigoBanco,
                    NombreBanco = g.NombreBanco,
                    DesTipoProduccion = g.DesTipoProduccion,
                    DesTipoMedico = g.DesTipoMedico,
                    DesTipoRubro = g.DesTipoRubro,
                    Descripcion = g.Descripcion,
                    PeriodoLiquidacion = g.PeriodoLiquidacion,
                    MtoTotal = g.MtoTotal,
                    CantidadFacturas = g.CantidadFacturas
                }).ToList(),
                IdBanco = idBanco
            };

            _logger.LogInformation("Listando grupos de liquidaciones. Total: {Total}, Banco: {Banco}",
                model.Items.Count, idBanco?.ToString() ?? "Todos");

            return PartialView("_ListGruposPartial", model);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al listar grupos de liquidaciones");
            return PartialView("_ListGruposPartial", new LiquidacionGrupoListViewModel());
        }
    }

    /// <summary>
    /// Obtiene las producciones asociadas a un codigo de liquidacion (AJAX).
    /// Para mostrar en modal de detalle.
    ///
    /// <author>ADG Vladimir D</author>
    /// <created>2026-02-06</created>
    /// <modified>ADG Vladimir D - 2026-02-06 - Agregado filtro por ID_BANCO para consistencia con CantidadFacturas</modified>
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetProduccionesByLiquidacion(string codigoLiquidacion, int? idBanco)
    {
        try
        {
            var idSede = GetCurrentUserIdSede();
            if (!idSede.HasValue || idSede.Value <= 0 || string.IsNullOrEmpty(codigoLiquidacion))
            {
                return PartialView("_ProduccionesModalPartial", new List<LiquidacionItemViewModel>());
            }

            var producciones = await _liquidacionService.GetProduccionesByCodigoLiquidacionAsync(codigoLiquidacion, idSede.Value, idBanco);

            var items = producciones.Select(p => new LiquidacionItemViewModel
            {
                IdProduccion = p.IdProduccion,
                GuidRegistro = p.GuidRegistro ?? "",
                CodigoProduccion = p.CodigoProduccion,
                NumeroProduccion = p.NumeroProduccion,
                DesTipoProduccion = p.DesTipoProduccion,
                Descripcion = p.Descripcion,
                Periodo = p.Periodo,
                CodigoEntidad = p.CodigoEntidad,
                Ruc = p.Ruc,
                RazonSocial = p.RazonSocial,
                MtoTotal = p.MtoTotal,
                CodigoLiquidacion = p.CodigoLiquidacion,
                EstadoLiquidacion = p.EstadoLiquidacion,
                NombreBanco = p.NombreBanco,
                Serie = p.Serie,
                Numero = p.Numero,
                FechaEmision = p.FechaEmision
            }).ToList();

            // Obtener GUID del archivo "Factura PDF" para cada produccion
            foreach (var item in items)
            {
                var archivosComprobante = await _archivoComprobanteService
                    .GetArchivoComprobantesByProduccionAsync(item.IdProduccion);
                var facturaPdf = archivosComprobante
                    .FirstOrDefault(ac => ac.Activo == 1 && ac.Descripcion == "Factura PDF");

                if (facturaPdf?.IdArchivo != null)
                {
                    var archivo = await _archivoService.GetArchivoByIdAsync(facturaPdf.IdArchivo.Value);
                    if (archivo != null && archivo.Activo == 1)
                    {
                        item.GuidArchivoFactura = archivo.GuidRegistro;
                    }
                }
            }

            return PartialView("_ProduccionesModalPartial", items);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al obtener producciones de liquidacion {Codigo}", codigoLiquidacion);
            return PartialView("_ProduccionesModalPartial", new List<LiquidacionItemViewModel>());
        }
    }

    /// <summary>
    /// Exporta a Excel las liquidaciones pendientes de orden de pago (lo que muestra la pantalla),
    /// respetando la sede del usuario y el filtro de banco. Hojas: resumen por liquidacion y detalle de facturas.
    /// No incluye datos de cuentas bancarias.
    ///
    /// <author>ADG</author>
    /// <created>2026-12-18</created>
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> ExportarExcel(int? idBanco)
    {
        try
        {
            var idSede = GetCurrentUserIdSede();
            if (!idSede.HasValue || idSede.Value <= 0)
            {
                return BadRequest("No se pudo determinar la sede del usuario.");
            }

            var grupos = (await _liquidacionService.GetGruposAsync(idBanco, idSede.Value)).ToList();
            if (grupos.Count == 0)
            {
                return BadRequest("No hay liquidaciones para exportar con los filtros actuales.");
            }

            using var wb = new XLWorkbook();

            // ---------- Hoja 1: Resumen por Liquidacion ----------
            var wsR = wb.Worksheets.Add("Resumen por Liquidación");
            wsR.Cell(1, 1).Value = "Liquidaciones pendientes de Orden de Pago";
            wsR.Cell(1, 1).Style.Font.Bold = true;
            wsR.Cell(1, 1).Style.Font.FontSize = 14;
            wsR.Cell(2, 1).Value = $"Sede: {User.FindFirstValue("NombreSede") ?? "-"}   |   Banco: {(idBanco.HasValue ? (grupos.First().NombreBanco ?? "-") : "Todos")}   |   Generado: {DateTime.Now:dd/MM/yyyy HH:mm}";

            var hR = new[] { "Nº", "Cód. Liquidación", "Tipo Médico", "Tipo Liquidación", "Tipo Rubro", "Período", "Descripción", "Banco", "Cant. Facturas", "Total S/." };
            EstiloEncabezado(wsR, 4, hR);

            var fila = 5;
            var n = 1;
            foreach (var g in grupos)
            {
                wsR.Cell(fila, 1).Value = n++;
                wsR.Cell(fila, 2).Value = g.NumeroLiquidacion ?? "-";
                wsR.Cell(fila, 3).Value = g.DesTipoMedico ?? "-";
                wsR.Cell(fila, 4).Value = g.DesTipoProduccion ?? "-";
                wsR.Cell(fila, 5).Value = g.DesTipoRubro ?? "-";
                wsR.Cell(fila, 6).Value = g.PeriodoLiquidacion ?? "-";
                wsR.Cell(fila, 7).Value = g.Descripcion ?? "-";
                wsR.Cell(fila, 8).Value = g.NombreBanco ?? "-";
                wsR.Cell(fila, 9).Value = g.CantidadFacturas;
                wsR.Cell(fila, 10).Value = g.MtoTotal ?? 0m;
                fila++;
            }
            var ultimaR = fila - 1;
            wsR.Cell(fila, 8).Value = "TOTAL";
            wsR.Cell(fila, 9).FormulaA1 = $"SUM(I5:I{ultimaR})";
            wsR.Cell(fila, 10).FormulaA1 = $"SUM(J5:J{ultimaR})";
            wsR.Range(fila, 1, fila, hR.Length).Style.Font.Bold = true;
            wsR.Range(fila, 1, fila, hR.Length).Style.Fill.BackgroundColor = XLColor.FromHtml("#FFF3CD");
            wsR.Range(5, 10, fila, 10).Style.NumberFormat.Format = "#,##0.00";
            wsR.Range(4, 1, ultimaR, hR.Length).SetAutoFilter();
            wsR.SheetView.FreezeRows(4);
            wsR.Columns().AdjustToContents();

            // ---------- Hoja 2: Detalle de Facturas ----------
            var wsD = wb.Worksheets.Add("Detalle de Facturas");
            wsD.Cell(1, 1).Value = "Detalle de facturas por liquidación";
            wsD.Cell(1, 1).Style.Font.Bold = true;
            wsD.Cell(1, 1).Style.Font.FontSize = 14;
            wsD.Cell(2, 1).Value = wsR.Cell(2, 1).Value;

            var hD = new[] { "Nº", "Cód. Liquidación", "Tipo Médico", "Tipo Liquidación", "Tipo Rubro", "Período", "Descripción",
                "Cód. Producción", "Nº Producción", "RUC", "Cía Médica", "Comprobante", "F. Emisión", "Banco", "Moneda", "Total S/." };
            EstiloEncabezado(wsD, 4, hD);

            fila = 5;
            n = 1;
            foreach (var g in grupos)
            {
                var facturas = await _liquidacionService.GetProduccionesByCodigoLiquidacionAsync(
                    g.CodigoLiquidacion ?? "", idSede.Value, g.IdBanco);

                foreach (var p in facturas)
                {
                    wsD.Cell(fila, 1).Value = n++;
                    wsD.Cell(fila, 2).Value = g.NumeroLiquidacion ?? "-";
                    wsD.Cell(fila, 3).Value = g.DesTipoMedico ?? "-";
                    wsD.Cell(fila, 4).Value = g.DesTipoProduccion ?? "-";
                    wsD.Cell(fila, 5).Value = g.DesTipoRubro ?? "-";
                    wsD.Cell(fila, 6).Value = g.PeriodoLiquidacion ?? "-";
                    wsD.Cell(fila, 7).Value = g.Descripcion ?? "-";
                    wsD.Cell(fila, 8).Value = p.CodigoProduccion ?? "-";
                    wsD.Cell(fila, 9).Value = p.NumeroProduccion ?? "-";
                    wsD.Cell(fila, 10).Value = p.Ruc ?? "-";
                    wsD.Cell(fila, 10).Style.NumberFormat.Format = "@";
                    wsD.Cell(fila, 11).Value = !string.IsNullOrEmpty(p.CodigoEntidad) ? $"{p.CodigoEntidad} - {p.RazonSocial}" : (p.RazonSocial ?? "-");
                    wsD.Cell(fila, 12).Value = !string.IsNullOrEmpty(p.Serie) && !string.IsNullOrEmpty(p.Numero) ? $"{p.Serie}-{p.Numero}" : "-";
                    if (p.FechaEmision.HasValue)
                    {
                        wsD.Cell(fila, 13).Value = p.FechaEmision.Value;
                        wsD.Cell(fila, 13).Style.DateFormat.Format = "dd/MM/yyyy";
                    }
                    else
                    {
                        wsD.Cell(fila, 13).Value = "-";
                    }
                    wsD.Cell(fila, 14).Value = p.NombreBanco ?? g.NombreBanco ?? "-";
                    wsD.Cell(fila, 15).Value = p.Moneda ?? "-";
                    wsD.Cell(fila, 16).Value = p.MtoTotal ?? 0m;
                    fila++;
                }
            }
            var ultimaD = fila - 1;
            if (ultimaD >= 5)
            {
                wsD.Cell(fila, 15).Value = "TOTAL";
                wsD.Cell(fila, 16).FormulaA1 = $"SUM(P5:P{ultimaD})";
                wsD.Range(fila, 1, fila, hD.Length).Style.Font.Bold = true;
                wsD.Range(fila, 1, fila, hD.Length).Style.Fill.BackgroundColor = XLColor.FromHtml("#FFF3CD");
                wsD.Range(5, 16, fila, 16).Style.NumberFormat.Format = "#,##0.00";
                wsD.Range(4, 1, ultimaD, hD.Length).SetAutoFilter();
            }
            wsD.SheetView.FreezeRows(4);
            wsD.Columns().AdjustToContents();

            using var ms = new MemoryStream();
            wb.SaveAs(ms);
            var nombre = $"LiquidacionesPendientes_{DateTime.Now:yyyyMMdd}.xlsx";

            _logger.LogInformation("Exportando liquidaciones pendientes. Grupos: {Grupos}, Facturas: {Facturas}, Banco: {Banco}",
                grupos.Count, n - 1, idBanco?.ToString() ?? "Todos");

            return File(ms.ToArray(),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", nombre);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al exportar liquidaciones pendientes");
            return StatusCode(500, "Error al generar el archivo Excel.");
        }
    }

    private static void EstiloEncabezado(IXLWorksheet ws, int fila, string[] titulos)
    {
        for (var i = 0; i < titulos.Length; i++)
        {
            ws.Cell(fila, i + 1).Value = titulos[i];
        }
        var rango = ws.Range(fila, 1, fila, titulos.Length);
        rango.Style.Font.Bold = true;
        rango.Style.Font.FontColor = XLColor.White;
        rango.Style.Fill.BackgroundColor = XLColor.FromHtml("#6c757d");
        rango.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        rango.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        rango.Style.Alignment.WrapText = true;
    }

    /// <summary>
    /// Genera una orden de pago a partir de las liquidaciones seleccionadas.
    /// Todas las liquidaciones deben corresponder al mismo banco.
    ///
    /// <author>ADG Vladimir D</author>
    /// <created>2026-02-06</created>
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> GenerarOrdenPago([FromBody] GenerarOrdenPagoRequest request)
    {
        try
        {
            if (request.CodigosLiquidacion == null || !request.CodigosLiquidacion.Any())
            {
                return Json(new { success = false, message = "Debe seleccionar al menos una liquidacion." });
            }

            if (!request.IdBanco.HasValue || request.IdBanco <= 0)
            {
                return Json(new { success = false, message = "El banco es requerido." });
            }

            var idSede = GetCurrentUserIdSede();
            if (!idSede.HasValue || idSede.Value <= 0)
            {
                return Json(new { success = false, message = "No se pudo determinar la sede del usuario." });
            }

            var idUsuario = GetCurrentUserId();
            if (!idUsuario.HasValue)
            {
                return Json(new { success = false, message = "No se pudo determinar el usuario." });
            }

            // Obtener todas las producciones de los codigos seleccionados (filtrando por banco)
            var todasLasProducciones = new List<SHM.AppDomain.DTOs.Liquidacion.LiquidacionListaResponseDto>();
            foreach (var codigo in request.CodigosLiquidacion)
            {
                var producciones = await _liquidacionService.GetProduccionesByCodigoLiquidacionAsync(codigo, idSede.Value, request.IdBanco);
                todasLasProducciones.AddRange(producciones);
            }

            if (!todasLasProducciones.Any())
            {
                return Json(new { success = false, message = "No se encontraron producciones para las liquidaciones seleccionadas." });
            }

            // Calcular totales
            var mtoConsumoAcum = todasLasProducciones.Sum(p => p.MtoConsumo ?? 0);
            var mtoDescuentoAcum = todasLasProducciones.Sum(p => p.MtoDescuento ?? 0);
            var mtoSubtotalAcum = todasLasProducciones.Sum(p => p.MtoSubtotal ?? 0);
            var mtoRentaAcum = todasLasProducciones.Sum(p => p.MtoRenta ?? 0);
            var mtoIgvAcum = todasLasProducciones.Sum(p => p.MtoIgv ?? 0);
            var mtoTotalAcum = todasLasProducciones.Sum(p => p.MtoTotal ?? 0);

            // Generar numero de orden de pago (formato: OP-SS-YYYYMMXX)
            var sede = await _sedeRepository.GetByIdAsync(idSede.Value);
            var codigoSede = sede?.Codigo ?? idSede.Value.ToString("D2");
            var ahora = DateTime.Now;
            var correlativo = await _ordenPagoRepository.GetSiguienteCorrelativoAsync(idSede.Value, ahora.Year, ahora.Month);
            var numeroOrdenPago = $"OP-{codigoSede}-{ahora:yyyy}{ahora:MM}{correlativo:D2}";

            // Crear la orden de pago
            var ordenPago = new OrdenPago
            {
                IdSede = idSede.Value,
                IdBanco = request.IdBanco.Value,
                NumeroOrdenPago = numeroOrdenPago,
                FechaGeneracion = DateTime.Now,
                Estado = EstadoDescripcion.OrdenPago.AprobacionPendiente,
                MtoConsumoAcum = mtoConsumoAcum,
                MtoDescuentoAcum = mtoDescuentoAcum,
                MtoSubtotalAcum = mtoSubtotalAcum,
                MtoRentaAcum = mtoRentaAcum,
                MtoIgvAcum = mtoIgvAcum,
                MtoTotalAcum = mtoTotalAcum,
                CantComprobantes = todasLasProducciones.Count,
                CantLiquidaciones = request.CodigosLiquidacion.Count(),
                Comentarios = $"Orden generada para {request.CodigosLiquidacion.Count()} liquidaciones",
                IdCreador = idUsuario.Value
            };

            var idOrdenPago = await _ordenPagoRepository.CreateAsync(ordenPago);

            // Crear las relaciones con las producciones
            var ordenPagoLiquidaciones = todasLasProducciones.Select(p => new OrdenPagoProduccion
            {
                IdOrdenPago = idOrdenPago,
                IdProduccion = p.IdProduccion,
                IdCreador = idUsuario.Value,
                Activo = 1
            }).ToList();

            await _ordenPagoProduccionRepository.CreateBulkAsync(ordenPagoLiquidaciones);

            // Crear registros en SHM_ORDEN_PAGO_LIQUIDACION agrupando por CodigoLiquidacion
            var gruposLiquidacion = todasLasProducciones
                .GroupBy(p => p.CodigoLiquidacion)
                .Select(g => new OrdenPagoLiquidacion
                {
                    IdOrdenPago = idOrdenPago,
                    NumeroLiquidacion = g.First().NumeroLiquidacion,
                    CodigoLiquidacion = g.Key,
                    MtoConsumoAcum = g.Sum(p => p.MtoConsumo ?? 0),
                    MtoDescuentoAcum = g.Sum(p => p.MtoDescuento ?? 0),
                    MtoSubtotalAcum = g.Sum(p => p.MtoSubtotal ?? 0),
                    MtoRentaAcum = g.Sum(p => p.MtoRenta ?? 0),
                    MtoIgvAcum = g.Sum(p => p.MtoIgv ?? 0),
                    MtoTotalAcum = g.Sum(p => p.MtoTotal ?? 0),
                    CantComprobantes = g.Count(),
                    TipoLiquidacion = g.First().TipoProduccion,
                    DescripcionLiquidacion = g.First().DescripcionLiquidacion,
                    PeriodoLiquidacion = g.First().PeriodoLiquidacion,
                    IdBanco = request.IdBanco.Value,
                    IdCreador = idUsuario.Value
                }).ToList();

            foreach (var liquidacion in gruposLiquidacion)
            {
                await _ordenPagoLiquidacionRepository.CreateAsync(liquidacion);
            }

            // Crear registros de aprobacion basados en SHM_PERFIL_APROBACION
            var perfilesAprobacion = await _perfilAprobacionRepository.GetByGrupoFlujoTrabajoAsync("FLUJO_APROBACION_ORDEN_PAGO");
            foreach (var perfil in perfilesAprobacion)
            {
                var aprobacion = new OrdenPagoAprobacion
                {
                    IdOrdenPago = idOrdenPago,
                    IdPerfilAprobacion = perfil.IdPerfilAprobacion,
                    Estado = EstadoDescripcion.Aprobacion.Pendiente,
                    Orden = perfil.Orden,
                    Activo = 1,
                    IdCreador = idUsuario.Value
                };
                await _ordenPagoAprobacionRepository.CreateAsync(aprobacion);
            }

            // Actualizar estado de las producciones a FACTURA_ORDEN_PAGO
            var idsProduccion = todasLasProducciones.Select(p => p.IdProduccion).ToList();
            await _liquidacionService.UpdateEstadoProduccionesAsync(idsProduccion, EstadoDescripcion.Produccion.FacturaOrdenPago, idUsuario.Value);

            // Notificar al primer nivel de aprobacion
            await _ordenPagoAprobacionService.NotificarPrimerAprobadorAsync(idOrdenPago);

            // Registrar en Bitacora
            var bitacoraDto = new AppDomain.DTOs.Bitacora.CreateBitacoraDto
            {
                Entidad = "SHM_ORDEN_PAGO",
                IdEntidad = idOrdenPago,
                Accion = "APROBACION_PENDIENTE",
                Descripcion = $"Se generó Orden de Pago: {numeroOrdenPago}",
                FechaAccion = DateTime.Now
            };
            await _bitacoraService.CreateBitacoraAsync(bitacoraDto, idUsuario.Value);

            _logger.LogInformation("Orden de pago {NumeroOrden} generada. ID: {Id}, Banco: {Banco}, Total: {Total}, Producciones actualizadas: {Count}",
                numeroOrdenPago, idOrdenPago, request.IdBanco, mtoTotalAcum, idsProduccion.Count);

            return Json(new
            {
                success = true,
                message = $"Orden de pago {numeroOrdenPago} generada correctamente.",
                data = new
                {
                    idOrdenPago,
                    numeroOrdenPago,
                    cantidadProducciones = todasLasProducciones.Count,
                    cantidadLiquidaciones = request.CodigosLiquidacion.Count(),
                    montoTotal = mtoTotalAcum
                }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al generar orden de pago");
            return Json(new { success = false, message = "Error al generar la orden de pago. " + ex.Message });
        }
    }

    private int? GetCurrentUserIdSede()
    {
        var sedeIdClaim = User.FindFirstValue("IdSede");
        if (!string.IsNullOrEmpty(sedeIdClaim) && int.TryParse(sedeIdClaim, out int idSede) && idSede > 0)
        {
            return idSede;
        }
        return null;
    }

    private int? GetCurrentUserId()
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!string.IsNullOrEmpty(userIdClaim) && int.TryParse(userIdClaim, out int userId))
        {
            return userId;
        }
        return null;
    }
}
