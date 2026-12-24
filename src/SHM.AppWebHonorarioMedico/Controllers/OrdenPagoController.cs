using System.Security.Claims;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SHM.AppDomain.Constants;
using SHM.AppDomain.DTOs.Bitacora;
using SHM.AppDomain.Interfaces.Services;
using SHM.AppWebHonorarioMedico.Models;

namespace SHM.AppWebHonorarioMedico.Controllers;

/// <summary>
/// Controlador para la gestion de ordenes de pago en el portal administrativo.
///
/// <author>ADG Antonio</author>
/// <created>2025-02-03</created>
/// <modified>ADG Antonio - 2026-02-07 - Implementacion completa con patron AJAX</modified>
/// </summary>
[Authorize]
public class OrdenPagoController : Controller
{
    private readonly ILogger<OrdenPagoController> _logger;
    private readonly IOrdenPagoService _ordenPagoService;
    private readonly IOrdenPagoLiquidacionService _ordenPagoLiquidacionService;
    private readonly IOrdenPagoAprobacionService _ordenPagoAprobacionService;
    private readonly IBancoService _bancoService;
    private readonly IBitacoraService _bitacoraService;
    private readonly ITablaDetalleService _tablaDetalleService;
    private readonly IOrdenPagoLiberacionService _ordenPagoLiberacionService;
    private readonly IDetallePagoService _detallePagoService;
    private readonly IProduccionService _produccionService;

    public OrdenPagoController(
       ILogger<OrdenPagoController> logger,
       IOrdenPagoService ordenPagoService,
       IOrdenPagoLiquidacionService ordenPagoLiquidacionService,
       IOrdenPagoAprobacionService ordenPagoAprobacionService,
       IBancoService bancoService,
       IBitacoraService bitacoraService,
       ITablaDetalleService tablaDetalleService,
       IOrdenPagoLiberacionService ordenPagoLiberacionService,
       IDetallePagoService detallePagoService,
       IProduccionService produccionService)
    {
        _detallePagoService = detallePagoService;
        _produccionService = produccionService;
        _logger = logger;
        _ordenPagoService = ordenPagoService;
        _ordenPagoLiquidacionService = ordenPagoLiquidacionService;
        _ordenPagoAprobacionService = ordenPagoAprobacionService;
        _bancoService = bancoService;
        _bitacoraService = bitacoraService;
        _tablaDetalleService = tablaDetalleService;
        _ordenPagoLiberacionService = ordenPagoLiberacionService;
    }

    /// <summary>
    /// Vista principal de la bandeja de ordenes de pago.
    ///
    /// <author>ADG Antonio</author>
    /// <created>2026-02-07</created>
    /// </summary>
    [HttpGet]
    [Route("OrdenPago")]
    [Route("OrdenPago/Index")]
    public async Task<IActionResult> Index()
    {
        // Cargar bancos para el filtro Select2 (solo bancos con cuentas registradas)
        var bancos = await _bancoService.GetBancosConCuentasAsync();
        ViewBag.Bancos = bancos
            .OrderBy(b => b.NombreBanco)
            .Select(b => new { id = b.IdBanco, text = b.NombreBanco })
            .ToList();

        // Cargar estados de orden de pago para el filtro
        var estados = await _tablaDetalleService.ListarPorCodigoTablaAsync("ESTADO_ORDEN_PAGO");
        ViewBag.Estados = estados.Select(e => new Microsoft.AspNetCore.Mvc.Rendering.SelectListItem
        {
            Value = e.Codigo,
            Text = e.Descripcion
        }).ToList();

        // Sede del usuario: se muestra en el modal del reporte de detalle de facturas (Req 09)
        ViewBag.NombreSede = GetCurrentUserIdSede().HasValue ? (User.FindFirstValue("NombreSede") ?? "-") : "Todas las sedes";

        return View();
    }

