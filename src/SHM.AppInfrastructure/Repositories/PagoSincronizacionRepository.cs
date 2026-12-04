using Dapper;
using Oracle.ManagedDataAccess.Client;
using SHM.AppDomain.DTOs.PagoSincronizacion;
using SHM.AppDomain.Interfaces.Repositories;
using SHM.AppInfrastructure.Configurations;

namespace SHM.AppInfrastructure.Repositories;

/// <summary>
/// Consultas del proceso periodico de sincronizacion de pagos con SAP y del aviso de pago.
///
/// <author>ADG Antonio</author>
/// <created>2026-11-20</created>
/// </summary>
public class PagoSincronizacionRepository : IPagoSincronizacionRepository
{
    private const int TamanoLote = 500;

    // Datos del comprobante y del pago (sin WHERE): lo usan el aviso por correo y la bitacora
    private const string SelectDatosPago = @"
            SELECT p.ID_PRODUCCION          AS IdProduccion,
                   p.ID_ENTIDAD_MEDICA      AS IdEntidadMedica,
                   p.ID_SEDE                AS IdSede,
                   em.RAZON_SOCIAL          AS RazonSocial,
                   em.RUC                   AS Ruc,
                   p.TIPO_COMPROBANTE       AS TipoComprobante,
                   p.SERIE                  AS Serie,
                   p.NUMERO                 AS Numero,
                   p.FECHA_EMISION          AS FechaEmision,
                   p.NUMERO_PRODUCCION      AS NumeroProduccion,
                   s.NOMBRE                 AS NombreSede,
                   p.MTO_SUBTOTAL           AS MtoSubtotal,
                   p.MTO_IGV                AS MtoIgv,
                   p.MTO_RENTA              AS MtoRenta,
                   p.MTO_TOTAL              AS MtoTotal,
                   p.MTO_DETRACCION         AS MtoDetraccion,
                   p.PORC_DETRACCION        AS PorcDetraccion,
                   p.PAGO_FECHA             AS PagoFecha,
                   p.PAGO_BANCO             AS PagoBanco,
                   p.PAGO_CUENTA_DEPOSITO   AS PagoCuentaDeposito,
                   p.PAGO_NUMERO_OPERACION  AS PagoNumeroOperacion,
                   p.PAGO_MONTO_PAGADO      AS PagoMontoPagado,
                   ecb.MONEDA               AS Moneda
              FROM SHM_PRODUCCION p
              JOIN SHM_ENTIDAD_MEDICA em ON em.ID_ENTIDAD_MEDICA = p.ID_ENTIDAD_MEDICA
              LEFT JOIN SHM_SEDE s ON s.ID_SEDE = p.ID_SEDE
              LEFT JOIN SHM_ENTIDAD_CUENTA_BANCO ecb ON ecb.ID_CUENTA_BANCO = p.ID_CUENTA_BANCO";

    private readonly string _connectionString;

    public PagoSincronizacionRepository(DatabaseConfig databaseConfig)
    {
        _connectionString = databaseConfig.GetOraConnectionString();

        if (string.IsNullOrEmpty(_connectionString))
            throw new InvalidOperationException("La cadena de conexión de Oracle no está configurada.");
    }

    public async Task<List<PagoPendienteSincronizarDto>> GetPendientesSincronizarAsync()
    {
        using var connection = new OracleConnection(_connectionString);

        var sql = @"
            SELECT p.ID_PRODUCCION      AS IdProduccion,
                   p.ID_ENTIDAD_MEDICA  AS IdEntidadMedica,
                   em.CODIGO_ACREEDOR   AS CodigoAcreedor,
                   p.TIPO_COMPROBANTE   AS TipoComprobante,
                   p.SERIE              AS Serie,
                   p.NUMERO             AS Numero,
                   p.FECHA_EMISION      AS FechaEmision
              FROM SHM_PRODUCCION p
              JOIN SHM_ENTIDAD_MEDICA em ON em.ID_ENTIDAD_MEDICA = p.ID_ENTIDAD_MEDICA
             WHERE p.ACTIVO = 1
               AND p.ESTADO = 'FACTURA_ORDEN_PAGO'
               AND (p.PAGO_ESTADO IS NULL OR UPPER(TRIM(p.PAGO_ESTADO)) NOT IN ('PAGADA', 'PAGADO'))
               AND EXISTS (SELECT 1
                             FROM SHM_ORDEN_PAGO_PRODUCCION opp
                             JOIN SHM_ORDEN_PAGO op ON op.ID_ORDEN_PAGO = opp.ID_ORDEN_PAGO
                            WHERE opp.ID_PRODUCCION = p.ID_PRODUCCION
                              AND opp.ACTIVO = 1
                              AND op.ACTIVO = 1
                              AND op.ESTADO = 'APROBADO')
             ORDER BY p.ID_PRODUCCION";

        return (await connection.QueryAsync<PagoPendienteSincronizarDto>(sql)).ToList();
    }

    public async Task<List<PagoPendienteNotificarDto>> GetPendientesNotificarAsync(DateTime? pagadasDesde)
    {
        using var connection = new OracleConnection(_connectionString);

        var sql = SelectDatosPago + @"
             WHERE p.ACTIVO = 1
               AND UPPER(TRIM(p.PAGO_ESTADO)) IN ('PAGADA', 'PAGADO')
               AND p.PAGO_FECHA_NOTIFICACION IS NULL";

        var parametros = new DynamicParameters();
        if (pagadasDesde.HasValue)
        {
            sql += " AND p.PAGO_FECHA >= :Desde";
            parametros.Add("Desde", pagadasDesde.Value.Date);
        }

        sql += " ORDER BY p.ID_ENTIDAD_MEDICA, p.ID_PRODUCCION";

        return (await connection.QueryAsync<PagoPendienteNotificarDto>(sql, parametros)).ToList();
    }

