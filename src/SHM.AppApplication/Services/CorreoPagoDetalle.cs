using System.Globalization;
using System.Net;
using System.Text;
using SHM.AppDomain.DTOs.PagoInterface;
using SHM.AppDomain.Entities;

namespace SHM.AppApplication.Services;

/// <summary>
/// Arma el cuerpo del correo de pago con importes y descuentos (Req 08), a partir de la plantilla
/// PagoFacturaDetalle.html. Usa tablas y estilos en linea para que se vea bien en Outlook.
///
/// <author>ADG Antonio</author>
/// <created>2026-12-02</created>
/// </summary>
public static class CorreoPagoDetalle
{
    public const string Plantilla = "PagoFacturaDetalle.html";

    private const string Fuente = "font-family:'Segoe UI',Arial,sans-serif;";
    private const string Borde = "border-bottom:1px solid #eeeeee;";
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>
    /// Reemplaza los marcadores de la plantilla. Los marcadores URL_SISTEMA y ANIO los completa quien envia.
    /// </summary>
    public static string Aplicar(string plantilla, string razonSocial, string? ruc, IReadOnlyList<DetallePagoDto> pagos)
    {
        var varios = pagos.Count > 1;
        var cuerpo = new StringBuilder();
        foreach (var pago in pagos)
            cuerpo.Append(TarjetaComprobante(pago)).Append(TarjetaDescuentos(pago));

        return plantilla
            .Replace("{{TITULO}}", varios ? "Sus comprobantes han sido pagados" : "Su comprobante ha sido pagado")
            .Replace("{{ENCABEZADO}}", H(Encabezado(pagos)))
            .Replace("{{TOTAL}}", Total(pagos))
            .Replace("{{SUBTITULO}}", H(Subtitulo(pagos)))
            .Replace("{{NOMBRE_DESTINATARIO}}", H(razonSocial))
            .Replace("{{INTRO}}", varios
                ? "Le informamos que se ha realizado el pago de los siguientes comprobantes"
                : "Le informamos que se ha realizado el pago del siguiente comprobante")
            .Replace("{{RUC_TEXTO}}", string.IsNullOrWhiteSpace(ruc) ? "" : $" (RUC <strong>{H(ruc)}</strong>)")
            .Replace("{{COMPROBANTES}}", cuerpo.ToString());
    }

