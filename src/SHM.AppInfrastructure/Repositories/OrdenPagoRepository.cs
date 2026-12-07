using Dapper;
using Oracle.ManagedDataAccess.Client;
using SHM.AppDomain.Entities;
using SHM.AppDomain.Interfaces.Repositories;
using SHM.AppInfrastructure.Configurations;

namespace SHM.AppInfrastructure.Repositories;

/// <summary>
/// Repositorio para la gestion de ordenes de pago.
/// Utiliza Dapper con Oracle Database.
///
/// <author>ADG Antonio</author>
/// <created>2026-02-03</created>
/// </summary>
public class OrdenPagoRepository : IOrdenPagoRepository
{
    private readonly string _connectionString;

    private const string SELECT_BASE = @"
        SELECT
            op.ID_ORDEN_PAGO as IdOrdenPago,
            op.ID_SEDE as IdSede,
            op.ID_BANCO as IdBanco,
            op.NUMERO_ORDEN_PAGO as NumeroOrdenPago,
            op.FECHA_GENERACION as FechaGeneracion,
            op.ESTADO as Estado,
            op.MTO_CONSUMO_ACUM as MtoConsumoAcum,
            op.MTO_DESCUENTO_ACUM as MtoDescuentoAcum,
            op.MTO_SUBTOTAL_ACUM as MtoSubtotalAcum,
            op.MTO_RENTA_ACUM as MtoRentaAcum,
            op.MTO_IGV_ACUM as MtoIgvAcum,
            op.MTO_TOTAL_ACUM as MtoTotalAcum,
            op.CANT_COMPROBANTES as CantComprobantes,
            op.CANT_LIQUIDACIONES as CantLiquidaciones,
            op.COMENTARIOS as Comentarios,
            op.GUID_REGISTRO as GuidRegistro,
            op.ACTIVO as Activo,
            op.ID_CREADOR as IdCreador,
            op.FECHA_CREACION as FechaCreacion,
            op.ID_MODIFICADOR as IdModificador,
            op.FECHA_MODIFICACION as FechaModificacion,
            b.NOMBRE_BANCO as NombreBanco,
            s.NOMBRE as NombreSede,
            op.FECHA_APROBACION as FechaAprobacion,
            (SELECT opa1.ESTADO FROM SHM_ORDEN_PAGO_APROBACION opa1
             INNER JOIN SHM_PERFIL_APROBACION pa1 ON pa1.ID_PERFIL_APROBACION = opa1.ID_PERFIL_APROBACION
             WHERE opa1.ID_ORDEN_PAGO = op.ID_ORDEN_PAGO
               AND pa1.CODIGO = 'JEFE_SEDE'
               AND opa1.ACTIVO = 1) AS EstadoAprobJefeSede,
            (SELECT opa2.ESTADO FROM SHM_ORDEN_PAGO_APROBACION opa2
             INNER JOIN SHM_PERFIL_APROBACION pa2 ON pa2.ID_PERFIL_APROBACION = opa2.ID_PERFIL_APROBACION
             WHERE opa2.ID_ORDEN_PAGO = op.ID_ORDEN_PAGO
               AND pa2.CODIGO = 'JEFE_CORPORATIVO'
               AND opa2.ACTIVO = 1) AS EstadoAprobJefeCorp
        FROM SHM_ORDEN_PAGO op
        LEFT JOIN SHM_BANCO b ON op.ID_BANCO = b.ID_BANCO
        LEFT JOIN SHM_SEDE s ON op.ID_SEDE = s.ID_SEDE";

    public OrdenPagoRepository(DatabaseConfig databaseConfig)
    {
        _connectionString = databaseConfig.GetOraConnectionString();

        if (string.IsNullOrEmpty(_connectionString))
            throw new InvalidOperationException("La cadena de conexion de Oracle no esta configurada.");
    }

