using System.Globalization;
using Microsoft.Extensions.Logging;
using SHM.AppDomain.DTOs.Bitacora;
using SHM.AppDomain.DTOs.PagoSincronizacion;
using SHM.AppDomain.Interfaces.Repositories;
using SHM.AppDomain.Interfaces.Services;

namespace SHM.AppApplication.Services;

/// <summary>
/// Registros de bitacora del pago de facturas (Req 07). Los textos estan pensados para que los lea la
/// compania medica, que ve la bitacora de su factura en el portal.
/// Cuando lo hace el proceso automatico se guarda con usuario 0 y el portal muestra "Sistema".
///
/// <author>ADG Antonio</author>
/// <created>2026-11-21</created>
/// </summary>
public class PagoBitacoraService : IPagoBitacoraService
{
    private const string EntidadFactura = "SHM_PRODUCCION";
    private const string EntidadOrden = "SHM_ORDEN_PAGO";

    private readonly IPagoSincronizacionRepository _repository;
    private readonly IBitacoraService _bitacoraService;
    private readonly ILogger<PagoBitacoraService> _logger;

    public PagoBitacoraService(
        IPagoSincronizacionRepository repository,
        IBitacoraService bitacoraService,
        ILogger<PagoBitacoraService> logger)
    {
        _repository = repository;
        _bitacoraService = bitacoraService;
        _logger = logger;
    }

    public async Task RegistrarFacturaPagadaAsync(int idProduccion, int idUsuario)
    {
        var datos = await ObtenerDatosAsync(idProduccion);
        await RegistrarAsync(EntidadFactura, idProduccion, "FACTURA_PAGADA", PagoBitacoraTextos.FacturaPagada(datos), idUsuario);
    }

    public async Task RegistrarPagoInformadoSapAsync(int idProduccion)
    {
        var datos = await ObtenerDatosAsync(idProduccion);
        await RegistrarAsync(EntidadFactura, idProduccion, "ACTUALIZAR_ESTADO_PAGO",
            PagoBitacoraTextos.PagoInformadoSap(datos), IPagoBitacoraService.UsuarioSistema);
    }

    public Task RegistrarAvisoPagoAsync(int idProduccion, int idUsuario = IPagoBitacoraService.UsuarioSistema)
        => RegistrarAsync(EntidadFactura, idProduccion, "AVISO_PAGO", PagoBitacoraTextos.AvisoPago(), idUsuario);

    public async Task RegistrarOrdenPagadaAsync(int idOrdenPago, int idUsuario)
    {
        int cantidad = 0;
        try
        {
            cantidad = await _repository.GetCantidadFacturasOrdenAsync(idOrdenPago);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudo contar las facturas de la orden {IdOrdenPago} para la bitacora", idOrdenPago);
        }

        await RegistrarAsync(EntidadOrden, idOrdenPago, "ORDEN_PAGADA", PagoBitacoraTextos.OrdenPagada(cantidad), idUsuario);
    }

    private async Task<PagoPendienteNotificarDto?> ObtenerDatosAsync(int idProduccion)
    {
        try
        {
            return (await _repository.GetDatosPagoAsync(new[] { idProduccion })).FirstOrDefault();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudieron leer los datos de pago de la factura {IdProduccion} para la bitacora", idProduccion);
            return null;
        }
    }

    /// <summary>
    /// La bitacora nunca debe impedir el pago: ante un error solo se deja en el log.
    /// </summary>
    private async Task RegistrarAsync(string entidad, int idEntidad, string accion, string descripcion, int idUsuario)
    {
        try
        {
            await _bitacoraService.CreateBitacoraAsync(new CreateBitacoraDto
            {
                Entidad = entidad,
                IdEntidad = idEntidad,
                Accion = accion,
                Descripcion = descripcion.Length > 500 ? descripcion[..500] : descripcion,
                FechaAccion = DateTime.Now
            }, idUsuario);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudo registrar la bitacora {Accion}. {Entidad} {IdEntidad}", accion, entidad, idEntidad);
        }
    }
}

/// <summary>
/// Textos de la bitacora del pago de facturas. Solo muestran los datos que existen.
/// </summary>
public static class PagoBitacoraTextos
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static string Simbolo(string? moneda) => moneda?.Trim().ToUpperInvariant() == "USD" ? "US$" : "S/";

    private static string Monto(decimal valor, string? moneda) => $"{Simbolo(moneda)} {valor.ToString("N2", Inv)}";

    /// <summary>Tesoreria (o el proceso) registra la factura como pagada.</summary>
    public static string FacturaPagada(PagoPendienteNotificarDto? d)
    {
        var partes = new List<string>();
        if (d?.PagoFecha != null) partes.Add($"Fecha de pago {d.PagoFecha.Value.ToString("dd/MM/yyyy", Inv)}");
        if (!string.IsNullOrWhiteSpace(d?.PagoNumeroOperacion)) partes.Add($"operación {d!.PagoNumeroOperacion!.Trim()}");
        if (d?.PagoMontoPagado != null) partes.Add($"monto {Monto(d.PagoMontoPagado.Value, d.Moneda)}");

        return partes.Count == 0
            ? "Factura registrada como pagada."
            : "Factura pagada. " + string.Join(", ", partes) + ".";
    }

    /// <summary>El proceso detecta que SAP informa la factura como PAGADA.</summary>
    public static string PagoInformadoSap(PagoPendienteNotificarDto? d)
    {
        var texto = d?.PagoFecha != null
            ? $"Pago informado por SAP: factura pagada el {d.PagoFecha.Value.ToString("dd/MM/yyyy", Inv)}"
            : "Pago informado por SAP: factura pagada";

        var detalle = new List<string>();
        if (!string.IsNullOrWhiteSpace(d?.PagoNumeroOperacion)) detalle.Add($"operación {d!.PagoNumeroOperacion!.Trim()}");
        if (!string.IsNullOrWhiteSpace(d?.PagoBanco)) detalle.Add(d!.PagoBanco!.Trim());
        if (d?.PagoMontoPagado != null) detalle.Add(Monto(d.PagoMontoPagado.Value, d.Moneda));

        return detalle.Count == 0 ? texto + "." : $"{texto} ({string.Join(", ", detalle)}).";
    }

    /// <summary>Se envio el aviso de pago por correo a la compania.</summary>
    public static string AvisoPago() => "Se avisó el pago por correo a la compañía.";

    /// <summary>La orden pasa a PAGADO porque todas sus facturas estan pagadas.</summary>
    public static string OrdenPagada(int cantidadFacturas) => cantidadFacturas switch
    {
        <= 0 => "Orden de pago pagada: todas sus facturas fueron registradas como pagadas.",
        1 => "Orden de pago pagada: la factura fue registrada como pagada.",
        _ => $"Orden de pago pagada: las {cantidadFacturas} facturas fueron registradas como pagadas."
    };
}