    /// <summary>
    /// Obtiene el listado paginado de ordenes de pago (AJAX).
    ///
    /// <author>ADG Antonio</author>
    /// <created>2026-02-07</created>
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetList(int? idBanco, string? estado, int pageNumber = 1, int pageSize = 10)
    {
        try
        {
            var idSede = GetCurrentUserIdSede();
            var (pagedItems, totalCount) = await _ordenPagoService.GetPaginatedListAsync(idBanco, estado, idSede, pageNumber, pageSize);

            var model = new OrdenPagoListViewModel
            {
                Items = pagedItems.Select(o => new OrdenPagoItemViewModel
                {
                    GuidRegistro = o.GuidRegistro ?? "",
                    NumeroOrdenPago = o.NumeroOrdenPago,
                    FechaGeneracion = o.FechaGeneracion,
                    NombreSede = o.NombreSede,
                    NombreBanco = o.NombreBanco,
                    CantLiquidaciones = o.CantLiquidaciones,
                    CantComprobantes = o.CantComprobantes,
                    Estado = o.Estado,
                    MtoSubtotalAcum = o.MtoSubtotalAcum,
                    MtoIgvAcum = o.MtoIgvAcum,
                    MtoRentaAcum = o.MtoRentaAcum,
                    MtoTotalAcum = o.MtoTotalAcum,
                    EstadoAprobJefeSede = o.EstadoAprobJefeSede,
                    EstadoAprobJefeCorp = o.EstadoAprobJefeCorp
                }).ToList(),
                TotalCount = totalCount,
                PageNumber = pageNumber,
                PageSize = pageSize,
                IdBanco = idBanco,
                Estado = estado
            };

            _logger.LogInformation("Listando ordenes de pago. Total: {Total}, Pagina: {Page}, Sede: {Sede}, Banco: {Banco}, Estado: {Estado}",
                totalCount, pageNumber, idSede?.ToString() ?? "Todas", idBanco?.ToString() ?? "Todos", estado ?? "Todos");

            return PartialView("_ListPartial", model);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al listar ordenes de pago");
            return PartialView("_ListPartial", new OrdenPagoListViewModel());
        }
    }

    /// <summary>
    /// Ver detalle de una orden de pago.
    ///
    /// <author>ADG Antonio</author>
    /// <created>2026-02-07</created>
    /// </summary>
    [HttpGet]
    [Route("OrdenPago/Detalle/{guid}")]
    public async Task<IActionResult> Detalle(string guid)
    {
        try
        {
            var ordenPago = await _ordenPagoService.GetByGuidAsync(guid);
            if (ordenPago == null)
            {
                TempData["APP_RESPONSE"] = "ERROR";
                TempData["APP_MESSAGE"] = "Orden de pago no encontrada.";
                return RedirectToAction("Index");
            }

            // Cargar liquidaciones asociadas a la orden de pago
            var liquidaciones = await _ordenPagoLiquidacionService.GetByOrdenPagoIdAsync(ordenPago.IdOrdenPago);
            ViewBag.Liquidaciones = liquidaciones.ToList();

            // Cargar aprobaciones asociadas a la orden de pago
            var aprobaciones = await _ordenPagoAprobacionService.GetByOrdenPagoIdAsync(ordenPago.IdOrdenPago);
            ViewBag.Aprobaciones = aprobaciones.OrderBy(a => a.Orden).ToList();

            // Cargar detalle de liquidaciones (producciones por liquidacion)
            var detalleLiquidaciones = await _ordenPagoLiquidacionService.GetDetalleLiquidacionesByOrdenPagoIdAsync(ordenPago.IdOrdenPago);
            ViewBag.DetalleLiquidaciones = detalleLiquidaciones.ToList();

            // Pagos informados por HHMM (Req 08)
            ViewBag.Pagos = await _detallePagoService.ObtenerResumenAsync(
                ((List<SHM.AppDomain.DTOs.OrdenPagoLiquidacion.DetalleLiquidacionItemDto>)ViewBag.DetalleLiquidaciones).Select(d => d.IdProduccion));

            // Estado de la liberacion de pagos en SAP (solo lectura)
            ViewBag.Liberacion = new LiberacionSapViewModel
            {
                GuidOrdenPago    = ordenPago.GuidRegistro ?? string.Empty,
                EstadoOrden      = ordenPago.Estado,
                CantComprobantes = ((List<SHM.AppDomain.DTOs.OrdenPagoLiquidacion.DetalleLiquidacionItemDto>)ViewBag.DetalleLiquidaciones).Count,
                Items            = (await _ordenPagoLiberacionService.GetByOrdenPagoIdAsync(ordenPago.IdOrdenPago)).ToList(),
                PermiteReintento = false
            };

            // Cargar bitacora de la orden de pago
            var bitacoras = await _bitacoraService.GetBitacorasByEntidadYIdAsync("SHM_ORDEN_PAGO", ordenPago.IdOrdenPago);
            ViewBag.Bitacoras = bitacoras.ToList();

            return View(ordenPago);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al obtener detalle de orden de pago {Guid}", guid);
            TempData["APP_RESPONSE"] = "ERROR";
            TempData["APP_MESSAGE"] = "Error al obtener la orden de pago.";
            return RedirectToAction("Index");
        }
    }