    /// <summary>
    /// Obtiene todas las ordenes de pago registradas.
    /// </summary>
    public async Task<IEnumerable<OrdenPago>> GetAllAsync()
    {
        using var connection = new OracleConnection(_connectionString);

        var sql = $@"{SELECT_BASE}
            ORDER BY op.ID_ORDEN_PAGO DESC";

        return await connection.QueryAsync<OrdenPago>(sql);
    }

    /// <summary>
    /// Obtiene todas las ordenes de pago activas.
    /// </summary>
    public async Task<IEnumerable<OrdenPago>> GetAllActiveAsync()
    {
        using var connection = new OracleConnection(_connectionString);

        var sql = $@"{SELECT_BASE}
            WHERE op.ACTIVO = 1
            ORDER BY op.ID_ORDEN_PAGO DESC";

        return await connection.QueryAsync<OrdenPago>(sql);
    }

    /// <summary>
    /// Obtiene una orden de pago por su identificador.
    /// </summary>
    public async Task<OrdenPago?> GetByIdAsync(int id)
    {
        using var connection = new OracleConnection(_connectionString);

        var sql = $@"{SELECT_BASE}
            WHERE op.ID_ORDEN_PAGO = :Id";

        return await connection.QueryFirstOrDefaultAsync<OrdenPago>(sql, new { Id = id });
    }

    /// <summary>
    /// Obtiene una orden de pago por su GUID.
    /// </summary>
    public async Task<OrdenPago?> GetByGuidAsync(string guid)
    {
        using var connection = new OracleConnection(_connectionString);

        var sql = $@"{SELECT_BASE}
            WHERE op.GUID_REGISTRO = :Guid";

        return await connection.QueryFirstOrDefaultAsync<OrdenPago>(sql, new { Guid = guid });
    }

    /// <summary>
    /// Obtiene una orden de pago por su numero.
    /// </summary>
    public async Task<OrdenPago?> GetByNumeroOrdenPagoAsync(string numeroOrdenPago)
    {
        using var connection = new OracleConnection(_connectionString);

        var sql = $@"{SELECT_BASE}
            WHERE op.NUMERO_ORDEN_PAGO = :NumeroOrdenPago";

        return await connection.QueryFirstOrDefaultAsync<OrdenPago>(sql, new { NumeroOrdenPago = numeroOrdenPago });
    }

    /// <summary>
    /// Obtiene ordenes de pago por banco.
    /// </summary>
    public async Task<IEnumerable<OrdenPago>> GetByBancoAsync(int idBanco)
    {
        using var connection = new OracleConnection(_connectionString);

        var sql = $@"{SELECT_BASE}
            WHERE op.ID_BANCO = :IdBanco AND op.ACTIVO = 1
            ORDER BY op.ID_ORDEN_PAGO DESC";

        return await connection.QueryAsync<OrdenPago>(sql, new { IdBanco = idBanco });
    }

    /// <summary>
    /// Obtiene ordenes de pago por estado.
    /// </summary>
    public async Task<IEnumerable<OrdenPago>> GetByEstadoAsync(string estado)
    {
        using var connection = new OracleConnection(_connectionString);

        var sql = $@"{SELECT_BASE}
            WHERE op.ESTADO = :Estado AND op.ACTIVO = 1
            ORDER BY op.ID_ORDEN_PAGO DESC";

        return await connection.QueryAsync<OrdenPago>(sql, new { Estado = estado });
    }

    /// <summary>
    /// Obtiene ordenes de pago por rango de fecha de generacion.
    /// </summary>
    public async Task<IEnumerable<OrdenPago>> GetByFechaGeneracionAsync(DateTime fechaInicio, DateTime fechaFin)
    {
        using var connection = new OracleConnection(_connectionString);

        var sql = $@"{SELECT_BASE}
            WHERE op.FECHA_GENERACION >= :FechaInicio
              AND op.FECHA_GENERACION <= :FechaFin
              AND op.ACTIVO = 1
            ORDER BY op.FECHA_GENERACION DESC";

        return await connection.QueryAsync<OrdenPago>(sql, new { FechaInicio = fechaInicio, FechaFin = fechaFin });
    }

