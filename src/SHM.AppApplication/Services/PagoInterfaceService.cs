using System.Globalization;
using Microsoft.Extensions.Logging;
using SHM.AppDomain.Constants;
using SHM.AppDomain.DTOs.Bitacora;
using SHM.AppDomain.DTOs.PagoInterface;
using SHM.AppDomain.Entities;
using SHM.AppDomain.Interfaces.Repositories;
using SHM.AppDomain.Interfaces.Services;

namespace SHM.AppApplication.Services;

/// <summary>
/// Registro de los pagos informados por HHMM (Req 08). Cada registro es el pago de un comprobante con sus
/// descuentos: se valida, se ubica la factura, se guarda y la factura pasa a FACTURA_PAGADA. Cuando todas
/// las facturas de una orden estan pagadas, la orden pasa a PAGADO. El correo a la compania lo envia el
/// servicio de pagos.
///
/// <author>ADG Antonio</author>
/// <created>2026-12-02</created>
/// </summary>
public class PagoInterfaceService : IPagoInterfaceService
{
    private const string FormatoFecha = "dd/MM/yyyy";
    private const decimal MontoMaximo = 9_999_999_999_999.99m; // NUMBER(15,2)

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private readonly IProduccionPagoRepository _repository;
    private readonly ISedeRepository _sedeRepository;
    private readonly IEntidadMedicaRepository _entidadMedicaRepository;
    private readonly IOrdenPagoRepository _ordenPagoRepository;
    private readonly IBitacoraService _bitacoraService;
    private readonly IPagoBitacoraService _pagoBitacora;
    private readonly ILogger<PagoInterfaceService> _logger;

    public PagoInterfaceService(
        IProduccionPagoRepository repository,
        ISedeRepository sedeRepository,
        IEntidadMedicaRepository entidadMedicaRepository,
        IOrdenPagoRepository ordenPagoRepository,
        IBitacoraService bitacoraService,
        IPagoBitacoraService pagoBitacora,
        ILogger<PagoInterfaceService> logger)
    {
        _repository = repository;
        _sedeRepository = sedeRepository;
        _entidadMedicaRepository = entidadMedicaRepository;
        _ordenPagoRepository = ordenPagoRepository;
        _bitacoraService = bitacoraService;
        _pagoBitacora = pagoBitacora;
        _logger = logger;
    }

