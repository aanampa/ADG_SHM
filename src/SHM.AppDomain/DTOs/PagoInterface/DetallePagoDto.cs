using System.Globalization;
using SHM.AppDomain.Entities;

namespace SHM.AppDomain.DTOs.PagoInterface;

/// <summary>
/// Pago de una factura informado por HHMM, listo para mostrarse en los portales (Req 08).
/// Los importes se muestran como estan guardados: no se recalcula el monto pagado.
///
/// <author>ADG Antonio</author>
/// <created>2026-12-02</created>
/// </summary>
public class DetallePagoDto
{
    private const string TipoDetraccion = "DT";

    public int IdProduccion { get; set; }
    public string? TipoComprobante { get; set; }
    public string? Serie { get; set; }
    public string? Numero { get; set; }
    public DateTime? FechaEmision { get; set; }
    public string? NumeroProduccion { get; set; }
    public string? NombreSede { get; set; }

    /// <summary>Moneda de la cuenta bancaria de la factura.</summary>
    public string? Moneda { get; set; }

    public decimal? MtoSubtotal { get; set; }
    public decimal? MtoIgv { get; set; }
    public decimal? MtoRenta { get; set; }
    public decimal? MtoTotal { get; set; }

    public DateTime? FechaPago { get; set; }
    public string? Banco { get; set; }
    public string? CuentaDeposito { get; set; }
    public string? NumeroOperacion { get; set; }
    public decimal? MontoPagado { get; set; }
    public decimal? MontoDescuento { get; set; }
    public string? NumeroRetencion { get; set; }
    public decimal? MontoRetencion { get; set; }

    /// <summary>Fecha en que se aviso el pago por correo. Null si aun no se aviso.</summary>
    public DateTime? FechaNotificacion { get; set; }

    public List<ProduccionPagoDescuento> Descuentos { get; set; } = new();

    public bool EsRecibo => TipoComprobante?.Trim() is "22" or "02";

    public string Titulo => $"{(EsRecibo ? "Recibo por honorarios" : "Factura")} {Serie}-{Numero}";

    public string SimboloMoneda => Moneda?.Trim().ToUpperInvariant() == "USD" ? "US$" : "S/";

    /// <summary>Descuentos que no son la detraccion.</summary>
    public IEnumerable<ProduccionPagoDescuento> OtrosDescuentos => Descuentos.Where(d => !EsDetraccion(d));

    /// <summary>La detraccion llega como una linea de descuento (tipo DT).</summary>
    public IEnumerable<ProduccionPagoDescuento> Detracciones => Descuentos.Where(EsDetraccion);

    /// <summary>"Banco - cuenta" de la compania; "-" si HHMM no los informo.</summary>
    public string BancoCuentaDeposito
    {
        get
        {
            var partes = new[] { Banco, CuentaDeposito }.Where(p => !string.IsNullOrWhiteSpace(p)).ToList();
            return partes.Count == 0 ? "-" : string.Join(" - ", partes);
        }
    }

    public string Importe(decimal? valor)
        => $"{SimboloMoneda} {(valor ?? 0m).ToString("N2", CultureInfo.InvariantCulture)}";

    /// <summary>Documento del descuento; null si viene vacio o sin numero (por ejemplo "DT--").</summary>
    public static string? Referencia(ProduccionPagoDescuento d)
    {
        var doc = d.NumeroDocumento?.Trim();
        return string.IsNullOrEmpty(doc) || doc.EndsWith("--", StringComparison.Ordinal) ? null : doc;
    }

    private static bool EsDetraccion(ProduccionPagoDescuento d)
        => string.Equals(d.TipoDescuento?.Trim(), TipoDetraccion, StringComparison.OrdinalIgnoreCase);
}