    /// <summary>
    /// Obtiene las ordenes de pago pendientes de aprobacion para un usuario.
    /// Filtra por: orden EN_APROBACION, nivel pendiente, perfil del usuario,
    /// coincidencia de sede y aprobacion secuencial (niveles anteriores aprobados).
    /// </summary>
    public async Task<IEnumerable<OrdenPago>> GetPendingForApprovalByUserAsync(int idUsuario)
    {
        using var connection = new OracleConnection(_connectionString);

        var sql = $@"{SELECT_BASE}
            INNER JOIN SHM_ORDEN_PAGO_APROBACION opa ON op.ID_ORDEN_PAGO = opa.ID_ORDEN_PAGO
                AND opa.ACTIVO = 1 AND opa.ESTADO = 'APROBACION_PENDIENTE'
            INNER JOIN SHM_PERFIL_APROBACION_USUARIO pau ON opa.ID_PERFIL_APROBACION = pau.ID_PERFIL_APROBACION
                AND pau.ID_USUARIO = :IdUsuario
            WHERE op.ESTADO = 'APROBACION_PENDIENTE' AND op.ACTIVO = 1
              AND (pau.ID_SEDE IS NULL OR pau.ID_SEDE = op.ID_SEDE)
              AND NOT EXISTS (
                  SELECT 1 FROM SHM_ORDEN_PAGO_APROBACION opa2
                  WHERE opa2.ID_ORDEN_PAGO = op.ID_ORDEN_PAGO
                    AND opa2.ACTIVO = 1
                    AND opa2.ORDEN < opa.ORDEN
                    AND opa2.ESTADO <> 'APROBADO'
              )
            ORDER BY op.FECHA_GENERACION DESC";

        return await connection.QueryAsync<OrdenPago>(sql, new { IdUsuario = idUsuario });
    }

    /// <summary>
    /// Actualiza solo el estado de una orden de pago.
    /// </summary>
    public async Task<bool> UpdateEstadoAsync(int idOrdenPago, string estado, int idModificador)
    {
        using var connection = new OracleConnection(_connectionString);

        var sql = @"
            UPDATE SHM_ORDEN_PAGO
            SET ESTADO             = :Estado,
                FECHA_APROBACION   = CASE
                                       WHEN :Estado = 'APROBADO' THEN SYSDATE
                                       WHEN :Estado = 'DEVUELTO' THEN NULL
                                       ELSE FECHA_APROBACION
                                     END,
                ID_MODIFICADOR     = :IdModificador,
                FECHA_MODIFICACION = SYSDATE
            WHERE ID_ORDEN_PAGO = :IdOrdenPago";

        var rowsAffected = await connection.ExecuteAsync(sql, new
        {
            IdOrdenPago = idOrdenPago,
            Estado = estado,
            IdModificador = idModificador
        });

        return rowsAffected > 0;
    }

