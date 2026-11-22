namespace SHM.AppDomain.Constants;

/// <summary>
/// Ambiente en el que corre el portal (AppSettings:InstanceName).
/// Solo los ambientes de pruebas (DEV, TEST, QA) permiten ingresar sin clave ni captcha.
/// Cualquier otro valor (PROD, vacio, un error de escritura) se trata como produccion: valida clave y captcha.
///
/// <author>ADG Antonio</author>
/// <created>2026-11-21</created>
/// </summary>
public static class AmbienteInstancia
{
    public static bool EsPruebas(string? instancia)
    {
        var i = instancia?.Trim();
        return string.Equals(i, "DEV", StringComparison.OrdinalIgnoreCase)
            || string.Equals(i, "TEST", StringComparison.OrdinalIgnoreCase)
            || string.Equals(i, "QA", StringComparison.OrdinalIgnoreCase);
    }
}
