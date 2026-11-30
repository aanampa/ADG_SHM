using Dapper;
using Oracle.ManagedDataAccess.Client;
using SHM.AppDomain.DTOs.CargaMasiva;
using SHM.AppDomain.Entities;
using SHM.AppDomain.Interfaces.Repositories;
using SHM.AppInfrastructure.Configurations;

namespace SHM.AppInfrastructure.Repositories;

/// <summary>
/// Repositorio de la carga masiva de companias medicas y sus usuarios.
/// Crea la compania y el usuario con una sola conexion y una sola transaccion
/// (sin transacciones distribuidas).
///
/// <author>ADG Antonio</author>
/// <created>2026-11-20</created>
/// </summary>
public class CargaMasivaCompaniaRepository : ICargaMasivaCompaniaRepository
{
    private const int TamanoLote = 500; // Oracle admite hasta 1000 elementos por IN

    private readonly string _connectionString;

    public CargaMasivaCompaniaRepository(DatabaseConfig databaseConfig)
    {
        _connectionString = databaseConfig.GetOraConnectionString();

        if (string.IsNullOrEmpty(_connectionString))
            throw new InvalidOperationException("La cadena de conexión de Oracle no está configurada.");
    }

    public async Task<List<CargaMasivaEntidadExistenteDto>> GetEntidadesPorRucAsync(IEnumerable<string> rucs)
    {
        var lista = rucs.Where(r => !string.IsNullOrWhiteSpace(r)).Distinct().ToList();
        var resultado = new List<CargaMasivaEntidadExistenteDto>();
        if (lista.Count == 0) return resultado;

        using var connection = new OracleConnection(_connectionString);
        foreach (var lote in lista.Chunk(TamanoLote))
        {
            var sql = @"
                SELECT ID_ENTIDAD_MEDICA AS IdEntidadMedica, RUC AS Ruc, CODIGO_ENTIDAD AS CodigoEntidad,
                       RAZON_SOCIAL AS RazonSocial, CODIGO_ACREEDOR AS CodigoAcreedor, ACTIVO AS Activo
                  FROM SHM_ENTIDAD_MEDICA
                 WHERE RUC IN :Rucs";
            resultado.AddRange(await connection.QueryAsync<CargaMasivaEntidadExistenteDto>(sql, new { Rucs = lote.ToList() }));
        }
        return resultado;
    }

    public async Task<List<CargaMasivaEntidadExistenteDto>> GetEntidadesPorCodigoAsync(IEnumerable<string> codigos)
    {
        var lista = codigos.Where(c => !string.IsNullOrWhiteSpace(c)).Distinct().ToList();
        var resultado = new List<CargaMasivaEntidadExistenteDto>();
        if (lista.Count == 0) return resultado;

        using var connection = new OracleConnection(_connectionString);
        foreach (var lote in lista.Chunk(TamanoLote))
        {
            var sql = @"
                SELECT ID_ENTIDAD_MEDICA AS IdEntidadMedica, RUC AS Ruc, CODIGO_ENTIDAD AS CodigoEntidad,
                       RAZON_SOCIAL AS RazonSocial, CODIGO_ACREEDOR AS CodigoAcreedor, ACTIVO AS Activo
                  FROM SHM_ENTIDAD_MEDICA
                 WHERE CODIGO_ENTIDAD IN :Codigos";
            resultado.AddRange(await connection.QueryAsync<CargaMasivaEntidadExistenteDto>(sql, new { Codigos = lote.ToList() }));
        }
        return resultado;
    }

    public async Task<HashSet<string>> GetLoginsExistentesAsync(IEnumerable<string> logins)
    {
        var lista = logins.Where(l => !string.IsNullOrWhiteSpace(l)).Distinct().ToList();
        var resultado = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (lista.Count == 0) return resultado;

        using var connection = new OracleConnection(_connectionString);
        foreach (var lote in lista.Chunk(TamanoLote))
        {
            var sql = "SELECT LOGIN FROM SHM_SEG_USUARIO WHERE LOGIN IN :Logins";
            foreach (var login in await connection.QueryAsync<string>(sql, new { Logins = lote.ToList() }))
                resultado.Add(login);
        }
        return resultado;
    }

