using Dapper;
using Oracle.ManagedDataAccess.Client;
using SHM.AppDomain.Constants;
using SHM.AppDomain.DTOs.PagoInterface;
using SHM.AppDomain.Entities;
using SHM.AppDomain.Interfaces.Repositories;
using SHM.AppInfrastructure.Configurations;

namespace SHM.AppInfrastructure.Repositories;

/// <summary>
/// Repositorio del pago de las facturas informado por HHMM y su detalle de descuentos.
///
/// <author>ADG Antonio</author>
/// <created>2026-12-02</created>
/// </summary>
public class ProduccionPagoRepository : IProduccionPagoRepository
{
    private const string SelectDescuentos = @"
        SELECT ID_PRODUCCION_PAGO_DESCUENTO AS IdProduccionPagoDescuento,
               ID_PRODUCCION                AS IdProduccion,
               ORDEN                        AS Orden,
               TIPO_DESCUENTO               AS TipoDescuento,
               DESCRIPCION_DESCUENTO        AS DescripcionDescuento,
               MTO_ITEM                     AS MtoItem,
               NUMERO_DOCUMENTO             AS NumeroDocumento,
               GUID_REGISTRO                AS GuidRegistro,
               ACTIVO                       AS Activo
          FROM SHM_PRODUCCION_PAGO_DESCUENTO
         WHERE ID_PRODUCCION = :IdProduccion
           AND ACTIVO = 1
         ORDER BY ORDEN";

    private readonly string _connectionString;

    public ProduccionPagoRepository(DatabaseConfig databaseConfig)
    {
        _connectionString = databaseConfig.GetOraConnectionString();

        if (string.IsNullOrEmpty(_connectionString))
            throw new InvalidOperationException("La cadena de conexión de Oracle no está configurada.");
    }

    public async Task<List<FacturaPagoDto>> BuscarFacturaAsync(FiltroFacturaPagoDto filtro)
    {
        using var connection = new OracleConnection(_connectionString);

        // El numero se compara sin ceros a la izquierda: los portales no siempre lo guardan igual
        var sql = @"
            SELECT p.ID_PRODUCCION    AS IdProduccion,
                   p.GUID_REGISTRO    AS GuidRegistro,
                   p.ESTADO           AS Estado,
                   p.TIPO_COMPROBANTE AS TipoComprobante,
                   p.MTO_SUBTOTAL     AS MtoSubtotal,
                   p.MTO_RENTA        AS MtoRenta,
                   p.MTO_TOTAL        AS MtoTotal,
                   (SELECT MAX(op.ID_ORDEN_PAGO)
                      FROM SHM_ORDEN_PAGO_PRODUCCION opp
                      JOIN SHM_ORDEN_PAGO op ON op.ID_ORDEN_PAGO = opp.ID_ORDEN_PAGO
                     WHERE opp.ID_PRODUCCION = p.ID_PRODUCCION
                       AND opp.ACTIVO = 1
                       AND op.ACTIVO = 1
                       AND op.ESTADO IN ('APROBADO', 'PAGADO')) AS IdOrdenPago
              FROM SHM_PRODUCCION p
             WHERE p.ID_SEDE             = :IdSede
               AND p.ID_ENTIDAD_MEDICA   = :IdEntidadMedica
               AND p.TIPO_ENTIDAD_MEDICA = :TipoEntidadMedica
               AND p.CODIGO_LIQUIDACION  = :CodigoLiquidacion
               AND p.NUMERO_LIQUIDACION  = :NumeroLiquidacion
               AND UPPER(TRIM(p.SERIE))  = :Serie
               AND LTRIM(TRIM(p.NUMERO), '0') = :NumeroSinCeros
               AND p.ACTIVO = 1";

        return (await connection.QueryAsync<FacturaPagoDto>(sql, filtro)).ToList();
    }

