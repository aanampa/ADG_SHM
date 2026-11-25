namespace SHM.AppDomain.DTOs.EnvioAcceso;

/// <summary>
/// Estado del acceso de un usuario creado por carga masiva (lo que se muestra en la lista de Enviar accesos).
/// </summary>
public static class EstadoAcceso
{
    /// <summary>Aun no se le ha enviado el correo de bienvenida.</summary>
    public const string Pendiente = "PENDIENTE";
    /// <summary>Se le envio el correo y el enlace sigue vigente.</summary>
    public const string Enviado = "ENVIADO";
    /// <summary>Se le envio el correo, pero el enlace vencio o ya no sirve.</summary>
    public const string Vencido = "VENCIDO";
    /// <summary>No tiene correo registrado: no se puede enviar.</summary>
    public const string SinCorreo = "SIN_CORREO";
}

/// <summary>
/// Resultado de enviar el acceso a un usuario.
/// </summary>
public static class ResultadoEnvioAcceso
{
    public const string Enviado = "ENVIADO";
    public const string SinCorreo = "SIN_CORREO";
    public const string YaActivo = "YA_ACTIVO";
    public const string NoEncontrado = "NO_ENCONTRADO";
    public const string Error = "ERROR";
}

/// <summary>
/// Usuario externo creado por carga masiva que aun no creo su contrasena.
/// </summary>
public class AccesoPendienteDto
{
    public int IdUsuario { get; set; }
    public string GuidUsuario { get; set; } = string.Empty;
    public string Login { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? Nombres { get; set; }
    public string? ApellidoPaterno { get; set; }
    public int IdEntidadMedica { get; set; }
    public string? RazonSocial { get; set; }
    public DateTime FechaCreacion { get; set; }
    public DateTime? FechaEnvioBienvenida { get; set; }
    public DateTime? FechaExpiracionToken { get; set; }
    /// <summary>1 si el usuario tiene un token de recuperacion guardado (se borra al usarse o al vencer el enlace).</summary>
    public int TieneToken { get; set; }

    public string NombreCompleto => $"{Nombres} {ApellidoPaterno}".Trim();

    public string Estado
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Email)) return EstadoAcceso.SinCorreo;
            if (FechaEnvioBienvenida == null) return EstadoAcceso.Pendiente;
            return TieneToken == 1 && FechaExpiracionToken.HasValue && FechaExpiracionToken.Value > DateTime.Now
                ? EstadoAcceso.Enviado
                : EstadoAcceso.Vencido;
        }
    }
}

/// <summary>
/// Resultado de enviar el correo de acceso a un usuario.
/// </summary>
public class ResultadoEnvioAccesoDto
{
    public string GuidUsuario { get; set; } = string.Empty;
    public string? Login { get; set; }
    public string? RazonSocial { get; set; }
    public string? Email { get; set; }
    public string Estado { get; set; } = ResultadoEnvioAcceso.Error;
    public string Detalle { get; set; } = string.Empty;
    public DateTime? FechaVence { get; set; }
}
