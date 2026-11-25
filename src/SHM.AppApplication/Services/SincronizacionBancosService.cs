using Microsoft.Extensions.Logging;
using SHM.AppDomain.DTOs.Banco;
using SHM.AppDomain.DTOs.Bitacora;
using SHM.AppDomain.Interfaces.Services;

namespace SHM.AppApplication.Services;

/// <summary>
/// Sincroniza el catalogo de bancos (SHM_BANCO) con SAP (COD_BANCOSet).
/// Crea los bancos que faltan, comparando por el codigo del banco. No modifica ni elimina los existentes.
///
/// <author>ADG Antonio</author>
/// <created>2026-11-22</created>
/// </summary>
public class SincronizacionBancosService : ISincronizacionBancosService
{
    private readonly ISapApiService _sapApiService;
    private readonly IBancoService _bancoService;
    private readonly IBitacoraService _bitacoraService;
    private readonly ILogger<SincronizacionBancosService> _logger;

    public SincronizacionBancosService(
        ISapApiService sapApiService,
        IBancoService bancoService,
        IBitacoraService bitacoraService,
        ILogger<SincronizacionBancosService> logger)
    {
        _sapApiService = sapApiService;
        _bancoService = bancoService;
        _bitacoraService = bitacoraService;
        _logger = logger;
    }

    public async Task<SincronizarBancosResultDto> SincronizarAsync(int idUsuario)
    {
        var resultado = new SincronizarBancosResultDto();

        _logger.LogInformation("Inicio de sincronizacion de bancos desde SAP. Usuario {IdUsuario}", idUsuario);

        var bancosSap = await _sapApiService.GetBancosAsync();

        if (bancosSap == null || bancosSap.Count == 0)
        {
            _logger.LogWarning("No se obtuvieron bancos desde SAP");
            resultado.MensajeError = "No se obtuvieron bancos desde SAP.";
            return resultado;
        }

        _logger.LogInformation("Se obtuvieron {Count} bancos desde SAP", bancosSap.Count);

        foreach (var bancoSap in bancosSap)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(bancoSap.CodigoBanco))
                {
                    resultado.CantidadErrores++;
                    resultado.Detalle.Add(new SincronizarBancoDetalleDto
                    {
                        CodigoBanco = "(vacio)",
                        NombreBanco = bancoSap.DescripcionBanco,
                        Estado = "ER",
                        Mensaje = "Codigo de banco vacio"
                    });
                    continue;
                }

                var codigo = bancoSap.CodigoBanco.Trim();

                var bancoExistente = await _bancoService.GetBancoByCodigoAsync(codigo);
                if (bancoExistente != null)
                {
                    resultado.CantidadObviados++;
                    resultado.Detalle.Add(new SincronizarBancoDetalleDto
                    {
                        CodigoBanco = codigo,
                        NombreBanco = bancoSap.DescripcionBanco,
                        Estado = "OK",
                        Mensaje = "Ya existe"
                    });
                    continue;
                }

                await _bancoService.CreateBancoAsync(new CreateBancoDto
                {
                    CodigoBanco = codigo,
                    NombreBanco = bancoSap.DescripcionBanco ?? string.Empty
                }, idUsuario);

                resultado.CantidadCreados++;
                resultado.Detalle.Add(new SincronizarBancoDetalleDto
                {
                    CodigoBanco = codigo,
                    NombreBanco = bancoSap.DescripcionBanco,
                    Estado = "OK",
                    Mensaje = "Creado"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al sincronizar banco {CodigoBanco}", bancoSap.CodigoBanco);
                resultado.CantidadErrores++;
                resultado.Detalle.Add(new SincronizarBancoDetalleDto
                {
                    CodigoBanco = bancoSap.CodigoBanco,
                    NombreBanco = bancoSap.DescripcionBanco,
                    Estado = "ER",
                    Mensaje = ex.Message
                });
            }
        }

        resultado.TotalProcesados = bancosSap.Count;

        _logger.LogInformation(
            "Sincronizacion de bancos finalizada. Total: {Total}, Creados: {Creados}, Existentes: {Existentes}, Errores: {Errores}",
            resultado.TotalProcesados, resultado.CantidadCreados, resultado.CantidadObviados, resultado.CantidadErrores);

        await RegistrarBitacoraAsync(resultado, idUsuario);
        return resultado;
    }

    /// <summary>La bitacora nunca debe impedir la sincronizacion.</summary>
    private async Task RegistrarBitacoraAsync(SincronizarBancosResultDto r, int idUsuario)
    {
        try
        {
            await _bitacoraService.CreateBitacoraAsync(new CreateBitacoraDto
            {
                Entidad = "SHM_BANCO",
                IdEntidad = 0,
                Accion = "SINCRONIZAR_BANCOS",
                Descripcion = $"Sincronizacion de bancos con SAP: {r.CantidadCreados} creado(s), {r.CantidadObviados} ya existian, {r.CantidadErrores} con error",
                FechaAccion = DateTime.Now
            }, idUsuario);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudo registrar la bitacora de la sincronizacion de bancos");
        }
    }
}