    public async Task<List<DetallePagoDto>> GetDetallesPagoAsync(IEnumerable<int> idsProduccion)
    {
        var ids = idsProduccion.Distinct().ToList();
        var resultado = new List<DetallePagoDto>();
        if (ids.Count == 0) return resultado;

        using var connection = new OracleConnection(_connectionString);
        foreach (var lote in ids.Chunk(500)) // Oracle admite hasta 1000 elementos por IN
        {
            var sql = @"
                SELECT p.ID_PRODUCCION           AS IdProduccion,
                       p.TIPO_COMPROBANTE        AS TipoComprobante,
                       p.SERIE                   AS Serie,
                       p.NUMERO                  AS Numero,
                       p.FECHA_EMISION           AS FechaEmision,
                       p.NUMERO_PRODUCCION       AS NumeroProduccion,
                       s.NOMBRE                  AS NombreSede,
                       ecb.MONEDA                AS Moneda,
                       p.MTO_SUBTOTAL            AS MtoSubtotal,
                       p.MTO_IGV                 AS MtoIgv,
                       p.MTO_RENTA               AS MtoRenta,
                       p.MTO_TOTAL               AS MtoTotal,
                       p.PAGO_FECHA              AS FechaPago,
                       p.PAGO_BANCO              AS Banco,
                       p.PAGO_CUENTA_DEPOSITO    AS CuentaDeposito,
                       p.PAGO_NUMERO_OPERACION   AS NumeroOperacion,
                       p.PAGO_MONTO_PAGADO       AS MontoPagado,
                       p.PAGO_MONTO_DESCUENTO    AS MontoDescuento,
                       p.PAGO_NUMERO_RETENCION   AS NumeroRetencion,
                       p.PAGO_MONTO_RETENCION    AS MontoRetencion,
                       p.PAGO_FECHA_NOTIFICACION AS FechaNotificacion
                  FROM SHM_PRODUCCION p
                  LEFT JOIN SHM_SEDE s ON s.ID_SEDE = p.ID_SEDE
                  LEFT JOIN SHM_ENTIDAD_CUENTA_BANCO ecb ON ecb.ID_CUENTA_BANCO = p.ID_CUENTA_BANCO
                 WHERE p.ID_PRODUCCION IN :Ids
                   AND p.ACTIVO = 1
                   AND p.PAGO_FLG_ESTADO IS NOT NULL";
            resultado.AddRange(await connection.QueryAsync<DetallePagoDto>(sql, new { Ids = lote.ToList() }));
        }
        return resultado;
    }

    public async Task<List<ProduccionPagoDescuento>> GetDescuentosPorLoteAsync(IEnumerable<int> idsProduccion)
    {
        var ids = idsProduccion.Distinct().ToList();
        var resultado = new List<ProduccionPagoDescuento>();
        if (ids.Count == 0) return resultado;

        using var connection = new OracleConnection(_connectionString);
        var sql = SelectDescuentos
            .Replace("ID_PRODUCCION = :IdProduccion", "ID_PRODUCCION IN :Ids")
            .Replace("ORDER BY ORDEN", "ORDER BY ID_PRODUCCION, ORDEN");
        foreach (var lote in ids.Chunk(500))
            resultado.AddRange(await connection.QueryAsync<ProduccionPagoDescuento>(sql, new { Ids = lote.ToList() }));
        return resultado;
    }

    public async Task<List<ProduccionPagoDescuento>> GetDescuentosAsync(int idProduccion)
    {
        using var connection = new OracleConnection(_connectionString);
        return (await connection.QueryAsync<ProduccionPagoDescuento>(SelectDescuentos, new { IdProduccion = idProduccion })).ToList();
    }

