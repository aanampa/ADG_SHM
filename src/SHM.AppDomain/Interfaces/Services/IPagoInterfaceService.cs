using SHM.AppDomain.DTOs.PagoInterface;

namespace SHM.AppDomain.Interfaces.Services;

/// <summary>
/// Registro de los pagos informados por HHMM.
///
/// <author>ADG Antonio</author>
/// <created>2026-12-02</created>
/// </summary>
public interface IPagoInterfaceService
{
    /// <summary>
    /// Registra cada pago por separado: un error no detiene a los demas.
    /// </summary>
    Task<InterfacePagoResultDto> RegistrarPagosAsync(IReadOnlyList<InterfacePagoDto?> pagos, int idUsuario);
}