    /// <summary>"Clinica {sede}". Si el correo no corresponde a una sola sede, "Grupo San Pablo".</summary>
    public static string Encabezado(IReadOnlyList<DetallePagoDto> pagos)
    {
        var sedes = pagos.Select(p => p.NombreSede?.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (sedes.Count != 1 || string.IsNullOrEmpty(sedes[0])) return "Grupo San Pablo";

        var nombre = sedes[0]!;
        var yaLoDice = CultureInfo.InvariantCulture.CompareInfo.IsPrefix(nombre, "clinica",
            CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace);
        return yaLoDice ? nombre : "Clínica " + nombre;
    }

    /// <summary>Total pagado, uno por moneda.</summary>
    private static string Total(IReadOnlyList<DetallePagoDto> pagos)
        => string.Join("<br>", pagos.GroupBy(p => p.SimboloMoneda)
            .Select(g => H($"{g.Key} {g.Sum(p => p.MontoPagado ?? 0m).ToString("N2", Inv)}")));

    private static string Subtitulo(IReadOnlyList<DetallePagoDto> pagos)
    {
        var partes = new List<string>();
        if (pagos.Count > 1) partes.Add($"{pagos.Count} comprobantes");
        var fechas = pagos.Select(p => p.FechaPago?.Date).Distinct().ToList();
        if (fechas.Count == 1 && fechas[0] != null) partes.Add($"Depositado el {Fecha(fechas[0])}");
        return string.Join(" · ", partes);
    }

    private static string TarjetaComprobante(DetallePagoDto p)
    {
        var f = new StringBuilder();
        f.Append(Cabecera(p.Titulo, Etiqueta(p.EsRecibo ? "PAGADO" : "PAGADA", "#28a745", "#ffffff")));
        f.Append(Fila("Fecha de emisión", Fecha(p.FechaEmision)));
        f.Append(Fila("Producción", $"{p.NumeroProduccion} - {p.NombreSede}"));

        if (p.EsRecibo)
        {
            f.Append(Fila("Monto", p.Importe(p.MtoSubtotal)));
            f.Append(Fila("Impuesto a la renta", "- " + p.Importe(p.MtoRenta), color: "#c0392b"));
        }
        else
        {
            f.Append(Fila("Subtotal", p.Importe(p.MtoSubtotal)));
            f.Append(Fila("IGV", p.Importe(p.MtoIgv)));
            f.Append(Fila("Importe total", p.Importe(p.MtoTotal), negrita: true));
        }

        if ((p.MontoDescuento ?? 0) > 0)
            f.Append(Fila("Descuentos", "- " + p.Importe(p.MontoDescuento), color: "#c0392b"));

        if ((p.MontoRetencion ?? 0) > 0)
        {
            var numero = string.IsNullOrWhiteSpace(p.NumeroRetencion) ? "" : $" ({p.NumeroRetencion})";
            // En el recibo por honorarios la renta ya se resto: la retencion es solo informativa
            f.Append(p.EsRecibo
                ? Fila("Comprobante de retención", p.Importe(p.MontoRetencion) + numero)
                : Fila("Retención", "- " + p.Importe(p.MontoRetencion) + numero, color: "#c0392b"));
        }

        f.Append(Fila("Fecha de pago", Fecha(p.FechaPago)));
        f.Append(Fila("Banco / Cuenta de depósito", p.BancoCuentaDeposito));
        f.Append(Fila("N° de operación", p.NumeroOperacion ?? "-"));
        f.Append(Fila("Monto pagado", p.Importe(p.MontoPagado), negrita: true, color: "#1e7e34", fondo: "#eaf6ec", colorEtiqueta: "#1e7e34"));

        return Tabla(f.ToString());
    }

    private static string TarjetaDescuentos(DetallePagoDto p)
    {
        if (p.Descuentos.Count == 0) return string.Empty;

        var f = new StringBuilder(Cabecera("Detalle de descuentos", ""));
        Grupo(f, p, "DESCUENTOS", p.OtrosDescuentos.ToList(), "#c0392b", "#fde8e8");
        Grupo(f, p, "DETRACCIÓN", p.Detracciones.ToList(), "#b45309", "#fff1dc");

        const string estilo = Fuente + "background-color:#fdf0ef;padding:10px 12px;font-size:12px;font-weight:bold;color:#a93226;";
        f.Append($"<tr><td bgcolor=\"#fdf0ef\" style=\"{estilo}\">Total descuentos</td>")
         .Append($"<td align=\"right\" bgcolor=\"#fdf0ef\" style=\"{estilo}white-space:nowrap;\">{H("- " + p.Importe(p.MontoDescuento))}</td></tr>");

        return Tabla(f.ToString());
    }

    private static void Grupo(StringBuilder f, DetallePagoDto p, string titulo, List<ProduccionPagoDescuento> lineas, string color, string fondo)
    {
        if (lineas.Count == 0) return;

        f.Append($"<tr><td colspan=\"2\" style=\"{Fuente}padding:9px 12px 4px;{Borde}font-size:10px;font-weight:bold;color:#888888;letter-spacing:.5px;\">{titulo}</td></tr>");

        foreach (var d in lineas)
        {
            var referencia = DetallePagoDto.Referencia(d);
            f.Append($"<tr><td style=\"{Fuente}padding:8px 12px;{Borde}font-size:12px;color:#333333;\">{H(d.DescripcionDescuento)}<br>")
             .Append(Etiqueta(d.TipoDescuento, fondo, color))
             .Append($" <span style=\"font-size:10px;color:#999999;\">{H(referencia == null ? "Sin referencia" : "Ref. " + referencia)}</span></td>")
             .Append($"<td align=\"right\" valign=\"top\" style=\"{Fuente}padding:8px 12px;{Borde}font-size:12px;color:{color};white-space:nowrap;\">{H("- " + p.Importe(d.MtoItem))}</td></tr>");
        }
    }

    private static string Tabla(string filas)
        => "<table role=\"presentation\" width=\"100%\" cellspacing=\"0\" cellpadding=\"0\" border=\"0\" style=\"border:1px solid #e7dfea;border-collapse:collapse;margin:0 0 18px 0;\">" + filas + "</table>";

    private static string Cabecera(string titulo, string derecha)
    {
        const string estilo = Fuente + "background-color:#f7f2f8;padding:11px 12px;" + Borde;
        return $"<tr><td bgcolor=\"#f7f2f8\" style=\"{estilo}font-size:13px;font-weight:bold;color:#5d1665;\">{H(titulo)}</td>" +
               $"<td align=\"right\" bgcolor=\"#f7f2f8\" style=\"{estilo}\">{derecha}</td></tr>";
    }

    private static string Fila(string etiqueta, string valor, bool negrita = false, string color = "#222222",
        string? fondo = null, string colorEtiqueta = "#777777")
    {
        var bg = fondo == null ? "" : $" bgcolor=\"{fondo}\"";
        var estilo = Fuente + "padding:9px 12px;" + Borde + "font-size:12px;" + (fondo == null ? "" : $"background-color:{fondo};");
        var peso = negrita ? "font-weight:bold;" : "";
        var pesoEtiqueta = fondo == null ? "" : "font-weight:bold;";
        return $"<tr><td{bg} width=\"45%\" style=\"{estilo}color:{colorEtiqueta};{pesoEtiqueta}\">{H(etiqueta)}</td>" +
               $"<td{bg} width=\"55%\" style=\"{estilo}color:{color};{peso}\">{H(valor)}</td></tr>";
    }

    private static string Etiqueta(string? texto, string fondo, string color)
        => $"<span style=\"{Fuente}display:inline-block;background-color:{fondo};color:{color};border-radius:10px;padding:1px 9px;font-size:10px;font-weight:bold;\">{H(texto)}</span>";

    private static string Fecha(DateTime? fecha) => fecha?.ToString("dd/MM/yyyy", Inv) ?? "-";

    private static string H(string? texto) => WebUtility.HtmlEncode(texto ?? string.Empty);
}