    /// <summary>
    /// Detalle del pago informado por HHMM para un comprobante (ventana "Ver pago" del detalle de la orden).
    ///
    /// <author>ADG Antonio</author>
    /// <created>2026-12-06</created>
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> DetallePago(string guid)
    {
        var produccion = string.IsNullOrWhiteSpace(guid) ? null : await _produccionService.GetProduccionByGuidAsync(guid);
        if (produccion == null) return NotFound();

        var pago = await _detallePagoService.ObtenerAsync(produccion.IdProduccion);
        return pago == null ? NotFound() : PartialView("_DetallePago", pago);
    }

    /// <summary>
    /// Req 09 - Exporta a Excel el detalle de las facturas/comprobantes de las ordenes de pago generadas en un rango
    /// de fechas (fecha de generacion de la orden), de la sede del usuario (o de todas si no tiene sede asignada).
    /// Hoja 1: una fila por comprobante. Hoja 2: una fila por orden de pago.
    /// No usa los filtros Banco/Estado de la bandeja. Rango maximo: 12 meses.
    ///
    /// <author>ADG Antonio</author>
    /// <created>2026-12-18</created>
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> ExportarDetalleExcel(DateTime? desde, DateTime? hasta)
    {
        try
        {
            if (!desde.HasValue || !hasta.HasValue)
                return BadRequest("Indique la fecha desde y la fecha hasta.");
            if (desde.Value.Date > hasta.Value.Date)
                return BadRequest("La fecha desde no puede ser mayor que la fecha hasta.");
            if (hasta.Value.Date > desde.Value.Date.AddMonths(12))
                return BadRequest("El rango de fechas no puede ser mayor a 12 meses.");

            var idSede = GetCurrentUserIdSede();
            var nombreSede = idSede.HasValue ? (User.FindFirstValue("NombreSede") ?? "-") : "Todas las sedes";

            var (ordenes, _) = await _ordenPagoService.GetPaginatedListAsync(null, null, idSede, 1, 10000);
            var listaOrdenes = ordenes
                .Where(o => o.FechaGeneracion.HasValue
                         && o.FechaGeneracion.Value.Date >= desde.Value.Date
                         && o.FechaGeneracion.Value.Date <= hasta.Value.Date)
                .OrderBy(o => o.FechaGeneracion).ThenBy(o => o.NumeroOrdenPago)
                .ToList();

            var colorHeader     = XLColor.FromHtml("#6c757d");
            var colorHeaderPago = XLColor.FromHtml("#28a745");
            var colorAlt        = XLColor.FromHtml("#f8f9fa");
            var colorTotal      = XLColor.FromHtml("#e9ecef");
            var imagePath       = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "images", "logo_login.jpg");
            var subtitulo       = $"Sede: {nombreSede}  |  Órdenes generadas del {desde.Value:dd/MM/yyyy} al {hasta.Value:dd/MM/yyyy}  |  Órdenes: {listaOrdenes.Count}  |  Generado: {DateTime.Now:dd/MM/yyyy HH:mm}";

            using var workbook = new XLWorkbook();

            // ----------------------------------------------------------------
            // HOJA 1 - Detalle de Facturas
            // ----------------------------------------------------------------
            var ws = workbook.Worksheets.Add("Detalle de Facturas");
            var hdrs = new[] { "#", "N° Orden de Pago", "F. Generación", "Estado Orden", "F. Aprobación", "Banco de la Orden",
                               "Liquidación", "Cód. Producción", "N° Producción", "Tipo Liquidación", "Período",
                               "RUC", "Cía Médica", "Cod. Acreedor", "Comprobante", "F. Emisión", "Estado Comprobante",
                               "Sub Total S/.", "IGV S/.", "Imp. Renta S/.", "% Detracción", "Detracción S/.", "Total S/.",
                               "Cód. SAP Factura", "Cód. SAP Detracción",
                               "Estado de Pago", "F. Pago", "Nro. Operación", "Descuentos S/.", "Retención S/.", "Total Pagado S/." };
            int nCols = hdrs.Length;
            EncabezadoReporte(ws, nCols, "Detalle de Facturas por Órdenes de Pago", subtitulo, imagePath, colorHeader);

            int rH = 5;
            EncabezadoTabla(ws, rH, hdrs, 25, colorHeader, colorHeaderPago);

            // Acumulado por orden para la hoja de resumen
            var resumen = new List<(string Numero, DateTime? Fecha, string Estado, string Banco, string Sede, int Liquidaciones,
                                    int Facturas, decimal Sub, decimal Igv, decimal Renta, decimal Total, int Pagadas, int Pendientes, decimal TotalPagado)>();

            int row = rH + 1;
            int cnt = 1;
            foreach (var o in listaOrdenes)
            {
                var detalles = (await _ordenPagoLiquidacionService.GetDetalleLiquidacionesByOrdenPagoIdAsync(o.IdOrdenPago)).ToList();
                var pagos = await _detallePagoService.ObtenerResumenAsync(detalles.Select(d => d.IdProduccion));
                int nPagadas = 0, nPendientes = 0;
                decimal sSub = 0, sIgv = 0, sRenta = 0, sTotal = 0, sPagado = 0;

                foreach (var det in detalles)
                {
                    var bg = cnt % 2 == 0 ? colorAlt : XLColor.White;
                    var numComp = (int.TryParse(det.Numero, out int nParsed) ? nParsed : 0).ToString("D7");
                    var comprobante = !string.IsNullOrEmpty(det.TipoComprobante) && !string.IsNullOrEmpty(det.Serie) && !string.IsNullOrEmpty(det.Numero)
                        ? $"{det.TipoComprobante.PadLeft(2, '0')}-0{det.Serie}-{numComp}" : "-";

                    ws.Cell(row, 1).Value  = cnt;
                    ws.Cell(row, 2).Value  = o.NumeroOrdenPago ?? "-";
                    ws.Cell(row, 3).Value  = o.FechaGeneracion?.ToString("dd/MM/yyyy") ?? "-";
                    ws.Cell(row, 4).Value  = EstadoDescripcion.OrdenPago.GetDescripcion(o.Estado);
                    ws.Cell(row, 5).Value  = o.FechaAprobacion?.ToString("dd/MM/yyyy HH:mm") ?? "-";
                    ws.Cell(row, 6).Value  = o.NombreBanco ?? "-";
                    ws.Cell(row, 7).Value  = det.NumeroLiquidacion ?? "-";
                    ws.Cell(row, 8).Value  = det.CodigoProduccion ?? "-";
                    ws.Cell(row, 9).Value  = det.NumeroProduccion ?? "-";
                    ws.Cell(row, 10).Value = det.DesTipoLiquidacion ?? det.TipoLiquidacion ?? "-";
                    ws.Cell(row, 11).Value = det.PeriodoLiquidacion ?? "-";
                    ws.Cell(row, 12).Value = det.Ruc ?? "-";
                    ws.Cell(row, 13).Value = det.RazonSocial ?? "-";
                    ws.Cell(row, 14).Value = det.CodigoAcreedor ?? "-";
                    ws.Cell(row, 15).Value = comprobante;
                    ws.Cell(row, 16).Value = det.FechaEmision?.ToString("dd/MM/yyyy") ?? "-";
                    ws.Cell(row, 17).Value = EstadoDescripcion.Produccion.GetDescripcion(det.Estado);
                    ws.Cell(row, 18).Value = det.MtoSubtotal ?? 0;
                    ws.Cell(row, 19).Value = det.MtoIgv ?? 0;
                    ws.Cell(row, 20).Value = det.MtoRenta ?? 0;
                    if (det.TieneDetraccion) ws.Cell(row, 21).Value = det.PorcDetraccion ?? 0; else ws.Cell(row, 21).Value = "-";
                    ws.Cell(row, 22).Value = det.MtoDetraccion ?? 0;
                    ws.Cell(row, 23).Value = det.MtoTotal ?? 0;
                    ws.Cell(row, 24).Value = string.IsNullOrEmpty(det.CodSapCpm) ? "-" : det.CodSapCpm;
                    ws.Cell(row, 25).Value = string.IsNullOrEmpty(det.CodSapDetrac) ? "-" : det.CodSapDetrac;

                    // Pago informado por HHMM (Req 08)
                    var tienePago = pagos.TryGetValue(det.IdProduccion, out var pago);
                    var pagada = tienePago || det.Estado == EstadoDescripcion.Produccion.FacturaPagada;
                    ws.Cell(row, 26).Value = pagada ? "Pagado" : "Pendiente";
                    ws.Cell(row, 27).Value = tienePago && pago!.FechaPago.HasValue ? pago.FechaPago.Value.ToString("dd/MM/yyyy") : "-";
                    ws.Cell(row, 28).Value = tienePago && !string.IsNullOrEmpty(pago!.NumeroOperacion) ? pago.NumeroOperacion : "-";
                    if (tienePago && pago!.MontoDescuento.HasValue) ws.Cell(row, 29).Value = pago.MontoDescuento.Value; else ws.Cell(row, 29).Value = "-";
                    if (tienePago && pago!.MontoRetencion.HasValue) ws.Cell(row, 30).Value = pago.MontoRetencion.Value; else ws.Cell(row, 30).Value = "-";
                    if (tienePago && pago!.MontoPagado.HasValue)    ws.Cell(row, 31).Value = pago.MontoPagado.Value;    else ws.Cell(row, 31).Value = "-";

                    foreach (var c in new[] { 18, 19, 20, 21, 23, 29, 30, 31 })
                        ws.Cell(row, c).Style.NumberFormat.Format = "#,##0.00";
                    // Detraccion en cero se muestra como "-" (la suma sigue siendo numerica)
                    ws.Cell(row, 22).Style.NumberFormat.Format = "#,##0.00;-#,##0.00;\"-\"";
                    foreach (var c in new[] { 3, 8, 9, 16, 21, 24, 25, 26, 27, 28 })
                        ws.Cell(row, c).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                    foreach (var c in new[] { 29, 30, 31 })
                        ws.Cell(row, c).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;

                    EstiloFila(ws, row, nCols, bg);

                    sSub += det.MtoSubtotal ?? 0; sIgv += det.MtoIgv ?? 0; sRenta += det.MtoRenta ?? 0; sTotal += det.MtoTotal ?? 0;
                    if (pagada) nPagadas++; else nPendientes++;
                    if (tienePago) sPagado += pago!.MontoPagado ?? 0;
                    cnt++; row++;
                }

                resumen.Add((o.NumeroOrdenPago ?? "-", o.FechaGeneracion, EstadoDescripcion.OrdenPago.GetDescripcion(o.Estado),
                             o.NombreBanco ?? "-", o.NombreSede ?? "-", o.CantLiquidaciones ?? 0, detalles.Count,
                             sSub, sIgv, sRenta, sTotal, nPagadas, nPendientes, sPagado));
            }

            if (row > rH + 1)
            {
                ws.Range(rH, 1, row - 1, nCols).SetAutoFilter();
                ws.Cell(row, 17).Value = "TOTAL:";
                ws.Cell(row, 17).Style.Font.Bold = true;
                ws.Cell(row, 17).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
                foreach (var tc in new[] { 18, 19, 20, 22, 23, 29, 30, 31 })
                {
                    ws.Cell(row, tc).FormulaA1 = $"SUM({ws.Cell(rH + 1, tc).Address}:{ws.Cell(row - 1, tc).Address})";
                    ws.Cell(row, tc).Style.NumberFormat.Format = "#,##0.00";
                    ws.Cell(row, tc).Style.Font.Bold = true;
                    ws.Cell(row, tc).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                }
                ws.Range(row, 1, row, nCols).Style.Fill.BackgroundColor = colorTotal;
            }
            else
            {
                ws.Range(row, 1, row, nCols).Merge();
                ws.Cell(row, 1).Value = "No hay órdenes de pago generadas en el rango de fechas indicado.";
                ws.Cell(row, 1).Style.Font.Italic = true;
            }
            ws.Columns().AdjustToContents(5, 60);
            ws.Column(1).Width = 6;
            ws.SheetView.FreezeRows(rH);

            // ----------------------------------------------------------------
            // HOJA 2 - Resumen por Orden
            // ----------------------------------------------------------------
            var ws2 = workbook.Worksheets.Add("Resumen por Orden");
            var hdrs2 = new[] { "#", "N° Orden de Pago", "Sede", "F. Generación", "Estado", "Banco", "Liquidaciones", "Facturas",
                                "Sub Total S/.", "IGV S/.", "Imp. Renta S/.", "Total S/.",
                                "Facturas Pagadas", "Facturas Pendientes", "Total Pagado S/." };
            int nCols2 = hdrs2.Length;
            EncabezadoReporte(ws2, nCols2, "Resumen por Orden de Pago", subtitulo, imagePath, colorHeader);
            EncabezadoTabla(ws2, rH, hdrs2, 12, colorHeader, colorHeaderPago);

            int row2 = rH + 1;
            int cnt2 = 1;
            foreach (var r in resumen)
            {
                var bg = cnt2 % 2 == 0 ? colorAlt : XLColor.White;
                ws2.Cell(row2, 1).Value  = cnt2;
                ws2.Cell(row2, 2).Value  = r.Numero;
                ws2.Cell(row2, 3).Value  = r.Sede;
                ws2.Cell(row2, 4).Value  = r.Fecha?.ToString("dd/MM/yyyy") ?? "-";
                ws2.Cell(row2, 5).Value  = r.Estado;
                ws2.Cell(row2, 6).Value  = r.Banco;
                ws2.Cell(row2, 7).Value  = r.Liquidaciones;
                ws2.Cell(row2, 8).Value  = r.Facturas;
                ws2.Cell(row2, 9).Value  = r.Sub;
                ws2.Cell(row2, 10).Value = r.Igv;
                ws2.Cell(row2, 11).Value = r.Renta;
                ws2.Cell(row2, 12).Value = r.Total;
                ws2.Cell(row2, 13).Value = r.Pagadas;
                ws2.Cell(row2, 14).Value = r.Pendientes;
                ws2.Cell(row2, 15).Value = r.TotalPagado;
                foreach (var c in new[] { 9, 10, 11, 12, 15 })
                    ws2.Cell(row2, c).Style.NumberFormat.Format = "#,##0.00";
                foreach (var c in new[] { 4, 7, 8, 13, 14 })
                    ws2.Cell(row2, c).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                EstiloFila(ws2, row2, nCols2, bg);
                cnt2++; row2++;
            }

            if (row2 > rH + 1)
            {
                ws2.Range(rH, 1, row2 - 1, nCols2).SetAutoFilter();
                ws2.Cell(row2, 6).Value = "TOTAL:";
                ws2.Cell(row2, 6).Style.Font.Bold = true;
                ws2.Cell(row2, 6).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
                foreach (var tc in new[] { 7, 8, 9, 10, 11, 12, 13, 14, 15 })
                {
                    ws2.Cell(row2, tc).FormulaA1 = $"SUM({ws2.Cell(rH + 1, tc).Address}:{ws2.Cell(row2 - 1, tc).Address})";
                    ws2.Cell(row2, tc).Style.NumberFormat.Format = tc >= 9 && tc <= 12 || tc == 15 ? "#,##0.00" : "#,##0";
                    ws2.Cell(row2, tc).Style.Font.Bold = true;
                    ws2.Cell(row2, tc).Style.Alignment.Horizontal = tc is 7 or 8 or 13 or 14
                        ? XLAlignmentHorizontalValues.Center : XLAlignmentHorizontalValues.Right;
                    ws2.Cell(row2, tc).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                }
                ws2.Range(row2, 1, row2, nCols2).Style.Fill.BackgroundColor = colorTotal;
            }
            else
            {
                ws2.Range(row2, 1, row2, nCols2).Merge();
                ws2.Cell(row2, 1).Value = "No hay órdenes de pago generadas en el rango de fechas indicado.";
                ws2.Cell(row2, 1).Style.Font.Italic = true;
            }
            ws2.Columns().AdjustToContents(5, 60);
            ws2.Column(1).Width = 6;
            ws2.SheetView.FreezeRows(rH);

            using var ms = new MemoryStream();
            workbook.SaveAs(ms);
            _logger.LogInformation("Excel detalle de facturas por ordenes de pago: sede {Sede}, {Desde} a {Hasta}, {Ordenes} ordenes, {Filas} facturas",
                idSede?.ToString() ?? "Todas", desde.Value.ToString("yyyy-MM-dd"), hasta.Value.ToString("yyyy-MM-dd"), listaOrdenes.Count, cnt - 1);
            return File(ms.ToArray(),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"DetalleFacturas_OrdenesPago_{desde.Value:yyyyMMdd}_{hasta.Value:yyyyMMdd}.xlsx");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al exportar el detalle de facturas por ordenes de pago");
            return StatusCode(500, "Error al generar el reporte Excel.");
        }
    }

    // Logo, titulo y subtitulo del reporte (filas 1 a 3)
    private static void EncabezadoReporte(ClosedXML.Excel.IXLWorksheet ws, int nCols, string titulo, string subtitulo, string imagePath, ClosedXML.Excel.XLColor colorHeader)
    {
        ws.Row(1).Height = 36;
        ws.Range(1, 1, 1, nCols).Merge();
        if (System.IO.File.Exists(imagePath))
        {
            using var img = new FileStream(imagePath, FileMode.Open, FileAccess.Read);
            ws.AddPicture(img).MoveTo(ws.Cell("A1")).WithSize(120, 32);
        }

        ws.Range(2, 1, 2, nCols).Merge();
        ws.Cell(2, 1).Value = titulo;
        ws.Cell(2, 1).Style.Font.Bold = true;
        ws.Cell(2, 1).Style.Font.FontSize = 14;
        ws.Cell(2, 1).Style.Alignment.Horizontal = ClosedXML.Excel.XLAlignmentHorizontalValues.Center;
        ws.Cell(2, 1).Style.Fill.BackgroundColor = colorHeader;
        ws.Cell(2, 1).Style.Font.FontColor = ClosedXML.Excel.XLColor.White;
        ws.Row(2).Height = 22;

        ws.Range(3, 1, 3, nCols).Merge();
        ws.Cell(3, 1).Value = subtitulo;
        ws.Cell(3, 1).Style.Font.Italic = true;
        ws.Cell(3, 1).Style.Font.FontSize = 9;
    }

    // Fila de encabezados de la tabla; desdeVerde = indice (base 0) desde el que las columnas van en verde (pago)
    private static void EncabezadoTabla(ClosedXML.Excel.IXLWorksheet ws, int fila, string[] headers, int desdeVerde, ClosedXML.Excel.XLColor gris, ClosedXML.Excel.XLColor verde)
    {
        ws.Row(fila).Height = 28;
        for (int i = 0; i < headers.Length; i++)
        {
            var c = ws.Cell(fila, i + 1);
            c.Value = headers[i];
            c.Style.Font.Bold = true;
            c.Style.Font.FontSize = 9;
            c.Style.Alignment.Horizontal = ClosedXML.Excel.XLAlignmentHorizontalValues.Center;
            c.Style.Alignment.Vertical   = ClosedXML.Excel.XLAlignmentVerticalValues.Center;
            c.Style.Alignment.WrapText   = true;
            c.Style.Fill.BackgroundColor = i >= desdeVerde ? verde : gris;
            c.Style.Font.FontColor       = ClosedXML.Excel.XLColor.White;
            c.Style.Border.OutsideBorder = ClosedXML.Excel.XLBorderStyleValues.Thin;
        }
    }

    // Estilo comun de una fila de datos
    private static void EstiloFila(ClosedXML.Excel.IXLWorksheet ws, int fila, int nCols, ClosedXML.Excel.XLColor bg)
    {
        ws.Row(fila).Height = 15;
        for (int c = 1; c <= nCols; c++)
        {
            ws.Cell(fila, c).Style.Font.FontSize = 9;
            ws.Cell(fila, c).Style.Fill.BackgroundColor = bg;
            ws.Cell(fila, c).Style.Border.OutsideBorder = ClosedXML.Excel.XLBorderStyleValues.Thin;
            ws.Cell(fila, c).Style.Border.OutsideBorderColor = ClosedXML.Excel.XLColor.FromHtml("#dee2e6");
            ws.Cell(fila, c).Style.Alignment.Vertical = ClosedXML.Excel.XLAlignmentVerticalValues.Center;
        }
    }

    /// <summary>
    /// Anula una orden de pago en estado DEVUELTO y revierte las producciones a FACTURA_LIQUIDADA.
    ///
    /// <author>ADG Antonio</author>
    /// <created>2026-04-02</created>
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Anular([FromForm] string guid)
    {
        try
        {
            var idUsuario = GetCurrentUserId();
            if (!idUsuario.HasValue)
                return Json(new { success = false, message = "Usuario no autenticado." });

            var ordenPago = await _ordenPagoService.GetByGuidAsync(guid);
            if (ordenPago == null)
                return Json(new { success = false, message = "Orden de pago no encontrada." });

            var estadosAnulables = new[] { EstadoDescripcion.OrdenPago.Devuelto, EstadoDescripcion.OrdenPago.AprobacionPendiente };
            if (!estadosAnulables.Contains(ordenPago.Estado))
                return Json(new { success = false, message = "Solo se pueden anular órdenes en estado Aprobación Pendiente o Devuelto." });

            var resultado = await _ordenPagoService.AnularAsync(guid, idUsuario.Value);
            if (!resultado)
                return Json(new { success = false, message = "No se pudo anular la orden de pago." });

            await _bitacoraService.CreateBitacoraAsync(new CreateBitacoraDto
            {
                Entidad = "SHM_ORDEN_PAGO",
                IdEntidad = ordenPago.IdOrdenPago,
                Accion = EstadoDescripcion.OrdenPago.Anulado,
                Descripcion = $"Orden de Pago anulada: {ordenPago.NumeroOrdenPago}. Las producciones asociadas fueron revertidas a Factura Liquidada.",
                FechaAccion = DateTime.Now
            }, idUsuario.Value);

            _logger.LogInformation("Orden de pago {NumeroOrden} anulada por usuario {IdUsuario}", ordenPago.NumeroOrdenPago, idUsuario);

            return Json(new { success = true, message = "Orden de pago anulada correctamente." });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al anular orden de pago {Guid}", guid);
            return Json(new { success = false, message = "Error al anular la orden de pago." });
        }
    }

    private int? GetCurrentUserId()
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!string.IsNullOrEmpty(userIdClaim) && int.TryParse(userIdClaim, out int userId))
            return userId;
        return null;
    }

    private int? GetCurrentUserIdSede()
    {
        var sedeIdClaim = User.FindFirstValue("IdSede");
        if (!string.IsNullOrEmpty(sedeIdClaim) && int.TryParse(sedeIdClaim, out int idSede) && idSede > 0)
            return idSede;
        return null;
    }
}
