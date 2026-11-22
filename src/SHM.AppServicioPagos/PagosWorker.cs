using SHM.AppDomain.DTOs.PagoSincronizacion;
using SHM.AppDomain.Interfaces.Services;

namespace SHM.AppServicioPagos;

/// <summary>
/// Ejecuta periodicamente la sincronizacion de pagos con SAP y el aviso de pago.
/// Los parametros (encendido, intervalo, horario, aviso) se leen de SHM_PARAMETRO en cada ciclo,
/// asi que se cambian sin reiniciar el servicio.
/// Si el proceso falla varias veces seguidas, avisa por correo una sola vez a los correos del parametro
/// SINCRONIZACION_PAGOS_EMAILS.
///
/// <author>ADG Antonio</author>
/// <created>2026-11-20</created>
/// </summary>
public class PagosWorker : BackgroundService
{
    private static readonly TimeSpan EsperaInicial = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan EsperaPorDefecto = TimeSpan.FromMinutes(30);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<PagosWorker> _logger;

    private int _fallasSeguidas;
    private bool _alertaEnviada;
    private SincronizacionPagosConfigDto? _ultimaConfig;

    public PagosWorker(IServiceScopeFactory scopeFactory, ILogger<PagosWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("SHM.ServicioPagos iniciado. Primera ejecucion en {Segundos} segundos", EsperaInicial.TotalSeconds);

        try
        {
            await Task.Delay(EsperaInicial, stoppingToken);

            while (!stoppingToken.IsCancellationRequested)
            {
                var espera = await EjecutarCicloAsync(stoppingToken);
                await Task.Delay(espera, stoppingToken);
            }
        }
        catch (OperationCanceledException)
        {
            // Detencion normal del servicio
        }

        _logger.LogInformation("SHM.ServicioPagos detenido");
    }

    /// <summary>
    /// Un ciclo: lee parametros, ejecuta si corresponde y devuelve cuanto esperar al siguiente.
    /// Nunca lanza (salvo cancelacion): una falla no debe detener el servicio.
    /// </summary>
    private async Task<TimeSpan> EjecutarCicloAsync(CancellationToken ct)
    {
        var espera = _ultimaConfig != null ? TimeSpan.FromMinutes(_ultimaConfig.IntervaloMinutos) : EsperaPorDefecto;

        try
        {
            using var scope = _scopeFactory.CreateScope();
            var servicio = scope.ServiceProvider.GetRequiredService<ISincronizacionPagosService>();

            var config = await servicio.GetConfiguracionAsync();
            _ultimaConfig = config;
            espera = TimeSpan.FromMinutes(config.IntervaloMinutos);

            _logger.LogInformation(
                "Ciclo de sincronizacion de pagos. Parametros: activo={Activo}, cada {Min} min, horario {Ini}:00-{Fin}:00, aviso a companias={Aviso}, marcado automatico={Marcado}",
                config.Activo, config.IntervaloMinutos, config.HoraInicio, config.HoraFin,
                config.AvisoActivo ? "encendido" : "apagado", config.MarcarPagada ? "encendido" : "apagado");

            if (!config.Activo)
            {
                _logger.LogInformation("Sincronizacion de pagos apagada (SINCRONIZACION_PAGOS_ACTIVO). Proxima revision en {Min} min", config.IntervaloMinutos);
                return espera;
            }

            if (!EnHorario(config))
            {
                _logger.LogInformation("Fuera del horario de ejecucion ({Ini}:00 a {Fin}:00). Proxima revision en {Min} min",
                    config.HoraInicio, config.HoraFin, config.IntervaloMinutos);
                return espera;
            }

            var resultado = await servicio.EjecutarAsync(ct);
            await RegistrarResultadoAsync(resultado, config, scope.ServiceProvider);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error en el ciclo de sincronizacion de pagos");
            await RegistrarFallaAsync("Error inesperado: " + ex.Message, _ultimaConfig);
        }

        return espera;
    }

    private static bool EnHorario(SincronizacionPagosConfigDto config)
    {
        var hora = DateTime.Now.Hour;
        return hora >= config.HoraInicio && hora < config.HoraFin;
    }

    private async Task RegistrarResultadoAsync(ResultadoSincronizacionPagosDto resultado, SincronizacionPagosConfigDto config, IServiceProvider sp)
    {
        if (!resultado.Fallo)
        {
            if (_fallasSeguidas > 0)
                _logger.LogInformation("El proceso se recupero despues de {N} ejecucion(es) con falla", _fallasSeguidas);
            _fallasSeguidas = 0;
            _alertaEnviada = false;
            return;
        }

        await RegistrarFallaAsync(resultado.MensajeFallo ?? "Falla no especificada", config, sp);
    }

    /// <summary>
    /// Cuenta la falla y, al llegar al limite de fallas seguidas, avisa una sola vez.
    /// </summary>
    private async Task RegistrarFallaAsync(string detalle, SincronizacionPagosConfigDto? config, IServiceProvider? sp = null)
    {
        _fallasSeguidas++;
        _logger.LogWarning("Sincronizacion de pagos con falla ({N} seguida/s): {Detalle}", _fallasSeguidas, detalle);

        if (config == null || _alertaEnviada || _fallasSeguidas < config.FallasParaAlerta) return;

        if (config.EmailsAlerta.Count == 0)
        {
            _logger.LogWarning("No hay correos en SINCRONIZACION_PAGOS_EMAILS: no se envia el aviso de falla");
            return;
        }

        try
        {
            using var scopeAlerta = sp == null ? _scopeFactory.CreateScope() : null;
            var proveedor = sp ?? scopeAlerta!.ServiceProvider;
            var email = proveedor.GetRequiredService<IEmailService>();

            var enviado = await email.EnviarEmailAlertaProcesoAsync(
                config.EmailsAlerta,
                "Falla en la sincronización de pagos con SAP",
                $"El proceso de sincronización de pagos con SAP falló {_fallasSeguidas} veces seguidas.\n" +
                $"Último error: {detalle}\n" +
                "Revise la conexión con SAP y el log del servicio SHM.ServicioPagos. " +
                "No se enviarán más avisos de esta falla hasta que el proceso se recupere.");

            _alertaEnviada = enviado;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudo enviar el aviso de falla del proceso");
        }
    }
}
