namespace SHM.AppDomain.DTOs.SincronizacionCuentas;

/// <summary>
/// Resultado de sincronizar las cuentas bancarias de una compania con SAP.
/// </summary>
public static class EstadoSincronizacionCuenta
{
    /// <summary>Se registraron cuentas y la compania queda con una sola cuenta activa.</summary>
    public const string Creadas = "CREADAS";
    /// <summary>Se registraron cuentas, pero la compania queda con mas de una cuenta activa (bloquea la solicitud de facturas).</summary>
    public const string VariasActivas = "VARIAS_ACTIVAS";
    /// <summary>SAP respondio y no devolvio cuentas para el acreedor.</summary>
    public const string SapSinCuentas = "SAP_SIN_CUENTAS";
    /// <summary>Las cuentas de SAP no se crearon porque su banco no esta en el catalogo SHM_BANCO.</summary>
    public const string BancoNoCatalogado = "BANCO_NO_CATALOGADO";
    /// <summary>Todas las cuentas son de bancos excluidos (parametro SHM_EXCLUYE_BANCO).</summary>
    public const string BancoExcluido = "BANCO_EXCLUIDO";
    /// <summary>Las cuentas de SAP ya existen en SHM (por ejemplo, inactivas): no se crea nada.</summary>
    public const string YaExisten = "YA_EXISTEN";
    /// <summary>SAP no respondio (sin token, conexion, tiempo agotado, error HTTP).</summary>
    public const string ErrorConexion = "ERROR_CONEXION";
    /// <summary>La compania no tiene codigo de acreedor: no se consulta a SAP.</summary>
    public const string SinAcreedor = "SIN_ACREEDOR";
    /// <summary>No se encontro la compania (o esta inactiva).</summary>
    public const string NoEncontrada = "NO_ENCONTRADA";
    /// <summary>Error inesperado.</summary>
    public const string Error = "ERROR";
}

/// <summary>
/// Compania activa, con codigo de acreedor y sin ninguna cuenta bancaria activa.
/// </summary>
public class CuentaPendienteDto
{
    public int IdEntidadMedica { get; set; }
    public string GuidRegistro { get; set; } = string.Empty;
    public string? Ruc { get; set; }
    public string? RazonSocial { get; set; }
    public string? CodigoAcreedor { get; set; }
    public DateTime FechaCreacion { get; set; }
}

/// <summary>
/// Resultado de sincronizar las cuentas de una compania.
/// </summary>
public class ResultadoCuentasDto
{
    public int IdEntidadMedica { get; set; }
    public string GuidRegistro { get; set; } = string.Empty;
    public string? Ruc { get; set; }
    public string? RazonSocial { get; set; }
    public string Estado { get; set; } = EstadoSincronizacionCuenta.Error;
    public string Detalle { get; set; } = string.Empty;
    public int CuentasCreadas { get; set; }
    /// <summary>Cuentas de SAP omitidas porque el banco no esta en el catalogo.</summary>
    public int CuentasSinBanco { get; set; }
    /// <summary>Cuentas activas que tiene la compania despues de sincronizar.</summary>
    public int CuentasActivas { get; set; }
}

/// <summary>
/// Estado del catalogo de bancos (SHM_BANCO), que se muestra como aviso en la pantalla.
/// </summary>
public class EstadoCatalogoBancosDto
{
    public int CantidadBancos { get; set; }
    public bool Vacio => CantidadBancos == 0;
}