    public async Task<ResultadoGuardarPagoDto> GuardarAsync(PagoFacturaDto pago, int idUsuario)
    {
        using var connection = new OracleConnection(_connectionString);
        await connection.OpenAsync();
        using var transaction = connection.BeginTransaction();

        try
        {
            // Bloquea la factura: dos solicitudes simultaneas sobre ella se procesan una despues de otra
            var actual = await connection.QueryFirstOrDefaultAsync<PagoGuardado>(@"
                SELECT ESTADO                AS Estado,
                       PAGO_FLG_ESTADO       AS FlgEstado,
                       PAGO_FECHA            AS FechaPago,
                       PAGO_NUMERO_OPERACION AS NumeroOperacion,
                       PAGO_BANCO            AS Banco,
                       PAGO_CUENTA_DEPOSITO  AS CuentaDeposito,
                       PAGO_MONTO_PAGADO     AS MontoPagado,
                       PAGO_NUMERO_RETENCION AS NumeroRetencion,
                       PAGO_MONTO_RETENCION  AS MontoRetencion,
                       PAGO_MONTO_DESCUENTO  AS MontoDescuento
                  FROM SHM_PRODUCCION
                 WHERE ID_PRODUCCION = :IdProduccion
                   AND ACTIVO = 1
                   FOR UPDATE", new { pago.IdProduccion }, transaction);

            var yaPagada = actual?.Estado == EstadoDescripcion.Produccion.FacturaPagada;
            if (actual == null || (!yaPagada && actual.Estado != EstadoDescripcion.Produccion.FacturaOrdenPago))
            {
                transaction.Rollback();
                return new ResultadoGuardarPagoDto { Accion = AccionGuardarPago.EstadoNoPermitido, EstadoActual = actual?.Estado };
            }

            var descuentosActuales = (await connection.QueryAsync<ProduccionPagoDescuento>(
                SelectDescuentos, new { pago.IdProduccion }, transaction)).ToList();

            var teniaPagoHhmm = actual.FlgEstado != null;
            if (yaPagada && teniaPagoHhmm && actual.EsIgualA(pago) && MismosDescuentos(descuentosActuales, pago.Descuentos))
            {
                transaction.Rollback();
                return new ResultadoGuardarPagoDto { Accion = AccionGuardarPago.SinCambios };
            }

            // PAGO_FECHA_NOTIFICACION no se toca: una correccion no vuelve a enviar el correo
            await connection.ExecuteAsync(@"
                UPDATE SHM_PRODUCCION
                   SET PAGO_ESTADO           = :PagoEstado,
                       PAGO_FLG_ESTADO       = :FlgEstado,
                       PAGO_FECHA            = :FechaPago,
                       PAGO_NUMERO_OPERACION = :NumeroOperacion,
                       PAGO_BANCO            = :Banco,
                       PAGO_CUENTA_DEPOSITO  = :CuentaDeposito,
                       PAGO_MONTO_PAGADO     = :MontoPagado,
                       PAGO_NUMERO_RETENCION = :NumeroRetencion,
                       PAGO_MONTO_RETENCION  = :MontoRetencion,
                       PAGO_MONTO_DESCUENTO  = :MontoDescuento,
                       ESTADO                = :Estado,
                       ID_MODIFICADOR        = :IdUsuario,
                       FECHA_MODIFICACION    = SYSDATE
                 WHERE ID_PRODUCCION = :IdProduccion",
                new
                {
                    PagoEstado = EstadoPagoSap.Pagado,
                    pago.FlgEstado,
                    pago.FechaPago,
                    pago.NumeroOperacion,
                    pago.Banco,
                    pago.CuentaDeposito,
                    pago.MontoPagado,
                    pago.NumeroRetencion,
                    pago.MontoRetencion,
                    pago.MontoDescuento,
                    Estado = EstadoDescripcion.Produccion.FacturaPagada,
                    IdUsuario = idUsuario,
                    pago.IdProduccion
                }, transaction);

            await connection.ExecuteAsync(@"
                UPDATE SHM_PRODUCCION_PAGO_DESCUENTO
                   SET ACTIVO = 0, ID_MODIFICADOR = :IdUsuario, FECHA_MODIFICACION = SYSDATE
                 WHERE ID_PRODUCCION = :IdProduccion
                   AND ACTIVO = 1",
                new { IdUsuario = idUsuario, pago.IdProduccion }, transaction);

            foreach (var descuento in pago.Descuentos)
            {
                await connection.ExecuteAsync(@"
                    INSERT INTO SHM_PRODUCCION_PAGO_DESCUENTO (
                        ID_PRODUCCION_PAGO_DESCUENTO, ID_PRODUCCION, ORDEN, TIPO_DESCUENTO, DESCRIPCION_DESCUENTO,
                        MTO_ITEM, NUMERO_DOCUMENTO, GUID_REGISTRO, ACTIVO, ID_CREADOR, FECHA_CREACION
                    ) VALUES (
                        SHM_PRODUCCION_PAGO_DSCTO_SEQ.NEXTVAL, :IdProduccion, :Orden, :TipoDescuento, :DescripcionDescuento,
                        :MtoItem, :NumeroDocumento, SYS_GUID(), 1, :IdUsuario, SYSDATE
                    )",
                    new
                    {
                        pago.IdProduccion,
                        descuento.Orden,
                        descuento.TipoDescuento,
                        descuento.DescripcionDescuento,
                        descuento.MtoItem,
                        descuento.NumeroDocumento,
                        IdUsuario = idUsuario
                    }, transaction);
            }

            transaction.Commit();

            return new ResultadoGuardarPagoDto
            {
                Accion = teniaPagoHhmm ? AccionGuardarPago.Actualizado : AccionGuardarPago.Creado,
                CambioEstado = !yaPagada
            };
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    private static bool MismosDescuentos(List<ProduccionPagoDescuento> a, List<ProduccionPagoDescuento> b)
        => a.Count == b.Count && a.Zip(b).All(par =>
            par.First.TipoDescuento == par.Second.TipoDescuento &&
            par.First.DescripcionDescuento == par.Second.DescripcionDescuento &&
            par.First.MtoItem == par.Second.MtoItem &&
            par.First.NumeroDocumento == par.Second.NumeroDocumento);

    /// <summary>Datos del pago ya guardados en la factura.</summary>
    private sealed class PagoGuardado
    {
        public string? Estado { get; set; }
        public int? FlgEstado { get; set; }
        public DateTime? FechaPago { get; set; }
        public string? NumeroOperacion { get; set; }
        public string? Banco { get; set; }
        public string? CuentaDeposito { get; set; }
        public decimal? MontoPagado { get; set; }
        public string? NumeroRetencion { get; set; }
        public decimal? MontoRetencion { get; set; }
        public decimal? MontoDescuento { get; set; }

        public bool EsIgualA(PagoFacturaDto p)
            => FlgEstado == p.FlgEstado && FechaPago == p.FechaPago && NumeroOperacion == p.NumeroOperacion
               && Banco == p.Banco && CuentaDeposito == p.CuentaDeposito
               && MontoPagado == p.MontoPagado
               && NumeroRetencion == p.NumeroRetencion && MontoRetencion == p.MontoRetencion
               && MontoDescuento == p.MontoDescuento;
    }
}