    public async Task<InterfacePagoResultDto> RegistrarPagosAsync(IReadOnlyList<InterfacePagoDto?> pagos, int idUsuario)
    {
        var resultado = new InterfacePagoResultDto();
        var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var sedes = new Dictionary<string, Sede?>(StringComparer.OrdinalIgnoreCase);
        var entidades = new Dictionary<string, EntidadMedica?>(StringComparer.OrdinalIgnoreCase);

        foreach (var registro in pagos)
        {
            var liq = registro?.Liquidacion;
            var detalle = new InterfacePagoDetalleDto
            {
                CodigoSede = Texto(liq?.CodigoSede) ?? string.Empty,
                CodigoEntidad = Texto(liq?.CodigoEntidad) ?? string.Empty,
                CodigoLiquidacion = Texto(liq?.CodigoLiquidacion) ?? string.Empty,
                NumeroLiquidacion = Texto(liq?.NumeroLiquidacion) ?? string.Empty,
                NumeroComprobante = Texto(liq?.NumeroComprobante) ?? string.Empty
            };
            resultado.Detalle.Add(detalle);

            try
            {
                // 1. Campos
                var errores = new List<string>();
                var pago = Validar(registro, errores, out var serie, out var numero);
                if (errores.Count > 0 || pago == null)
                {
                    Error(resultado, detalle, string.Join("; ", errores));
                    continue;
                }

                // 2. Repetido en el mismo envio
                var clave = string.Join("|", detalle.CodigoSede, detalle.CodigoLiquidacion, detalle.NumeroLiquidacion,
                    detalle.CodigoEntidad, serie, numero);
                if (!vistos.Add(clave))
                {
                    Error(resultado, detalle, "Comprobante repetido en el envio");
                    continue;
                }

                // 3. Sede y entidad (no se crean si faltan)
                if (!sedes.TryGetValue(detalle.CodigoSede, out var sede))
                    sedes[detalle.CodigoSede] = sede = await _sedeRepository.GetByCodigoAsync(detalle.CodigoSede);
                if (sede == null)
                {
                    Error(resultado, detalle, $"Sede con codigo '{detalle.CodigoSede}' no encontrada");
                    continue;
                }

                if (!entidades.TryGetValue(detalle.CodigoEntidad, out var entidad))
                    entidades[detalle.CodigoEntidad] = entidad = await _entidadMedicaRepository.GetByCodigoAsync(detalle.CodigoEntidad);
                if (entidad == null)
                {
                    Error(resultado, detalle, $"Entidad medica con codigo '{detalle.CodigoEntidad}' no encontrada");
                    continue;
                }

                // 4. Factura
                var facturas = await _repository.BuscarFacturaAsync(new FiltroFacturaPagoDto
                {
                    IdSede = sede.IdSede,
                    IdEntidadMedica = entidad.IdEntidadMedica,
                    TipoEntidadMedica = Texto(liq!.TipoEntidadMedica)!,
                    CodigoLiquidacion = detalle.CodigoLiquidacion,
                    NumeroLiquidacion = detalle.NumeroLiquidacion,
                    Serie = serie,
                    NumeroSinCeros = numero
                });

                if (facturas.Count == 0)
                {
                    Error(resultado, detalle, "No se encontro la factura en la liquidacion indicada");
                    continue;
                }
                if (facturas.Count > 1)
                {
                    Error(resultado, detalle, "Hay mas de una produccion para el comprobante indicado");
                    continue;
                }

                // 5. Estado de la factura y de su orden
                var factura = facturas[0];
                var enOrden = factura.Estado == EstadoDescripcion.Produccion.FacturaOrdenPago;
                if (!enOrden && factura.Estado != EstadoDescripcion.Produccion.FacturaPagada)
                {
                    Error(resultado, detalle, MensajeEstado(factura.Estado));
                    continue;
                }
                if (enOrden && factura.IdOrdenPago == null)
                {
                    Error(resultado, detalle, "La orden de pago de la factura no esta aprobada");
                    continue;
                }

                // 6. Guardar
                pago.IdProduccion = factura.IdProduccion;
                var guardado = await _repository.GuardarAsync(pago, idUsuario);

                switch (guardado.Accion)
                {
                    case AccionGuardarPago.EstadoNoPermitido:
                        Error(resultado, detalle, MensajeEstado(guardado.EstadoActual));
                        continue;
                    case AccionGuardarPago.Creado:
                        resultado.CantidadCreados++;
                        detalle.Mensaje = $"Pago registrado con {pago.Descuentos.Count} descuento(s)";
                        break;
                    case AccionGuardarPago.Actualizado:
                        resultado.CantidadActualizados++;
                        detalle.Mensaje = $"Pago actualizado con {pago.Descuentos.Count} descuento(s)";
                        break;
                    default:
                        resultado.CantidadObviados++;
                        detalle.Mensaje = "Pago ya registrado sin cambios, obviado";
                        break;
                }
                detalle.Estado = "OK";

                ControlarImportes(factura, pago, detalle);

                // 7. Bitacora (nunca impide el pago)
                if (guardado.Accion != AccionGuardarPago.SinCambios)
                    await RegistrarBitacoraAsync(pago, guardado.Accion);
                if (guardado.CambioEstado)
                    await _pagoBitacora.RegistrarFacturaPagadaAsync(pago.IdProduccion, IPagoBitacoraService.UsuarioSistema);

                // 8. Orden de pago. Tambien en los obviados, para completar un intento anterior que fallo
                if (factura.IdOrdenPago != null)
                    await CerrarOrdenSiCorrespondeAsync(factura.IdOrdenPago.Value, idUsuario);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al registrar el pago. Sede={Sede}, Entidad={Entidad}, Liquidacion={Liquidacion}, Comprobante={Comprobante}",
                    detalle.CodigoSede, detalle.CodigoEntidad, detalle.CodigoLiquidacion, detalle.NumeroComprobante);

                if (detalle.Estado == "OK")
                    detalle.Mensaje += ". Aviso: quedo pendiente un paso posterior; puede reenviar el registro";
                else
                    Error(resultado, detalle, "Error inesperado al registrar el pago");
            }
        }

