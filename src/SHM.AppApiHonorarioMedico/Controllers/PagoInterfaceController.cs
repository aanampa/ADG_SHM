using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using SHM.AppDomain.DTOs.Common;
using SHM.AppDomain.DTOs.PagoInterface;
using SHM.AppDomain.Interfaces.Services;

namespace SHM.AppApiHonorarioMedico.Controllers;

/// <summary>
/// API para que HHMM informe los datos del pago de los comprobantes y sus descuentos (Req 08).
/// Comparte la ruta de ProduccionInterfaceController. No usa [ApiController] a proposito: asi un JSON
/// mal formado responde con el formato ApiResponseDto en lugar del error por defecto de ASP.NET.
///
/// <author>ADG Antonio</author>
/// <created>2026-12-02</created>
/// </summary>
[Route("api/ProduccionInterface")]
[Produces("application/json")]
public class PagoInterfaceController : ControllerBase
{
    private const int MaxRegistros = 1000;
    private const int IdUsuarioInterface = 1;

    private readonly IPagoInterfaceService _pagoInterfaceService;
    private readonly ILogger<PagoInterfaceController> _logger;

    public PagoInterfaceController(IPagoInterfaceService pagoInterfaceService, ILogger<PagoInterfaceController> logger)
    {
        _pagoInterfaceService = pagoInterfaceService;
        _logger = logger;
    }

    /// <summary>
    /// Registra el pago de varios comprobantes. Las facturas pagadas pasan a FACTURA_PAGADA.
    /// Retorna el detalle de estado de cada registro recibido.
    /// </summary>
    [HttpPost("pagos")]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(ApiResponseDto<InterfacePagoResultDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponseDto<InterfacePagoResultDto>), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ApiResponseDto<InterfacePagoResultDto>>> RegistrarPagos([FromBody] List<InterfacePagoDto?>? pagos)
    {
        try
        {
            if (!ModelState.IsValid)
            {
                var errores = ModelState
                    .SelectMany(e => e.Value!.Errors.Select(x => $"{e.Key}: {(string.IsNullOrEmpty(x.ErrorMessage) ? x.Exception?.Message : x.ErrorMessage)}"))
                    .ToList();
                _logger.LogWarning("Registro de pagos rechazado: JSON no valido. {Errores}", string.Join(" | ", errores));
                return BadRequest(ApiResponseDto<InterfacePagoResultDto>.Error("Error de validacion.",
                    errores.Select(e => "El cuerpo de la solicitud no es un JSON valido: " + e).ToList()));
            }

            if (pagos == null || pagos.Count == 0)
                return BadRequest(ApiResponseDto<InterfacePagoResultDto>.Error("Error de validacion.", "La coleccion de pagos no puede estar vacia"));

            if (pagos.Count > MaxRegistros)
                return BadRequest(ApiResponseDto<InterfacePagoResultDto>.Error("Error de validacion.", $"El maximo es {MaxRegistros} registros por llamada"));

            _logger.LogInformation("Inicio de registro de pagos mediante interface. Datos: {DatosJson}", JsonSerializer.Serialize(pagos));

            var resultado = await _pagoInterfaceService.RegistrarPagosAsync(pagos, IdUsuarioInterface);

            _logger.LogInformation("Pagos procesados: {Total}, Creados: {Creados}, Actualizados: {Actualizados}, Obviados: {Obviados}, Errores: {Errores}. Resultado: {Resultado}",
                resultado.TotalProcesados, resultado.CantidadCreados, resultado.CantidadActualizados,
                resultado.CantidadObviados, resultado.CantidadErrores, JsonSerializer.Serialize(resultado));

            return Ok(ApiResponseDto<InterfacePagoResultDto>.Success(resultado, "Correcto."));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al registrar pagos mediante interface");
            return StatusCode(StatusCodes.Status500InternalServerError,
                ApiResponseDto<InterfacePagoResultDto>.Error("Error interno del servidor.", "Revise el log del API"));
        }
    }
}
