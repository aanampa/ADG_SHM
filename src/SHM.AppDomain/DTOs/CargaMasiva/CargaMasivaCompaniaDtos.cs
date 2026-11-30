namespace SHM.AppDomain.DTOs.CargaMasiva;

/// <summary>
/// Una fila del archivo de carga masiva: datos de la compania y de su usuario,
/// mas el resultado de la validacion o de la creacion.
///
/// <author>ADG Antonio</author>
/// <created>2026-11-20</created>
/// </summary>
public class CargaMasivaCompaniaFilaDto
{
    /// <summary>Numero de fila en el archivo (la cabecera es la 1).</summary>
    public int Fila { get; set; }

    // Compania
    public string Ruc { get; set; } = string.Empty;
    public string RazonSocial { get; set; } = string.Empty;
    public string CodigoEntidad { get; set; } = string.Empty;
    public string TipoEntidadMedica { get; set; } = string.Empty;
    public string CodigoAcreedor { get; set; } = string.Empty;
    public string CodigoCorrentista { get; set; } = string.Empty;
    public string Direccion { get; set; } = string.Empty;
    public string Telefono { get; set; } = string.Empty;
    public string Celular { get; set; } = string.Empty;

    // Usuario (el login es el RUC)
    public string Email { get; set; } = string.Empty;
    public string Nombres { get; set; } = string.Empty;
    public string ApellidoPaterno { get; set; } = string.Empty;
    public string ApellidoMaterno { get; set; } = string.Empty;
    public string NumeroDocumento { get; set; } = string.Empty;
    public string CelularUsuario { get; set; } = string.Empty;
    public string Cargo { get; set; } = string.Empty;

    // Contactos de la compania (opcionales, columnas C1_* y C2_*)
    public CargaMasivaContactoDto Contacto1 { get; set; } = new();
    public CargaMasivaContactoDto Contacto2 { get; set; } = new();

    /// <summary>Ver <see cref="SHM.AppDomain.Constants.EstadoCargaMasiva"/>.</summary>
    public string Estado { get; set; } = string.Empty;

    /// <summary>Detalle del error, advertencia u omision.</summary>
    public string Mensaje { get; set; } = string.Empty;
}

/// <summary>
/// Contacto de una compania dentro de una fila del archivo. Es opcional;
/// si tiene nombre, el correo es obligatorio.
///
/// <author>ADG Antonio</author>
/// <created>2026-11-29</created>
/// </summary>
public class CargaMasivaContactoDto
{
    public string Nombre { get; set; } = string.Empty;
    public string ApellidoPaterno { get; set; } = string.Empty;
    public string ApellidoMaterno { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Telefono { get; set; } = string.Empty;
    public string Cargo { get; set; } = string.Empty;
}

/// <summary>
/// Resultado de leer y validar un archivo CSV.
/// </summary>
public class CargaMasivaArchivoResultadoDto
{
    /// <summary>Error que impide leer el archivo (formato, columnas, exceso de filas). Null si se pudo leer.</summary>
    public string? ErrorArchivo { get; set; }

    public List<CargaMasivaCompaniaFilaDto> Filas { get; set; } = new();
}

/// <summary>
/// Compania ya registrada, usada para validar contra la base de datos.
/// </summary>
public class CargaMasivaEntidadExistenteDto
{
    public int IdEntidadMedica { get; set; }
    public string? Ruc { get; set; }
    public string? CodigoEntidad { get; set; }
    public string? RazonSocial { get; set; }
    public string? CodigoAcreedor { get; set; }
    public int Activo { get; set; }
}