    /// <summary>
    /// Crea una nueva orden de pago.
    /// </summary>
    public async Task<int> CreateAsync(OrdenPago ordenPago)
    {
        using var connection = new OracleConnection(_connectionString);

        var sql = @"
            INSERT INTO SHM_ORDEN_PAGO (
                ID_ORDEN_PAGO,
                ID_SEDE,
                ID_BANCO,
                NUMERO_ORDEN_PAGO,
                FECHA_GENERACION,
                ESTADO,
                MTO_CONSUMO_ACUM,
                MTO_DESCUENTO_ACUM,
                MTO_SUBTOTAL_ACUM,
                MTO_RENTA_ACUM,
                MTO_IGV_ACUM,
                MTO_TOTAL_ACUM,
                CANT_COMPROBANTES,
                CANT_LIQUIDACIONES,
                COMENTARIOS,
                GUID_REGISTRO,
                ACTIVO,
                ID_CREADOR,
                FECHA_CREACION
            ) VALUES (
                SHM_ORDEN_PAGO_SEQ.NEXTVAL,
                :IdSede,
                :IdBanco,
                :NumeroOrdenPago,
                :FechaGeneracion,
                :Estado,
                :MtoConsumoAcum,
                :MtoDescuentoAcum,
                :MtoSubtotalAcum,
                :MtoRentaAcum,
                :MtoIgvAcum,
                :MtoTotalAcum,
                :CantComprobantes,
                :CantLiquidaciones,
                :Comentarios,
                SYS_GUID(),
                1,
                :IdCreador,
                SYSDATE
            )
            RETURNING ID_ORDEN_PAGO INTO :IdOrdenPago";

        var parameters = new DynamicParameters();
        parameters.Add("IdSede", ordenPago.IdSede);
        parameters.Add("IdBanco", ordenPago.IdBanco);
        parameters.Add("NumeroOrdenPago", ordenPago.NumeroOrdenPago);
        parameters.Add("FechaGeneracion", ordenPago.FechaGeneracion);
        parameters.Add("Estado", ordenPago.Estado);
        parameters.Add("MtoConsumoAcum", ordenPago.MtoConsumoAcum);
        parameters.Add("MtoDescuentoAcum", ordenPago.MtoDescuentoAcum);
        parameters.Add("MtoSubtotalAcum", ordenPago.MtoSubtotalAcum);
        parameters.Add("MtoRentaAcum", ordenPago.MtoRentaAcum);
        parameters.Add("MtoIgvAcum", ordenPago.MtoIgvAcum);
        parameters.Add("MtoTotalAcum", ordenPago.MtoTotalAcum);
        parameters.Add("CantComprobantes", ordenPago.CantComprobantes);
        parameters.Add("CantLiquidaciones", ordenPago.CantLiquidaciones);
        parameters.Add("Comentarios", ordenPago.Comentarios);
        parameters.Add("IdCreador", ordenPago.IdCreador);
        parameters.Add("IdOrdenPago", dbType: System.Data.DbType.Int32, direction: System.Data.ParameterDirection.Output);

        await connection.ExecuteAsync(sql, parameters);

        return parameters.Get<int>("IdOrdenPago");
    }

    /// <summary>
    /// Actualiza una orden de pago existente.
    /// </summary>
    public async Task<bool> UpdateAsync(OrdenPago ordenPago)
    {
        using var connection = new OracleConnection(_connectionString);

        var sql = @"
            UPDATE SHM_ORDEN_PAGO
            SET
                ID_BANCO = :IdBanco,
                NUMERO_ORDEN_PAGO = :NumeroOrdenPago,
                FECHA_GENERACION = :FechaGeneracion,
                ESTADO = :Estado,
                MTO_CONSUMO_ACUM = :MtoConsumoAcum,
                MTO_DESCUENTO_ACUM = :MtoDescuentoAcum,
                MTO_SUBTOTAL_ACUM = :MtoSubtotalAcum,
                MTO_RENTA_ACUM = :MtoRentaAcum,
                MTO_IGV_ACUM = :MtoIgvAcum,
                MTO_TOTAL_ACUM = :MtoTotalAcum,
                CANT_COMPROBANTES = :CantComprobantes,
                CANT_LIQUIDACIONES = :CantLiquidaciones,
                COMENTARIOS = :Comentarios,
                ID_MODIFICADOR = :IdModificador,
                FECHA_MODIFICACION = SYSDATE
            WHERE ID_ORDEN_PAGO = :IdOrdenPago";

        var rowsAffected = await connection.ExecuteAsync(sql, new
        {
            ordenPago.IdOrdenPago,
            ordenPago.IdBanco,
            ordenPago.NumeroOrdenPago,
            ordenPago.FechaGeneracion,
            ordenPago.Estado,
            ordenPago.MtoConsumoAcum,
            ordenPago.MtoDescuentoAcum,
            ordenPago.MtoSubtotalAcum,
            ordenPago.MtoRentaAcum,
            ordenPago.MtoIgvAcum,
            ordenPago.MtoTotalAcum,
            ordenPago.CantComprobantes,
            ordenPago.CantLiquidaciones,
            ordenPago.Comentarios,
            ordenPago.IdModificador
        });

        return rowsAffected > 0;
    }

