using SHM.AppDomain.DTOs.CargaMasiva;
using SHM.AppDomain.Entities;

namespace SHM.AppDomain.Interfaces.Repositories;

/// <summary>
/// Acceso a datos de la carga masiva de companias medicas y sus usuarios.
///
/// <author>ADG Antonio</author>
/// <created>2026-11-20</created>
/// </summary>
public interface ICargaMasivaCompaniaRepository
{
    /// <summary>
    /// Companias (activas o no) cuyo RUC este en la lista.
    /// </summary>
    Task<List<CargaMasivaEntidadExistenteDto>> GetEntidadesPorRucAsync(IEnumerable<string> rucs);

    /// <summary>
    /// Companias (activas o no) cuyo codigo de entidad este en la lista.
    /// </summary>
    Task<List<CargaMasivaEntidadExistenteDto>> GetEntidadesPorCodigoAsync(IEnumerable<string> codigos);

    /// <summary>
    /// Logins (de cualquier usuario, activo o no) que ya existen, de la lista indicada.
    /// </summary>
    Task<HashSet<string>> GetLoginsExistentesAsync(IEnumerable<string> logins);

    /// <summary>
    /// Correos ya usados por algun usuario: correo (en minusculas) -> login del usuario.
    /// </summary>
    Task<Dictionary<string, string>> GetEmailsEnUsoAsync(IEnumerable<string> emails);

    /// <summary>
    /// Id del rol por su codigo (por ejemplo COMPANIA_MEDICA). Null si no existe o esta inactivo.
    /// </summary>
    Task<int?> GetIdRolPorCodigoAsync(string codigoRol);

    /// <summary>
    /// Crea la compania, su usuario y sus contactos en una sola transaccion: si falla algo, no queda nada.
    /// El usuario y los contactos se asignan a la compania recien creada.
    /// </summary>
    /// <modified>ADG Antonio - 2026-11-29 - Se crean tambien los contactos</modified>
    Task<(int IdEntidadMedica, int IdUsuario)> CrearCompaniaYUsuarioAsync(
        EntidadMedica entidad, Usuario usuario, IReadOnlyCollection<EntidadContacto> contactos);
}
