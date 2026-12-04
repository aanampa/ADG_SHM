using System.Globalization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using SHM.AppDomain.Constants;
using SHM.AppDomain.DTOs.PagoSincronizacion;
using SHM.AppDomain.Interfaces.Repositories;
using SHM.AppDomain.Interfaces.Services;

namespace SHM.AppApplication.Services;

/// <summary>
/// Proceso de sincronizacion de pagos con SAP y aviso de pago a las companias medicas.
///
/// Una ejecucion:
///  1. Consulta a SAP (DatosFacturaSet), una por una, las facturas en orden de pago aprobada
///     cuyo pago aun no figura como PAGADA, y guarda los datos del pago (PAGO_*).
///  2. Si el aviso esta encendido, envia un correo por compania con las facturas que SAP
///     informa como PAGADA y que aun no se avisaron (PAGO_FECHA_NOTIFICACION nula).
///
/// No cambia el estado de la factura ni de la orden: Tesoreria las registra como pagadas.
/// Solo se ejecuta una a la vez dentro del mismo proceso.
///
/// Desde el Req 08 el paso 1 esta comentado: los datos del pago los informa HHMM.
///
/// <author>ADG Antonio</author>
/// <created>2026-11-20</created>
/// </summary>
public class SincronizacionPagosService : ISincronizacionPagosService
{
    private const int IdUsuarioSistema = 1;
    private const int ErroresSeguidosParaAbandonar = 5;

    private static readonly SemaphoreSlim _ejecucionEnCurso = new(1, 1);

    private readonly IPagoSincronizacionRepository _repository;
    private readonly ISapApiService _sapApiService;
    private readonly IProduccionRepository _produccionRepository;
    private readonly IParametroService _parametroService;
    private readonly IEmailService _emailService;
    private readonly IAvisoPagoService _avisoPagoService;
    private readonly IPagoBitacoraService _pagoBitacora;
    private readonly IOrdenPagoRepository _ordenPagoRepository;
    private readonly IConfiguration _configuration;
    private readonly ILogger<SincronizacionPagosService> _logger;

    public SincronizacionPagosService(
        IPagoSincronizacionRepository repository,
        ISapApiService sapApiService,
        IProduccionRepository produccionRepository,
        IParametroService parametroService,
        IEmailService emailService,
        IAvisoPagoService avisoPagoService,
        IPagoBitacoraService pagoBitacora,
        IOrdenPagoRepository ordenPagoRepository,
        IConfiguration configuration,
        ILogger<SincronizacionPagosService> logger)
    {
        _repository = repository;
        _sapApiService = sapApiService;
        _produccionRepository = produccionRepository;
        _parametroService = parametroService;
        _emailService = emailService;
        _avisoPagoService = avisoPagoService;
        _pagoBitacora = pagoBitacora;
        _ordenPagoRepository = ordenPagoRepository;
        _configuration = configuration;
        _logger = logger;
    }

    // ───────────────────────── Configuracion ─────────────────────────