    /// <summary>
    /// Elimina logicamente una orden de pago.
    /// </summary>
    public async Task<bool> DeleteAsync(int id, int idModificador)
    {
        using var connection = new OracleConnection(_connectionString);

        var sql = @"
            UPDATE SHM_ORDEN_PAGO
            SET ACTIVO = 0,
                ID_MODIFICADOR = :IdModificador,
                FECHA_MODIFICACION = SYSDATE
            WHERE ID_ORDEN_PAGO = :Id";

        var rowsAffected = await connection.ExecuteAsync(sql, new { Id = id, IdModificador = idModificador });

        return rowsAffected > 0;
    }

    /// <summary>
    /// Obtiene el siguiente correlativo de orden de pago para una sede, anio y mes dados.
    /// Cuenta las ordenes existentes para ese periodo y devuelve el siguiente numero.
    /// </summary>
    public async Task<int> GetSiguienteCorrelativoAsync(int idSede, int anio, int mes)
    {
        using var connection = new OracleConnection(_connectionString);

        var sql = @"
            SELECT COUNT(*) + 1
            FROM SHM_ORDEN_PAGO
            WHERE ID_SEDE = :IdSede
              AND EXTRACT(YEAR FROM FECHA_GENERACION) = :Anio
              AND EXTRACT(MONTH FROM FECHA_GENERACION) = :Mes
              AND ACTIVO = 1";

        return await connection.ExecuteScalarAsync<int>(sql, new { IdSede = idSede, Anio = anio, Mes = mes });
    }

