using Microsoft.Extensions.Logging;
using SHM.AppDomain.DTOs.PagoInterface;
using SHM.AppDomain.Interfaces.Repositories;
using SHM.AppDomain.Interfaces.Services;

namespace SHM.AppApplication.Services;

/// <summary>
/// Consulta del pago informado por HHMM para los portales (Req 08).
///
/// <author>ADG Antonio</author>
/// <created>2026-12-02</created>
/// </summary>
public class DetallePagoService : IDetallePagoService
{
    private readonly IProduccionPagoRepository _repository;
    private readonly ILogger<DetallePagoService> _logger;

    public DetallePagoService(IProduccionPagoRepository repository, ILogger<DetallePagoService> logger)
    {
        _repository = repository;
        _logger = logger;
    }

    public async Task<DetallePagoDto?> ObtenerAsync(int idProduccion)
    {
        try
        {
            var pago = (await _repository.GetDetallesPagoAsync(new[] { idProduccion })).FirstOrDefault();
            if (pago == null) return null;

            pago.Descuentos = await _repository.GetDescuentosAsync(idProduccion);
            return pago;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudo leer el detalle del pago. IdProduccion {IdProduccion}", idProduccion);
            return null;
        }
    }

    public async Task<Dictionary<int, DetallePagoDto>> ObtenerResumenAsync(IEnumerable<int> idsProduccion)
    {
        try
        {
            return (await _repository.GetDetallesPagoAsync(idsProduccion)).ToDictionary(p => p.IdProduccion);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudo leer el resumen de pagos");
            return new Dictionary<int, DetallePagoDto>();
        }
    }
}
