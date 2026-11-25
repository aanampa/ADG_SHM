using System.Globalization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using SHM.AppDomain.DTOs.Bitacora;
using SHM.AppDomain.DTOs.EnvioAcceso;
using SHM.AppDomain.Interfaces.Repositories;
using SHM.AppDomain.Interfaces.Services;

namespace SHM.AppApplication.Services;

/// <summary>
/// Envia a las companias cargadas masivamente un correo de bienvenida con un enlace para crear su contrasena.
///
/// Reglas:
///  - El enlace es el token de recuperacion de clave del usuario, con vigencia propia (CARGA_MASIVA_ENLACE_DIAS, 7 por defecto).
///    Al reenviar, el token nuevo deja sin efecto al anterior. Al crear la contrasena el token se borra (un solo uso).
///  - Solo recibe el correo el usuario externo (login = RUC) de una compania cargada masivamente que aun no activo su acceso.
///  - Se envia uno por uno con una pausa entre correos (CARGA_MASIVA_PAUSA_MS, 1500 ms por defecto).
///  - Un correo que falla no detiene al resto.
///  - Ambiente distinto de PROD (AppSettings:InstanceName): el correo NO sale a la compania, sino a AppSettings:EmailsDemo,
///    con asunto [PRUEBA]. El envio queda marcado igual.
///
/// <author>ADG Antonio</author>
/// <created>2026-11-22</created>
/// </summary>
public class EnvioAccesoService : IEnvioAccesoService
{
    private const int MaximoPendientes = 2000;
    private const int DiasPorDefecto = 7;
    private const int PausaPorDefectoMs = 1500;

    private readonly IEnvioAccesoRepository _repository;
    private readonly IUsuarioRepository _usuarioRepository;
    private readonly IEmailService _emailService;
    private readonly IParametroService _parametroService;
    private readonly IBitacoraService _bitacoraService;
    private readonly IConfiguration _configuration;
    private readonly ILogger<EnvioAccesoService> _logger;

    public EnvioAccesoService(
        IEnvioAccesoRepository repository,
        IUsuarioRepository usuarioRepository,
        IEmailService emailService,
        IParametroService parametroService,
        IBitacoraService bitacoraService,
        IConfiguration configuration,
        ILogger<EnvioAccesoService> logger)
    {
        _repository = repository;
        _usuarioRepository = usuarioRepository;
        _emailService = emailService;
        _parametroService = parametroService;
        _bitacoraService = bitacoraService;
        _configuration = configuration;
        _logger = logger;
    }

    private string Instancia => (_configuration["AppSettings:InstanceName"] ?? string.Empty).Trim();

    private bool EsProduccion => string.Equals(Instancia, "PROD", StringComparison.OrdinalIgnoreCase);

    public bool EsAmbientePruebas => !EsProduccion;

    /// <summary>Correos demo (AppSettings:EmailsDemo, separados por ; o ,). Solo se aceptan valores con @.</summary>
    private List<string> EmailsDemo => (_configuration["AppSettings:EmailsDemo"] ?? string.Empty)
        .Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Where(e => e.Contains('@'))
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToList();

    public (string Instancia, List<string> CorreosDemo) GetInfoAmbiente()
        => (string.IsNullOrEmpty(Instancia) ? "(sin definir)" : Instancia, EmailsDemo);

    public Task<List<AccesoPendienteDto>> GetPendientesAsync(DateTime? desde, DateTime? hasta, string? texto)
        => _repository.GetPendientesAsync(desde, hasta, texto, MaximoPendientes);

    public Task<int> GetActivadosAsync() => _repository.CountActivadosAsync();

    public async Task<List<ResultadoEnvioAccesoDto>> EnviarTandaAsync(IEnumerable<string> guidsUsuario, int idUsuarioAdministrador)
    {
        var resultados = new List<ResultadoEnvioAccesoDto>();
        var lista = guidsUsuario.Where(g => !string.IsNullOrWhiteSpace(g)).Distinct().ToList();

        var dias = await LeerEnteroAsync("CARGA_MASIVA_ENLACE_DIAS", DiasPorDefecto, 1, 60);
        var pausaMs = await LeerEnteroAsync("CARGA_MASIVA_PAUSA_MS", PausaPorDefectoMs, 0, 30000);

        for (var i = 0; i < lista.Count; i++)
        {
            var r = await EnviarUnoAsync(lista[i], idUsuarioAdministrador, dias);
            resultados.Add(r);

            if (r.Estado == ResultadoEnvioAcceso.Enviado && i < lista.Count - 1 && pausaMs > 0)
                await Task.Delay(pausaMs);
        }

        return resultados;
    }

