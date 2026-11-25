using Dapper;
using Oracle.ManagedDataAccess.Client;
using SHM.AppDomain.DTOs.SincronizacionCuentas;
using SHM.AppDomain.Interfaces.Repositories;
using SHM.AppInfrastructure.Configurations;

namespace SHM.AppInfrastructure.Repositories;

/// <summary>
/// Consultas de la pantalla "Sincronizar cuentas".
///
/// <author>ADG Antonio</author>
/// <created>2026-11-22</created>
/// </summary>
public class SincronizacionCuentasRepository : ISincronizacionCuentasRepository
{
    private readonly string _connectionString;

    public SincronizacionCuentasRepository(DatabaseConfig databaseConfig)
    {
        _connectionString = databaseConfig.GetOraConnectionString();

        if (string.IsNullOrEmpty(_connectionString))
            throw new InvalidOperationException("La cadena de conexión de Oracle no está configurada.");
    }

    public async Task<List<CuentaPendienteDto>> GetPendientesAsync(DateTime? desde, DateTime? hasta, string? texto, int maximo)
    {
        using var connection = new OracleConnection(_connectionString);

        var sql = @"
            SELECT em.ID_ENTIDAD_MEDICA AS IdEntidadMedica,
                   em.GUID_REGISTRO     AS GuidRegistro,
                   em.RUC               AS Ruc,
                   em.RAZON_SOCIAL      AS RazonSocial,
                   em.CODIGO_ACREEDOR   AS CodigoAcreedor,
                   em.FECHA_CREACION    AS FechaCreacion
              FROM SHM_ENTIDAD_MEDICA em
             WHERE em.ACTIVO = 1
               AND em.CODIGO_ACREEDOR IS NOT NULL
               AND TRIM(em.CODIGO_ACREEDOR) IS NOT NULL
               AND NOT EXISTS (SELECT 1
                                 FROM SHM_ENTIDAD_CUENTA_BANCO c
                                WHERE c.ID_ENTIDAD_MEDICA = em.ID_ENTIDAD_MEDICA
                                  AND c.ACTIVO = 1)";

        var p = new DynamicParameters();

        if (desde.HasValue)
        {
            sql += " AND em.FECHA_CREACION >= :Desde";
            p.Add("Desde", desde.Value.Date);
        }
        if (hasta.HasValue)
        {
            sql += " AND em.FECHA_CREACION < :Hasta";
            p.Add("Hasta", hasta.Value.Date.AddDays(1));
        }
        if (!string.IsNullOrWhiteSpace(texto))
        {
            sql += " AND (UPPER(em.RUC) LIKE :Texto OR UPPER(em.RAZON_SOCIAL) LIKE :Texto OR UPPER(em.CODIGO_ACREEDOR) LIKE :Texto)";
            p.Add("Texto", "%" + texto.Trim().ToUpperInvariant() + "%");
        }

        sql = "SELECT * FROM (" + sql + " ORDER BY em.FECHA_CREACION DESC, em.RAZON_SOCIAL) WHERE ROWNUM <= :Maximo";
        p.Add("Maximo", maximo);

        return (await connection.QueryAsync<CuentaPendienteDto>(sql, p)).ToList();
    }

    public async Task<int> CountBancosActivosAsync()
    {
        using var connection = new OracleConnection(_connectionString);
        return await connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM SHM_BANCO WHERE ACTIVO = 1");
    }
}