    /// <summary>
    /// Obtiene el listado paginado de ordenes de pago con filtros aplicados en BD.
    /// Compatible con Oracle 11g (ROWNUM).
    /// </summary>
    public async Task<(IEnumerable<OrdenPago> Items, int TotalCount)> GetPaginatedListAsync(
        int? idBanco, string? estado, int? idSede, int pageNumber, int pageSize)
    {
        using var connection = new OracleConnection(_connectionString);

        // estado admite varios valores separados por coma (por ejemplo "APROBADO,PAGADO")
        var estados = (estado ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var whereClause = "WHERE op.ACTIVO = 1";
        if (idBanco.HasValue && idBanco.Value > 0)
            whereClause += " AND op.ID_BANCO = :IdBanco";
        if (estados.Length == 1)
            whereClause += " AND op.ESTADO = :Estado";
        else if (estados.Length > 1)
            whereClause += " AND op.ESTADO IN :Estados";
        if (idSede.HasValue && idSede.Value > 0)
            whereClause += " AND op.ID_SEDE = :IdSede";

        var countSql = $@"
            SELECT COUNT(1)
            FROM SHM_ORDEN_PAGO op
            {whereClause}";

        var totalCount = await connection.ExecuteScalarAsync<int>(countSql,
            new { IdBanco = idBanco, Estado = estados.FirstOrDefault(), Estados = estados, IdSede = idSede });

        var minRow = (pageNumber - 1) * pageSize;
        var maxRow = pageNumber * pageSize;

        var sql = $@"
            SELECT * FROM (
                SELECT a.*, ROWNUM rnum FROM (
                    {SELECT_BASE}
                    {whereClause}
                    ORDER BY op.ID_ORDEN_PAGO DESC
                ) a WHERE ROWNUM <= :MaxRow
            ) WHERE rnum > :MinRow";

        var items = await connection.QueryAsync<OrdenPago>(sql,
            new { IdBanco = idBanco, Estado = estados.FirstOrDefault(), Estados = estados, IdSede = idSede, MaxRow = maxRow, MinRow = minRow });

        return (items, totalCount);
    }

    /// <summary>
    /// Anula una orden de pago y revierte sus producciones asociadas a FACTURA_LIQUIDADA.
    /// Ejecuta ambas operaciones dentro de una transaccion.
    /// </summary>
    public async Task<bool> AnularAsync(int idOrdenPago, int idModificador)
    {
        using var connection = new OracleConnection(_connectionString);
        await connection.OpenAsync();
        using var transaction = connection.BeginTransaction();

        try
        {
            var sqlAnularOrden = @"
                UPDATE SHM_ORDEN_PAGO
                SET ESTADO = 'ANULADO',
                    ID_MODIFICADOR = :IdModificador,
                    FECHA_MODIFICACION = SYSDATE
                WHERE ID_ORDEN_PAGO = :IdOrdenPago";

            var rowsOrden = await connection.ExecuteAsync(sqlAnularOrden,
                new { IdOrdenPago = idOrdenPago, IdModificador = idModificador },
                transaction);

            if (rowsOrden == 0)
            {
                transaction.Rollback();
                return false;
            }

            var sqlRevertirProducciones = @"
                UPDATE SHM_PRODUCCION T1
                SET T1.ESTADO = 'FACTURA_LIQUIDADA',
                    T1.ID_MODIFICADOR = :IdModificador,
                    T1.FECHA_MODIFICACION = SYSDATE
                WHERE T1.ACTIVO = 1
                  AND T1.ID_PRODUCCION IN (
                      SELECT opp.ID_PRODUCCION
                      FROM SHM_ORDEN_PAGO_PRODUCCION opp
                      WHERE opp.ID_ORDEN_PAGO = :IdOrdenPago
                        AND opp.ACTIVO = 1
                  )";

            await connection.ExecuteAsync(sqlRevertirProducciones,
                new { IdOrdenPago = idOrdenPago, IdModificador = idModificador },
                transaction);

            transaction.Commit();
            return true;
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    /// <summary>
    /// Obtiene las ordenes de pago procesadas por el usuario (aprobadas o devueltas).
    /// Busca en SHM_ORDEN_PAGO_APROBACION los registros donde el usuario tiene estado APROBADO o DEVUELTO.
    /// </summary>
    public async Task<IEnumerable<OrdenPago>> GetApprovedByUserAsync(int idUsuario)
    {
        using var connection = new OracleConnection(_connectionString);

        var sql = $@"{SELECT_BASE}
            INNER JOIN SHM_ORDEN_PAGO_APROBACION opa ON op.ID_ORDEN_PAGO = opa.ID_ORDEN_PAGO
                AND opa.ACTIVO = 1 AND opa.ESTADO IN ('APROBADO', 'DEVUELTO')
            INNER JOIN SHM_PERFIL_APROBACION_USUARIO pau ON opa.ID_PERFIL_APROBACION = pau.ID_PERFIL_APROBACION
                AND pau.ID_USUARIO = :IdUsuario
            WHERE op.ACTIVO = 1
              AND (pau.ID_SEDE IS NULL OR pau.ID_SEDE = op.ID_SEDE)
            ORDER BY opa.FECHA_MODIFICACION DESC";

        return await connection.QueryAsync<OrdenPago>(sql, new { IdUsuario = idUsuario });
    }

    /// <summary>
    /// Cuenta las producciones de una orden de pago que NO estan en estado FACTURA_PAGADA.
    ///
    /// <author>ADG Vladimir D</author>
    /// <created>2026-04-11</created>
    /// </summary>
    public async Task<int> GetCountProduccionesNotPagadasAsync(int idOrdenPago)
    {
        using var connection = new OracleConnection(_connectionString);

        var sql = @"
            SELECT COUNT(1)
            FROM SHM_ORDEN_PAGO_PRODUCCION OPP
            INNER JOIN SHM_PRODUCCION P ON P.ID_PRODUCCION = OPP.ID_PRODUCCION
            WHERE OPP.ID_ORDEN_PAGO = :IdOrdenPago
              AND OPP.ACTIVO = 1
              AND P.ACTIVO = 1
              AND P.ESTADO != 'FACTURA_PAGADA'";

        return await connection.ExecuteScalarAsync<int>(sql, new { IdOrdenPago = idOrdenPago });
    }
}