        return resultado;
    }

    // ───────────────────────── Validacion ─────────────────────────

    private static PagoFacturaDto? Validar(InterfacePagoDto? registro, List<string> errores, out string serie, out string numero)
    {
        serie = string.Empty;
        numero = string.Empty;

        var l = registro?.Liquidacion;
        if (l == null)
        {
            errores.Add("El campo liquidacion es obligatorio");
            return null;
        }

        Requerido(errores, "codigoSede", l.CodigoSede, 100);
        Requerido(errores, "codigoLiquidacion", l.CodigoLiquidacion, 20);
        Requerido(errores, "numeroLiquidacion", l.NumeroLiquidacion, 10);
        Requerido(errores, "codigoEntidad", l.CodigoEntidad, 100);

        var tipo = Texto(l.TipoEntidadMedica);
        if (tipo == null) errores.Add("El campo tipoEntidadMedica es obligatorio");
        else if (tipo != "1" && tipo != "0") errores.Add($"tipoEntidadMedica '{tipo}' no valido. Use 1 (compania medica) o 0 (medico)");

        if (Requerido(errores, "numeroComprobante", l.NumeroComprobante, 30))
        {
            var partes = Texto(l.NumeroComprobante)!.Split('-', StringSplitOptions.TrimEntries);
            if (partes.Length != 3 || partes.Any(p => p.Length == 0) || !partes[2].All(char.IsAsciiDigit) || partes[2].TrimStart('0').Length == 0)
                errores.Add($"numeroComprobante '{Texto(l.NumeroComprobante)}' no tiene el formato TIPO-SERIE-NUMERO");
            else
            {
                serie = partes[1].ToUpperInvariant();
                numero = partes[2].TrimStart('0');
            }
        }

        if (l.FlgEstado == null) errores.Add("El campo flgEstado es obligatorio");
        else if (l.FlgEstado != EstadoPagoHhmm.Pagado)
            errores.Add($"flgEstado '{l.FlgEstado}' no corresponde a un pago; solo se acepta {EstadoPagoHhmm.Pagado} (pagado)");

        Requerido(errores, "numeroOperacion", l.NumeroOperacion, 50);

        DateTime fecha = default;
        var textoFecha = Texto(l.FechaOperacion);
        if (textoFecha == null) errores.Add("El campo fechaOperacion es obligatorio");
        else if (!DateTime.TryParseExact(textoFecha, FormatoFecha, Inv, DateTimeStyles.None, out fecha))
            errores.Add($"fechaOperacion invalida: '{textoFecha}'. Use el formato {FormatoFecha}");
        else if (fecha.Date > DateTime.Today)
            errores.Add("fechaOperacion no puede ser una fecha futura");

        Opcional(errores, "descripcionBanco", l.DescripcionBanco, 120);
        Opcional(errores, "numeroDeposito", l.NumeroDeposito, 120);
        Opcional(errores, "numeroRetencion", l.NumeroRetencion, 50);

        if (l.MtoPago == null) errores.Add("El campo mtoPago es obligatorio");
        else Monto(errores, "mtoPago", l.MtoPago.Value);

        var mtoRetencion = l.MtoRetencion ?? 0m;
        var mtoDescuento = l.MtoDescuento ?? 0m;
        Monto(errores, "mtoRetencion", mtoRetencion);
        Monto(errores, "mtoDescuento", mtoDescuento);

        var descuentos = new List<ProduccionPagoDescuento>();
        var lineas = registro!.Descuentos ?? new List<InterfacePagoDescuentoDto?>();
        for (var i = 0; i < lineas.Count; i++)
        {
            var d = lineas[i];
            var prefijo = $"descuentos[{i}]";
            if (d == null)
            {
                errores.Add($"El elemento {prefijo} esta vacio");
                continue;
            }

            Requerido(errores, prefijo + ".tipoDescuento", d.TipoDescuento, 20);
            Requerido(errores, prefijo + ".descripcionDescuento", d.DescripcionDescuento, 300);
            Opcional(errores, prefijo + ".numeroDocumento", d.NumeroDocumento, 50);
            if (d.MtoItem == null) errores.Add($"El campo {prefijo}.mtoItem es obligatorio");
            else Monto(errores, prefijo + ".mtoItem", d.MtoItem.Value);

            descuentos.Add(new ProduccionPagoDescuento
            {
                Orden = i + 1,
                TipoDescuento = Texto(d.TipoDescuento),
                DescripcionDescuento = Texto(d.DescripcionDescuento),
                MtoItem = d.MtoItem,
                NumeroDocumento = Texto(d.NumeroDocumento)
            });
        }

        if (errores.Count == 0)
        {
            var suma = descuentos.Sum(d => d.MtoItem ?? 0m);
            if (suma != mtoDescuento)
                errores.Add($"La suma de los descuentos ({suma.ToString("0.00", Inv)}) no coincide con mtoDescuento ({mtoDescuento.ToString("0.00", Inv)})");
        }

        if (errores.Count > 0) return null;

        return new PagoFacturaDto
        {
            FlgEstado = l.FlgEstado!.Value,
            FechaPago = fecha,
            NumeroOperacion = Texto(l.NumeroOperacion)!,
            Banco = Texto(l.DescripcionBanco),
            CuentaDeposito = Texto(l.NumeroDeposito),
            MontoPagado = l.MtoPago!.Value,
            NumeroRetencion = Texto(l.NumeroRetencion),
            MontoRetencion = mtoRetencion,
            MontoDescuento = mtoDescuento,
            Descuentos = descuentos
        };
    }

    /// <summary>Texto recortado; vacio equivale a nulo (asi se guarda en Oracle).</summary>
    private static string? Texto(string? valor) => string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();

    private static bool Requerido(List<string> errores, string campo, string? valor, int max)
    {
        if (Texto(valor) == null)
        {
            errores.Add($"El campo {campo} es obligatorio");
            return false;
        }
        return Opcional(errores, campo, valor, max);
    }

    private static bool Opcional(List<string> errores, string campo, string? valor, int max)
    {
        if ((Texto(valor)?.Length ?? 0) <= max) return true;
        errores.Add($"El campo {campo} excede la longitud maxima de {max} caracteres");
        return false;
    }

    private static void Monto(List<string> errores, string campo, decimal valor)
    {
        if (valor < 0) errores.Add($"{campo} no puede ser negativo");
        else if (Math.Round(valor, 2) != valor) errores.Add($"{campo} admite como maximo 2 decimales");
        else if (valor > MontoMaximo) errores.Add($"{campo} excede el valor maximo permitido");
    }

    private static string MensajeEstado(string? estado) => $"La factura esta en estado {estado ?? "(sin estado)"}; no admite registro de pago";

    private static void Error(InterfacePagoResultDto resultado, InterfacePagoDetalleDto detalle, string mensaje)
    {
        detalle.Estado = "ER";
        detalle.Mensaje = mensaje;
        resultado.CantidadErrores++;
    }

    // ───────────────────────── Despues de guardar ─────────────────────────

    /// <summary>
    /// Control de los importes. Si no cuadran el pago se registra igual: solo se deja una advertencia en el log.
    /// Factura: total - descuentos - retencion = pagado.
    /// Recibo por honorarios: monto - renta - descuentos = pagado (la renta ya esta en la factura).
    /// </summary>
    private void ControlarImportes(FacturaPagoDto factura, PagoFacturaDto pago, InterfacePagoDetalleDto detalle)
    {
        var esRecibo = factura.TipoComprobante is "22" or "02";
        decimal? esperado = esRecibo
            ? factura.MtoSubtotal - (factura.MtoRenta ?? 0m) - pago.MontoDescuento
            : factura.MtoTotal - pago.MontoDescuento - pago.MontoRetencion;

        if (esperado != null && esperado != pago.MontoPagado)
            _logger.LogWarning("Pago HHMM: los importes no cuadran. IdProduccion {IdProduccion}, comprobante {Comprobante}, esperado {Esperado}, pagado {Pagado}, diferencia {Diferencia}",
                pago.IdProduccion, detalle.NumeroComprobante, esperado, pago.MontoPagado, pago.MontoPagado - esperado);
    }

    /// <summary>La bitacora la ve la compania: no incluye importes.</summary>
    private async Task RegistrarBitacoraAsync(PagoFacturaDto pago, AccionGuardarPago accion)
    {
        try
        {
            var creado = accion == AccionGuardarPago.Creado;
            var texto = (creado ? "Pago informado por HHMM: factura pagada el " : "Datos del pago actualizados por HHMM: fecha de pago ")
                        + $"{pago.FechaPago.ToString(FormatoFecha, Inv)} (operación {pago.NumeroOperacion}).";

            await _bitacoraService.CreateBitacoraAsync(new CreateBitacoraDto
            {
                Entidad = "SHM_PRODUCCION",
                IdEntidad = pago.IdProduccion,
                Accion = creado ? "PAGO_HHMM_REGISTRADO" : "PAGO_HHMM_ACTUALIZADO",
                Descripcion = texto.Length > 500 ? texto[..500] : texto,
                FechaAccion = DateTime.Now
            }, IPagoBitacoraService.UsuarioSistema);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Pago HHMM: no se pudo registrar la bitacora. IdProduccion {IdProduccion}", pago.IdProduccion);
        }
    }

    /// <summary>
    /// Si todas las facturas de la orden estan pagadas, la orden pasa a PAGADO. Solo desde APROBADO:
    /// una orden ya pagada no se vuelve a registrar.
    /// </summary>
    private async Task CerrarOrdenSiCorrespondeAsync(int idOrdenPago, int idUsuario)
    {
        var orden = await _ordenPagoRepository.GetByIdAsync(idOrdenPago);
        if (orden == null || orden.Estado != EstadoDescripcion.OrdenPago.Aprobado) return;

        if (await _ordenPagoRepository.GetCountProduccionesNotPagadasAsync(idOrdenPago) > 0) return;

        if (await _ordenPagoRepository.UpdateEstadoAsync(idOrdenPago, EstadoDescripcion.OrdenPago.Pagado, idUsuario))
        {
            await _pagoBitacora.RegistrarOrdenPagadaAsync(idOrdenPago, IPagoBitacoraService.UsuarioSistema);
            _logger.LogInformation("Orden de pago {IdOrden} pasada a PAGADO: todas sus facturas estan pagadas", idOrdenPago);
        }
    }
}