    private async Task<ResultadoEnvioAccesoDto> EnviarUnoAsync(string guidUsuario, int idAdministrador, int diasVigencia)
    {
        var resultado = new ResultadoEnvioAccesoDto { GuidUsuario = guidUsuario };

        try
        {
            var acceso = await _repository.GetPendienteByGuidAsync(guidUsuario);
            if (acceso == null)
            {
                resultado.Estado = ResultadoEnvioAcceso.NoEncontrado;
                resultado.Detalle = "No se encontró el usuario, o ya creó su contraseña";
                return resultado;
            }

            resultado.Login = acceso.Login;
            resultado.RazonSocial = acceso.RazonSocial;
            resultado.Email = acceso.Email;

            if (string.IsNullOrWhiteSpace(acceso.Email))
            {
                resultado.Estado = ResultadoEnvioAcceso.SinCorreo;
                resultado.Detalle = "El usuario no tiene correo registrado. Corríjalo en Usuarios Externos";
                return resultado;
            }

            // Ambiente de pruebas: el correo no sale a la compania sino a los correos demo
            var destinos = new List<string> { acceso.Email.Trim() };
            string? notaPrueba = null;
            if (!EsProduccion)
            {
                if (EmailsDemo.Count == 0)
                {
                    resultado.Estado = ResultadoEnvioAcceso.Error;
                    resultado.Detalle = $"Ambiente {Instancia}: no hay correos demo válidos en AppSettings:EmailsDemo. No se envió nada";
                    return resultado;
                }

                notaPrueba = $"AMBIENTE DE PRUEBAS ({Instancia}). Este correo no se envió a la compañía. Destinatario real: {acceso.Email.Trim()}.";
                destinos = EmailsDemo;
            }

            // Token nuevo: deja sin efecto al enlace anterior (si lo habia)
            var token = Guid.NewGuid().ToString("N");
            var vence = DateTime.Now.AddDays(diasVigencia);
            if (!await _usuarioRepository.UpdateTokenRecuperacionAsync(acceso.IdUsuario, token, vence))
            {
                resultado.Estado = ResultadoEnvioAcceso.Error;
                resultado.Detalle = "No se pudo generar el enlace";
                return resultado;
            }

            var enviadoATodos = true;
            foreach (var destino in destinos)
            {
                var ok = await _emailService.EnviarEmailBienvenidaAccesoAsync(
                    destino, acceso.NombreCompleto, acceso.RazonSocial ?? string.Empty, acceso.Login,
                    token, diasVigencia, vence, acceso.IdUsuario, acceso.IdEntidadMedica, notaPrueba);
                enviadoATodos &= ok;
            }

            if (!enviadoATodos)
            {
                resultado.Estado = ResultadoEnvioAcceso.Error;
                resultado.Detalle = "No se pudo enviar el correo. Revise el log o el registro de correos y reintente";
                return resultado;
            }

            await _repository.MarcarBienvenidaEnviadaAsync(acceso.IdUsuario);
            await RegistrarBitacoraAsync(acceso.IdEntidadMedica, acceso.Login, idAdministrador);

            resultado.Estado = ResultadoEnvioAcceso.Enviado;
            resultado.FechaVence = vence;
            resultado.Detalle = $"Enviado. El enlace vence el {vence.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}" +
                                (notaPrueba != null ? $" (ambiente de pruebas: enviado a {string.Join(", ", destinos)})" : string.Empty);

            _logger.LogInformation("Acceso enviado. Usuario {IdUsuario} ({Login}), entidad {IdEntidad}, ambiente {Instancia}, destinos {Destinos}",
                acceso.IdUsuario, acceso.Login, acceso.IdEntidadMedica, Instancia, EsProduccion ? "real" : string.Join(", ", destinos));

            return resultado;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al enviar el acceso. Usuario {Guid}", guidUsuario);
            resultado.Estado = ResultadoEnvioAcceso.Error;
            resultado.Detalle = "Error inesperado al enviar. Revise el log";
            return resultado;
        }
    }

    private async Task<int> LeerEnteroAsync(string codigo, int porDefecto, int minimo, int maximo)
    {
        try
        {
            var p = await _parametroService.GetParametroByCodigoAsync(codigo);
            if (p?.Valor != null && int.TryParse(p.Valor.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v))
                return Math.Clamp(v, minimo, maximo);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "No se pudo leer el parametro {Codigo}; se usa {Defecto}", codigo, porDefecto);
        }
        return porDefecto;
    }

    /// <summary>La bitacora nunca debe impedir el envio.</summary>
    private async Task RegistrarBitacoraAsync(int idEntidad, string login, int idAdministrador)
    {
        try
        {
            await _bitacoraService.CreateBitacoraAsync(new CreateBitacoraDto
            {
                Entidad = "SHM_ENTIDAD_MEDICA",
                IdEntidad = idEntidad,
                Accion = "ENVIO_ACCESO",
                Descripcion = $"Se envió el correo con el enlace para crear la contraseña del usuario {login}",
                FechaAccion = DateTime.Now
            }, idAdministrador);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudo registrar la bitacora del envio de acceso. Entidad {IdEntidad}", idEntidad);
        }
    }
}