    public async Task<Dictionary<string, string>> GetEmailsEnUsoAsync(IEnumerable<string> emails)
    {
        var lista = emails.Where(e => !string.IsNullOrWhiteSpace(e)).Select(e => e.ToLowerInvariant()).Distinct().ToList();
        var resultado = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (lista.Count == 0) return resultado;

        using var connection = new OracleConnection(_connectionString);
        foreach (var lote in lista.Chunk(TamanoLote))
        {
            var sql = "SELECT LOWER(EMAIL) AS Email, LOGIN AS Login FROM SHM_SEG_USUARIO WHERE LOWER(EMAIL) IN :Emails";
            foreach (var fila in await connection.QueryAsync<(string Email, string Login)>(sql, new { Emails = lote.ToList() }))
                resultado.TryAdd(fila.Email, fila.Login);
        }
        return resultado;
    }

    public async Task<int?> GetIdRolPorCodigoAsync(string codigoRol)
    {
        using var connection = new OracleConnection(_connectionString);
        var sql = "SELECT ID_ROL FROM SHM_SEG_ROL WHERE CODIGO = :Codigo AND ACTIVO = 1";
        return await connection.QueryFirstOrDefaultAsync<int?>(sql, new { Codigo = codigoRol });
    }

    public async Task<(int IdEntidadMedica, int IdUsuario)> CrearCompaniaYUsuarioAsync(
        EntidadMedica entidad, Usuario usuario, IReadOnlyCollection<EntidadContacto> contactos)
    {
        using var connection = new OracleConnection(_connectionString);
        await connection.OpenAsync();
        using var transaction = connection.BeginTransaction();

        try
        {
            var sqlEntidad = @"
                INSERT INTO SHM_ENTIDAD_MEDICA (
                    ID_ENTIDAD_MEDICA, CODIGO_ENTIDAD, RAZON_SOCIAL, RUC, TIPO_ENTIDAD_MEDICA,
                    TELEFONO, CELULAR, CODIGO_ACREEDOR, CODIGO_CORRENTISTA, DIRECCION,
                    GUID_REGISTRO, ACTIVO, ID_CREADOR, FECHA_CREACION
                ) VALUES (
                    SHM_ENTIDAD_MEDICA_SEQ.NEXTVAL, :CodigoEntidad, :RazonSocial, :Ruc, :TipoEntidadMedica,
                    :Telefono, :Celular, :CodigoAcreedor, :CodigoCorrentista, :Direccion,
                    SYS_GUID(), 1, :IdCreador, SYSDATE
                )
                RETURNING ID_ENTIDAD_MEDICA INTO :IdEntidadMedica";

            var pEntidad = new DynamicParameters();
            pEntidad.Add("CodigoEntidad", entidad.CodigoEntidad);
            pEntidad.Add("RazonSocial", entidad.RazonSocial);
            pEntidad.Add("Ruc", entidad.Ruc);
            pEntidad.Add("TipoEntidadMedica", entidad.TipoEntidadMedica);
            pEntidad.Add("Telefono", entidad.Telefono);
            pEntidad.Add("Celular", entidad.Celular);
            pEntidad.Add("CodigoAcreedor", entidad.CodigoAcreedor);
            pEntidad.Add("CodigoCorrentista", entidad.CodigoCorrentista);
            pEntidad.Add("Direccion", entidad.Direccion);
            pEntidad.Add("IdCreador", entidad.IdCreador);
            pEntidad.Add("IdEntidadMedica", dbType: System.Data.DbType.Int32, direction: System.Data.ParameterDirection.Output);
            await connection.ExecuteAsync(sqlEntidad, pEntidad, transaction);
            var idEntidad = pEntidad.Get<int>("IdEntidadMedica");

            var sqlUsuario = @"
                INSERT INTO SHM_SEG_USUARIO (
                    ID_USUARIO, TIPO_USUARIO, LOGIN, PASSWORD, EMAIL, NUMERO_DOCUMENTO, NOMBRES,
                    APELLIDO_PATERNO, APELLIDO_MATERNO, CELULAR, TELEFONO, CARGO, ID_ENTIDAD_MEDICA,
                    ID_ROL, FLAG_PASSWORD_TEMPORAL, GUID_REGISTRO, ACTIVO, ID_CREADOR, FECHA_CREACION
                ) VALUES (
                    SHM_SEG_USUARIO_SEQ.NEXTVAL, :TipoUsuario, :Login, :Password, :Email, :NumeroDocumento, :Nombres,
                    :ApellidoPaterno, :ApellidoMaterno, :Celular, :Telefono, :Cargo, :IdEntidadMedica,
                    :IdRol, :FlagPasswordTemporal, SYS_GUID(), 1, :IdCreador, SYSDATE
                )
                RETURNING ID_USUARIO INTO :IdUsuario";

            var pUsuario = new DynamicParameters();
            pUsuario.Add("TipoUsuario", usuario.TipoUsuario);
            pUsuario.Add("Login", usuario.Login);
            pUsuario.Add("Password", usuario.Password);
            pUsuario.Add("Email", usuario.Email);
            pUsuario.Add("NumeroDocumento", usuario.NumeroDocumento);
            pUsuario.Add("Nombres", usuario.Nombres);
            pUsuario.Add("ApellidoPaterno", usuario.ApellidoPaterno);
            pUsuario.Add("ApellidoMaterno", usuario.ApellidoMaterno);
            pUsuario.Add("Celular", usuario.Celular);
            pUsuario.Add("Telefono", usuario.Telefono);
            pUsuario.Add("Cargo", usuario.Cargo);
            pUsuario.Add("IdEntidadMedica", idEntidad);
            pUsuario.Add("IdRol", usuario.IdRol);
            pUsuario.Add("FlagPasswordTemporal", usuario.FlagPasswordTemporal);
            pUsuario.Add("IdCreador", usuario.IdCreador);
            pUsuario.Add("IdUsuario", dbType: System.Data.DbType.Int32, direction: System.Data.ParameterDirection.Output);
            await connection.ExecuteAsync(sqlUsuario, pUsuario, transaction);
            var idUsuario = pUsuario.Get<int>("IdUsuario");

            var sqlContacto = @"
                INSERT INTO SHM_ENTIDAD_CONTACTO (
                    ID_ENTIDAD_CONTACTO, ID_ENTIDAD_MEDICA, APELLIDO_PATERNO, APELLIDO_MATERNO, NOMBRES,
                    CELULAR, EMAIL, CARGO, GUID_REGISTRO, ACTIVO, ID_CREADOR, FECHA_CREACION
                ) VALUES (
                    SHM_ENTIDAD_CONTACTO_SEQ.NEXTVAL, :IdEntidadMedica, :ApellidoPaterno, :ApellidoMaterno, :Nombres,
                    :Celular, :Email, :Cargo, SYS_GUID(), 1, :IdCreador, SYSDATE
                )";

            foreach (var contacto in contactos)
            {
                var pContacto = new DynamicParameters();
                pContacto.Add("IdEntidadMedica", idEntidad);
                pContacto.Add("ApellidoPaterno", contacto.ApellidoPaterno);
                pContacto.Add("ApellidoMaterno", contacto.ApellidoMaterno);
                pContacto.Add("Nombres", contacto.Nombres);
                pContacto.Add("Celular", contacto.Celular);
                pContacto.Add("Email", contacto.Email);
                pContacto.Add("Cargo", contacto.Cargo);
                pContacto.Add("IdCreador", contacto.IdCreador);
                await connection.ExecuteAsync(sqlContacto, pContacto, transaction);
            }

            transaction.Commit();
            return (idEntidad, idUsuario);
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }
}