    public async Task<SincronizacionPagosConfigDto> GetConfiguracionAsync()
    {
        var config = new SincronizacionPagosConfigDto
        {
            Activo = Logico(await Valor("SINCRONIZACION_PAGOS_ACTIVO"), true),
            IntervaloMinutos = Entero(await Valor("SINCRONIZACION_PAGOS_INTERVALO_MIN"), 30, 1, 1440),
            HoraInicio = Entero(await Valor("SINCRONIZACION_PAGOS_HORA_INICIO"), 7, 0, 23),
            HoraFin = Entero(await Valor("SINCRONIZACION_PAGOS_HORA_FIN"), 20, 1, 24),
            PausaMs = Entero(await Valor("SINCRONIZACION_PAGOS_PAUSA_MS"), 200, 0, 10000),
            AvisoActivo = Logico(await Valor("SINCRONIZACION_PAGOS_AVISO_ACTIVO"), false),
            MarcarPagada = Logico(await Valor("SINCRONIZACION_PAGOS_MARCAR_PAGADA"), false),
            FallasParaAlerta = Entero(await Valor("SINCRONIZACION_PAGOS_FALLAS_ALERTA"), 3, 1, 100)
        };

        var desde = await Valor("SINCRONIZACION_PAGOS_AVISO_DESDE");
        if (!string.IsNullOrWhiteSpace(desde))
        {
            if (DateTime.TryParseExact(desde.Trim(), "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fecha))
                config.AvisoDesde = fecha;
            else
                _logger.LogWarning("SINCRONIZACION_PAGOS_AVISO_DESDE '{Valor}' no tiene el formato dd/MM/yyyy: se ignora", desde);
        }

        config.EmailsAlerta = (await Valor("SINCRONIZACION_PAGOS_EMAILS") ?? string.Empty)
            .Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();

        return config;
    }

    private async Task<string?> Valor(string codigo)
    {
        try
        {
            var parametro = await _parametroService.GetParametroByCodigoAsync(codigo);
            return parametro?.Valor;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "No se pudo leer el parametro {Codigo}; se usa el valor por defecto", codigo);
            return null;
        }
    }

    private static bool Logico(string? valor, bool porDefecto)
    {
        if (string.IsNullOrWhiteSpace(valor)) return porDefecto;
        return valor.Trim().ToUpperInvariant() is "S" or "SI" or "1" or "TRUE";
    }

    private static int Entero(string? valor, int porDefecto, int min, int max)
        => int.TryParse(valor?.Trim(), out var n) && n >= min && n <= max ? n : porDefecto;

    // ───────────────────────── Ejecucion ─────────────────────────

    public async Task<ResultadoSincronizacionPagosDto> EjecutarAsync(CancellationToken cancellationToken = default)
    {
        var resultado = new ResultadoSincronizacionPagosDto();

        if (!await _ejecucionEnCurso.WaitAsync(0, cancellationToken))
        {
            resultado.MensajeFallo = "Ya hay una ejecución en curso";
            _logger.LogInformation("Sincronizacion de pagos: ya hay una ejecucion en curso, se omite");
            return resultado;
        }

        try
        {
            var config = await GetConfiguracionAsync();

            // Req 08: el pago lo informa HHMM; la consulta a SAP queda comentada
            // await SincronizarAsync(config, resultado, cancellationToken);

            if (config.MarcarPagada)
                await MarcarPagadasAsync(resultado, cancellationToken);

            if (config.AvisoActivo)
                await NotificarAsync(config, resultado, cancellationToken);

            _logger.LogInformation(
                "Sincronizacion de pagos: pendientes {Pend}, consultadas {Cons}, nuevas pagadas {Pag}, sin acreedor {SinAc}, sin comprobante {SinComp}, sin datos en SAP {SinDatos}, errores SAP {Err}, avisos {Avisos} ({Facturas} facturas), avisos con error {AvErr}, sin destinatarios {SinDest}, facturas marcadas {Marcadas}, ordenes pagadas {OrdPag}, aviso {AvisoActivo}, marcado {MarcarPagada}",
                resultado.Pendientes, resultado.Consultadas, resultado.NuevasPagadas, resultado.SinAcreedor,
                resultado.SinComprobante, resultado.SinDatosSap, resultado.ErroresSap, resultado.AvisosEnviados, resultado.FacturasAvisadas,
                resultado.AvisosConError, resultado.CompaniasSinDestinatarios, resultado.FacturasMarcadas, resultado.OrdenesPagadas,
                config.AvisoActivo ? "encendido" : "apagado", config.MarcarPagada ? "encendido" : "apagado");
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("Sincronizacion de pagos cancelada");
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error inesperado en la sincronizacion de pagos");
            resultado.Fallo = true;
            resultado.MensajeFallo = ex.Message;
        }
        finally
        {
            _ejecucionEnCurso.Release();
        }

        return resultado;
    }

    private async Task SincronizarAsync(SincronizacionPagosConfigDto config, ResultadoSincronizacionPagosDto resultado, CancellationToken ct)
    {
        var pendientes = await _repository.GetPendientesSincronizarAsync();
        resultado.Pendientes = pendientes.Count;
        _logger.LogInformation("Sincronizacion de pagos: {N} factura(s) por consultar a SAP. IdProduccion: {Ids}",
            pendientes.Count, pendientes.Count == 0 ? "(ninguna)" : string.Join(", ", pendientes.Select(p => p.IdProduccion)));
        var erroresSeguidos = 0;

        foreach (var comp in pendientes)
        {
            ct.ThrowIfCancellationRequested();

            if (string.IsNullOrWhiteSpace(comp.CodigoAcreedor))
            {
                resultado.SinAcreedor++;
                _logger.LogWarning("Sincronizacion de pagos: la compania no tiene codigo de acreedor. IdProduccion {IdProduccion}, comprobante {Serie}-{Numero}",
                    comp.IdProduccion, comp.Serie, comp.Numero);
                continue;
            }

            if (string.IsNullOrWhiteSpace(comp.Serie) || string.IsNullOrWhiteSpace(comp.Numero) ||
                comp.FechaEmision == null || string.IsNullOrWhiteSpace(comp.TipoComprobante))
            {
                resultado.SinComprobante++;
                _logger.LogWarning("Sincronizacion de pagos: comprobante incompleto. IdProduccion {IdProduccion}", comp.IdProduccion);
                continue;
            }

            var consulta = await _sapApiService.ConsultarDatosFacturaAsync(
                comp.CodigoAcreedor, comp.TipoComprobante, comp.Serie, comp.Numero, comp.FechaEmision.Value,
                comp.IdProduccion);
            var datos = consulta.Datos;

            if (consulta.NoEncontrado)
            {
                // SAP respondio "no hay datos": la consulta funciono, asi que no cuenta como falla ni corta la ejecucion
                resultado.SinDatosSap++;
                erroresSeguidos = 0;
                _logger.LogInformation("Sincronizacion de pagos: SAP no tiene datos del comprobante. IdProduccion {IdProduccion}, {Serie}-{Numero}",
                    comp.IdProduccion, comp.Serie, comp.Numero);
            }
            else if (datos == null)
            {
                resultado.ErroresSap++;
                erroresSeguidos++;
                if (erroresSeguidos >= ErroresSeguidosParaAbandonar)
                {
                    resultado.Fallo = true;
                    resultado.MensajeFallo = $"SAP no respondió en {erroresSeguidos} consultas seguidas; se abandonó la ejecución";
                    _logger.LogWarning("Sincronizacion de pagos abandonada: {N} errores de SAP seguidos", erroresSeguidos);
                    return;
                }
            }
            else
            {
                erroresSeguidos = 0;
                resultado.Consultadas++;

                var pagoFecha = ParsearFecha(datos.FechaPago);
                var pagoMonto = decimal.TryParse(datos.MontoPagado, NumberStyles.Any, CultureInfo.InvariantCulture, out var monto)
                    ? monto : (decimal?)null;

                var actualizado = await _produccionRepository.UpdateEstadoPagoAsync(
                    comp.IdProduccion, datos.EstadoPago, pagoFecha, datos.NumeroOperacion,
                    datos.Banco, datos.CtaBanDeposito, pagoMonto, IdUsuarioSistema);

                if (actualizado && EstadoPagoSap.EsPagado(datos.EstadoPago))
                {
                    resultado.NuevasPagadas++;
                    await _pagoBitacora.RegistrarPagoInformadoSapAsync(comp.IdProduccion);
                    _logger.LogInformation("Sincronizacion de pagos: factura pagada. IdProduccion {IdProduccion}, {Serie}-{Numero}, operacion {Operacion}",
                        comp.IdProduccion, comp.Serie, comp.Numero, datos.NumeroOperacion);

                    if (pagoFecha == null)
                        _logger.LogWarning("Sincronizacion de pagos: SAP informa PAGADA sin fecha de pago interpretable ('{FechaPago}'). IdProduccion {IdProduccion}",
                            datos.FechaPago, comp.IdProduccion);
                }
            }

            if (config.PausaMs > 0)
                await Task.Delay(config.PausaMs, ct);
        }

        // Si habia pendientes y SAP no respondio ninguna (solo errores reales), la ejecucion fallo
        if (resultado.Pendientes > 0 && resultado.Consultadas == 0 && resultado.SinDatosSap == 0 && resultado.ErroresSap > 0)
        {
            resultado.Fallo = true;
            resultado.MensajeFallo ??= "SAP no respondió ninguna de las consultas";
        }
    }

    /// <summary>
    /// Opcion A (Req 07): cada factura que SAP informa PAGADA pasa a FACTURA_PAGADA, sin esperar a las demas
    /// de la orden. Cuando todas las facturas de una orden estan pagadas, la orden pasa a PAGADO
    /// (misma regla que Registrar pago de Tesoreria). Solo si SINCRONIZACION_PAGOS_MARCAR_PAGADA = S.
    /// </summary>
    private async Task MarcarPagadasAsync(ResultadoSincronizacionPagosDto resultado, CancellationToken ct)
    {
        var porMarcar = await _repository.GetFacturasPorMarcarPagadasAsync();
        var ordenes = new HashSet<int>();

        foreach (var factura in porMarcar)
        {
            ct.ThrowIfCancellationRequested();

            if (string.IsNullOrWhiteSpace(factura.GuidProduccion)) continue;

            var marcada = await _produccionRepository.UpdateEstadoAsync(
                factura.GuidProduccion, EstadoDescripcion.Produccion.FacturaPagada, IdUsuarioSistema);
            if (!marcada)
            {
                _logger.LogWarning("No se pudo marcar como pagada la factura {IdProduccion} de la orden {Orden}",
                    factura.IdProduccion, factura.NumeroOrdenPago);
                continue;
            }

            resultado.FacturasMarcadas++;
            ordenes.Add(factura.IdOrdenPago);
            await _pagoBitacora.RegistrarFacturaPagadaAsync(factura.IdProduccion, IPagoBitacoraService.UsuarioSistema);
            _logger.LogInformation("Factura marcada como pagada. IdProduccion {IdProduccion}, orden {Orden}",
                factura.IdProduccion, factura.NumeroOrdenPago);
        }

        foreach (var idOrden in ordenes)
        {
            if (await _ordenPagoRepository.GetCountProduccionesNotPagadasAsync(idOrden) > 0) continue;

            if (await _ordenPagoRepository.UpdateEstadoAsync(idOrden, EstadoDescripcion.OrdenPago.Pagado, IdUsuarioSistema))
            {
                resultado.OrdenesPagadas++;
                await _pagoBitacora.RegistrarOrdenPagadaAsync(idOrden, IPagoBitacoraService.UsuarioSistema);
                _logger.LogInformation("Orden de pago {IdOrden} pasada a PAGADO: todas sus facturas estan pagadas", idOrden);
            }
        }
    }

    /// <summary>Ambiente (AppSettings:InstanceName). Solo "PROD" envia avisos a las companias; cualquier otro valor, o vacio, usa correos demo.</summary>
    private string Instancia => (_configuration["AppSettings:InstanceName"] ?? "").Trim();

    private bool EsProduccion => string.Equals(Instancia, "PROD", StringComparison.OrdinalIgnoreCase);

    /// <summary>Correos demo (AppSettings:EmailsDemo, separados por ; o ,). Solo se aceptan valores con @.</summary>
    private List<string> EmailsDemo => (_configuration["AppSettings:EmailsDemo"] ?? "")
        .Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Where(e => e.Contains('@'))
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToList();

    private async Task NotificarAsync(SincronizacionPagosConfigDto config, ResultadoSincronizacionPagosDto resultado, CancellationToken ct)
    {
        // Se avisan los pagos informados por HHMM
        // Criterio anterior (pagos consultados a SAP): _repository.GetPendientesNotificarAsync(config.AvisoDesde)
        var pendientes = await _repository.GetPendientesNotificarHhmmAsync(config.AvisoDesde);

        _logger.LogInformation("Aviso de pago: {N} factura(s) por avisar", pendientes.Count);

        // Un correo por compania y sede: el encabezado del correo lleva el nombre de la clinica
        foreach (var grupo in pendientes.GroupBy(p => (p.IdEntidadMedica, p.IdSede)))
        {
            ct.ThrowIfCancellationRequested();

            var facturas = grupo.ToList();

            foreach (var f in facturas)
                _logger.LogInformation(
                    "Aviso de pago: IdProduccion {IdProduccion}, comprobante {Serie}-{Numero}, pago del {Fecha}, operacion {Operacion}, monto {Monto}. Datos ya guardados en SHM",
                    f.IdProduccion, f.Serie, f.Numero, f.PagoFecha?.ToString("dd/MM/yyyy") ?? "-", f.PagoNumeroOperacion ?? "-", f.PagoMontoPagado?.ToString("N2") ?? "-");
            var (to, cc) = await ConstruirDestinatariosAsync(grupo.Key.IdEntidadMedica);
            string? notaPrueba = null;

            if (!EsProduccion)
            {
                // Ambiente de pruebas: el aviso NO llega a la compania, sino a los correos demo
                var reales = to.Concat(cc).Select(d => d.Email).ToList();
                if (EmailsDemo.Count == 0)
                {
                    resultado.CompaniasSinDestinatarios++;
                    _logger.LogWarning("Aviso de pago: ambiente {Instancia} sin correos demo (AppSettings:EmailsDemo). No se envia el aviso de la compania {IdEntidad}; {N} factura(s) quedan pendientes",
                        Instancia, grupo.Key.IdEntidadMedica, facturas.Count);
                    continue;
                }

                notaPrueba = $"AMBIENTE DE PRUEBAS ({Instancia}). Este correo no se envió a la compañía. " +
                             $"Destinatarios reales: {(reales.Count == 0 ? "(ninguno)" : string.Join(", ", reales))}.";
                to = EmailsDemo.Select(e => (Email: e, Nombre: "Demo")).ToList();
                cc = new List<(string Email, string Nombre)>();
                _logger.LogInformation("Aviso de pago en ambiente {Instancia}: se envia a correos demo ({Demo}) en lugar de {Reales}",
                    Instancia, string.Join(", ", EmailsDemo), reales.Count == 0 ? "(ninguno)" : string.Join(", ", reales));
            }

            if (to.Count == 0)
            {
                resultado.CompaniasSinDestinatarios++;
                _logger.LogWarning("Aviso de pago: la compania {IdEntidad} ({RazonSocial}) no tiene usuarios con correo; {N} factura(s) quedan pendientes de avisar",
                    grupo.Key.IdEntidadMedica, facturas[0].RazonSocial, facturas.Count);
                continue;
            }

            try
            {
                await _avisoPagoService.AgregarDetalleAsync(facturas);
            }
            catch (Exception ex)
            {
                resultado.AvisosConError++;
                _logger.LogError(ex, "Aviso de pago: no se pudo leer el detalle del pago; no se envia. Compania {IdEntidad}, sede {IdSede}",
                    grupo.Key.IdEntidadMedica, grupo.Key.IdSede);
                continue;
            }

            var enviado = await _emailService.EnviarEmailPagoFacturaAsync(
                to, cc, facturas[0].RazonSocial ?? string.Empty, facturas[0].Ruc, facturas, grupo.Key.IdEntidadMedica, notaPrueba);

            if (!enviado)
            {
                resultado.AvisosConError++;
                continue;
            }

            resultado.AvisosEnviados++;
            resultado.FacturasAvisadas += facturas.Count;

            foreach (var factura in facturas)
                await _pagoBitacora.RegistrarAvisoPagoAsync(factura.IdProduccion);

            try
            {
                await _repository.MarcarNotificadasAsync(facturas.Select(f => f.IdProduccion));
            }
            catch (Exception ex)
            {
                // El correo ya salio: si no se marca, se repetiria en la proxima ejecucion
                _logger.LogError(ex, "Aviso de pago: el correo se envio pero no se pudo marcar como avisado. Compania {IdEntidad}", grupo.Key.IdEntidadMedica);
            }
        }

        if (resultado.AvisosConError > 0 && resultado.AvisosEnviados == 0)
        {
            resultado.Fallo = true;
            resultado.MensajeFallo ??= $"No se pudo enviar ninguno de los avisos de pago ({resultado.AvisosConError} con error)";
        }
    }

    /// <summary>
    /// Usuarios activos con correo (Para) y contactos activos con correo (CC), sin repetidos.
    /// </summary>
    private async Task<(List<(string Email, string Nombre)> To, List<(string Email, string Nombre)> Cc)>
        ConstruirDestinatariosAsync(int idEntidadMedica)
    {
        return await _avisoPagoService.ConstruirDestinatariosAsync(idEntidadMedica);
    }

    /// <summary>
    /// Fecha de pago de SAP: acepta texto de fecha y el formato OData "/Date(milisegundos)/".
    /// </summary>
    private static DateTime? ParsearFecha(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto)) return null;
        var t = texto.Trim();

        if (t.StartsWith("/Date(", StringComparison.Ordinal))
        {
            var inicio = 6;
            var fin = t.IndexOfAny(new[] { '+', '-', ')' }, inicio + 1);
            if (fin > inicio && long.TryParse(t.AsSpan(inicio, fin - inicio), out var ms))
                return DateTimeOffset.FromUnixTimeMilliseconds(ms).UtcDateTime.Date;
            return null;
        }

        return DateTime.TryParse(t, CultureInfo.InvariantCulture, DateTimeStyles.None, out var fecha) ? fecha : null;
    }
}
