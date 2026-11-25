using Dapper;
using Oracle.ManagedDataAccess.Client;
using SHM.AppDomain.DTOs.EnvioAcceso;
using SHM.AppDomain.Interfaces.Repositories;
using SHM.AppInfrastructure.Configurations;

namespace SHM.AppInfrastructure.Repositories;

/// <summary>
/// Consultas de la pantalla "Enviar accesos".
/// Un usuario "creado por carga masiva" es el usuario externo de login igual al RUC de una compania que tiene
/// la entrada de bitacora CARGA_MASIVA. Requiere las columnas FECHA_ENVIO_BIENVENIDA y FECHA_ACTIVACION
/// (patch_20261122_envio_accesos.sql).
///
/// <author>ADG Antonio</author>
/// <created>2026-11-22</created>
/// </summary>
public class EnvioAccesoRepository : IEnvioAccesoRepository
{
    private const string SelectBase = @"
            SELECT u.ID_USUARIO              AS IdUsuario,
                   u.GUID_REGISTRO           AS GuidUsuario,
                   u.LOGIN                   AS Login,
                   u.EMAIL                   AS Email,
                   u.NOMBRES                 AS Nombres,
                   u.APELLIDO_PATERNO        AS ApellidoPaterno,
                   em.ID_ENTIDAD_MEDICA      AS IdEntidadMedica,
                   em.RAZON_SOCIAL           AS RazonSocial,
                   u.FECHA_CREACION          AS FechaCreacion,
                   u.FECHA_ENVIO_BIENVENIDA  AS FechaEnvioBienvenida,
                   u.FECHA_EXPIRACION_TOKEN  AS FechaExpiracionToken,
                   CASE WHEN u.TOKEN_RECUPERACION IS NULL THEN 0 ELSE 1 END AS TieneToken
              FROM SHM_SEG_USUARIO u
              JOIN SHM_ENTIDAD_MEDICA em ON em.ID_ENTIDAD_MEDICA = u.ID_ENTIDAD_MEDICA";

    private const string CondicionesCargaMasiva = @"
             WHERE u.TIPO_USUARIO = 'E'
               AND u.ACTIVO = 1
               AND em.ACTIVO = 1
               AND u.LOGIN = em.RUC
               AND EXISTS (SELECT 1
                             FROM SHM_BITACORA b
                            WHERE b.ENTIDAD = 'SHM_ENTIDAD_MEDICA'
                              AND b.ID_ENTIDAD = em.ID_ENTIDAD_MEDICA
                              AND b.ACCION = 'CARGA_MASIVA'
                              AND b.ACTIVO = 1)";

    private readonly string _connectionString;

    public EnvioAccesoRepository(DatabaseConfig databaseConfig)
    {
        _connectionString = databaseConfig.GetOraConnectionString();

        if (string.IsNullOrEmpty(_connectionString))
            throw new InvalidOperationException("La cadena de conexión de Oracle no está configurada.");
    }

    public async Task<List<AccesoPendienteDto>> GetPendientesAsync(DateTime? desde, DateTime? hasta, string? texto, int maximo)
    {
        using var connection = new OracleConnection(_connectionString);

        var sql = SelectBase + CondicionesCargaMasiva + " AND u.FECHA_ACTIVACION IS NULL";
        var p = new DynamicParameters();

        if (desde.HasValue)
        {
            sql += " AND u.FECHA_CREACION >= :Desde";
            p.Add("Desde", desde.Value.Date);
        }
        if (hasta.HasValue)
        {
            sql += " AND u.FECHA_CREACION < :Hasta";
            p.Add("Hasta", hasta.Value.Date.AddDays(1));
        }
        if (!string.IsNullOrWhiteSpace(texto))
        {
            sql += " AND (UPPER(u.LOGIN) LIKE :Texto OR UPPER(em.RAZON_SOCIAL) LIKE :Texto OR UPPER(u.EMAIL) LIKE :Texto)";
            p.Add("Texto", "%" + texto.Trim().ToUpperInvariant() + "%");
        }

        sql = "SELECT * FROM (" + sql + " ORDER BY u.FECHA_CREACION DESC, em.RAZON_SOCIAL) WHERE ROWNUM <= :Maximo";
        p.Add("Maximo", maximo);

        return (await connection.QueryAsync<AccesoPendienteDto>(sql, p)).ToList();
    }

    public async Task<AccesoPendienteDto?> GetPendienteByGuidAsync(string guidUsuario)
    {
        using var connection = new OracleConnection(_connectionString);

        var sql = SelectBase + CondicionesCargaMasiva +
                  " AND u.FECHA_ACTIVACION IS NULL AND u.GUID_REGISTRO = :Guid";

        return await connection.QueryFirstOrDefaultAsync<AccesoPendienteDto>(sql, new { Guid = guidUsuario });
    }

    public async Task<int> CountActivadosAsync()
    {
        using var connection = new OracleConnection(_connectionString);

        var sql = @"
            SELECT COUNT(*)
              FROM SHM_SEG_USUARIO u
              JOIN SHM_ENTIDAD_MEDICA em ON em.ID_ENTIDAD_MEDICA = u.ID_ENTIDAD_MEDICA" + CondicionesCargaMasiva +
                  " AND u.FECHA_ACTIVACION IS NOT NULL";

        return await connection.ExecuteScalarAsync<int>(sql);
    }

    public async Task MarcarBienvenidaEnviadaAsync(int idUsuario)
    {
        using var connection = new OracleConnection(_connectionString);

        await connection.ExecuteAsync(@"
            UPDATE SHM_SEG_USUARIO
               SET FECHA_ENVIO_BIENVENIDA = SYSDATE
             WHERE ID_USUARIO = :IdUsuario", new { IdUsuario = idUsuario });
    }
}
