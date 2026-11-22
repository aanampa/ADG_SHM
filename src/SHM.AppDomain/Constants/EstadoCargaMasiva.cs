namespace SHM.AppDomain.Constants;

/// <summary>
/// Resultado de cada fila en la carga masiva de companias medicas.
///
/// <author>ADG Antonio</author>
/// <created>2026-11-20</created>
/// </summary>
public static class EstadoCargaMasiva
{
    /// <summary>Valida, lista para crear.</summary>
    public const string Lista = "LISTA";

    /// <summary>Valida, se crea, pero con una advertencia para revisar.</summary>
    public const string Advertencia = "ADVERTENCIA";

    /// <summary>La compania ya existe (o esta repetida en el archivo): se omite sin modificar nada.</summary>
    public const string Existe = "EXISTE";

    /// <summary>Tiene errores: no se crea.</summary>
    public const string Error = "ERROR";

    /// <summary>Creada (compania y usuario).</summary>
    public const string Creada = "CREADA";
}
