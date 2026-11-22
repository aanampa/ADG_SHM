namespace SHM.AppDomain.Constants;

/// <summary>
/// Estado de pago que informa SAP (SHM_PRODUCCION.PAGO_ESTADO). SAP informa una factura pagada como
/// "PAGADA" o "PAGADO": las dos significan pagada.
///
/// <author>ADG Antonio</author>
/// <created>2026-11-21</created>
/// </summary>
public static class EstadoPagoSap
{
    public const string Pagada = "PAGADA";
    public const string Pagado = "PAGADO";

    /// <summary>Lista para usar dentro de un IN de SQL (comparar contra UPPER(TRIM(PAGO_ESTADO))).</summary>
    public const string SqlIn = "('PAGADA', 'PAGADO')";

    public static bool EsPagado(string? estado)
    {
        var e = estado?.Trim();
        return string.Equals(e, Pagada, StringComparison.OrdinalIgnoreCase)
            || string.Equals(e, Pagado, StringComparison.OrdinalIgnoreCase);
    }
}
