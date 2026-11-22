using SHM.AppDomain.DTOs.CargaMasiva;

namespace SHM.AppDomain.Interfaces.Services;

/// <summary>
/// Carga masiva de companias medicas y su usuario (login = RUC) desde un archivo CSV.
///
/// <author>ADG Antonio</author>
/// <created>2026-11-20</created>
/// </summary>
public interface ICargaMasivaCompaniaService
{
    /// <summary>Maximo de filas por archivo.</summary>
    int MaxFilas { get; }

    /// <summary>
    /// Lee el CSV y valida todas las filas. No guarda nada.
    /// </summary>
    Task<CargaMasivaArchivoResultadoDto> LeerYValidarAsync(Stream csv);

    /// <summary>
    /// Valida las filas contra las reglas y la base de datos. No guarda nada.
    /// </summary>
    Task<List<CargaMasivaCompaniaFilaDto>> ValidarAsync(List<CargaMasivaCompaniaFilaDto> filas);

    /// <summary>
    /// Vuelve a validar las filas (no confia en lo que envia el navegador) y crea la compania
    /// y el usuario de las que sean validas. Las demas se devuelven sin tocar.
    /// No envia correos: las credenciales se envian en un paso aparte.
    /// </summary>
    Task<List<CargaMasivaCompaniaFilaDto>> CrearAsync(List<CargaMasivaCompaniaFilaDto> filas, int idCreador);

    /// <summary>
    /// Contenido del CSV de plantilla (cabecera y una fila de ejemplo).
    /// </summary>
    string GenerarPlantillaCsv();
}