    public async Task<List<PagoPendienteNotificarDto>> GetPendientesNotificarHhmmAsync(DateTime? pagadasDesde)
    {
        using var connection = new OracleConnection(_connectionString);

        // PAGO_FLG_ESTADO solo lo llena el API de pagos: los pagos antiguos de SAP no se avisan por aqui
        var sql = SelectDatosPago + @"
             WHERE p.ACTIVO = 1
               AND p.ESTADO = 'FACTURA_PAGADA'
               AND p.PAGO_FLG_ESTADO = :Pagado
               AND p.PAGO_FECHA_NOTIFICACION IS NULL";

        var parametros = new DynamicParameters();
        parametros.Add("Pagado", SHM.AppDomain.Constants.EstadoPagoHhmm.Pagado);
        if (pagadasDesde.HasValue)
        {
            sql += " AND p.PAGO_FECHA >= :Desde";
            parametros.Add("Desde", pagadasDesde.Value.Date);
        }

        sql += " ORDER BY p.ID_ENTIDAD_MEDICA, p.ID_SEDE, p.ID_PRODUCCION";

        return (await connection.QueryAsync<PagoPendienteNotificarDto>(sql, parametros)).ToList();
    }

    public async Task MarcarNotificadasAsync(IEnumerable<int> idsProduccion)
    {
        var ids = idsProduccion.Distinct().ToList();
        if (ids.Count == 0) return;

        using var connection = new OracleConnection(_connectionString);
        foreach (var lote in ids.Chunk(TamanoLote))
        {
            var sql = @"
                UPDATE SHM_PRODUCCION
                   SET PAGO_FECHA_NOTIFICACION = SYSDATE
                 WHERE ID_PRODUCCION IN :Ids";
            await connection.ExecuteAsync(sql, new { Ids = lote.ToList() });
        }
    }

    public async Task<DateTime?> GetFechaNotificacionAsync(int idProduccion)
    {
        using var connection = new OracleConnection(_connectionString);
        return await connection.ExecuteScalarAsync<DateTime?>(
            "SELECT PAGO_FECHA_NOTIFICACION FROM SHM_PRODUCCION WHERE ID_PRODUCCION = :IdProduccion",
            new { IdProduccion = idProduccion });
    }

    public async Task<List<FacturaPorMarcarPagadaDto>> GetFacturasPorMarcarPagadasAsync()
    {
        using var connection = new OracleConnection(_connectionString);

        var sql = @"
            SELECT p.ID_PRODUCCION      AS IdProduccion,
                   p.GUID_REGISTRO      AS GuidProduccion,
                   op.ID_ORDEN_PAGO     AS IdOrdenPago,
                   op.NUMERO_ORDEN_PAGO AS NumeroOrdenPago
              FROM SHM_PRODUCCION p
              JOIN SHM_ORDEN_PAGO_PRODUCCION opp ON opp.ID_PRODUCCION = p.ID_PRODUCCION AND opp.ACTIVO = 1
              JOIN SHM_ORDEN_PAGO op             ON op.ID_ORDEN_PAGO = opp.ID_ORDEN_PAGO
             WHERE p.ACTIVO = 1
               AND p.ESTADO = 'FACTURA_ORDEN_PAGO'
               AND UPPER(TRIM(p.PAGO_ESTADO)) IN ('PAGADA', 'PAGADO')
               AND op.ACTIVO = 1
               AND op.ESTADO = 'APROBADO'
             ORDER BY op.ID_ORDEN_PAGO, p.ID_PRODUCCION";

        return (await connection.QueryAsync<FacturaPorMarcarPagadaDto>(sql)).ToList();
    }

    public async Task<List<PagoPendienteNotificarDto>> GetDatosPagoAsync(IEnumerable<int> idsProduccion)
    {
        var ids = idsProduccion.Distinct().ToList();
        var resultado = new List<PagoPendienteNotificarDto>();
        if (ids.Count == 0) return resultado;

        using var connection = new OracleConnection(_connectionString);
        foreach (var lote in ids.Chunk(TamanoLote))
        {
            var sql = SelectDatosPago + " WHERE p.ID_PRODUCCION IN :Ids";
            resultado.AddRange(await connection.QueryAsync<PagoPendienteNotificarDto>(sql, new { Ids = lote.ToList() }));
        }
        return resultado;
    }

    public async Task<int> GetCantidadFacturasOrdenAsync(int idOrdenPago)
    {
        using var connection = new OracleConnection(_connectionString);

        var sql = @"
            SELECT COUNT(*)
              FROM SHM_ORDEN_PAGO_PRODUCCION opp
              JOIN SHM_PRODUCCION p ON p.ID_PRODUCCION = opp.ID_PRODUCCION
             WHERE opp.ID_ORDEN_PAGO = :IdOrdenPago
               AND opp.ACTIVO = 1
               AND p.ACTIVO = 1";

        return await connection.ExecuteScalarAsync<int>(sql, new { IdOrdenPago = idOrdenPago });
    }
}
