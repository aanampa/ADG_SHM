using Microsoft.Extensions.Logging;
using SHM.AppDomain.DTOs.Bitacora;
using SHM.AppDomain.DTOs.SincronizacionCuentas;
using SHM.AppDomain.Entities;
using SHM.AppDomain.Interfaces.Repositories;
using SHM.AppDomain.Interfaces.Services;

namespace SHM.AppApplication.Services;

/// <summary>
/// Sincroniza con SAP las cuentas bancarias de las companias medicas (CTA_ACREEDORSet).
///
/// Reglas:
///  - Omite los bancos del parametro SHM_EXCLUYE_BANCO.
///  - Omite las cuentas que ya existen (por numero de cuenta).
///  - La cuenta de un banco que NO esta en el catalogo SHM_BANCO no se crea: se informa para cargar el banco y reintentar.
///  - Una respuesta "SAP sin cuentas" no es una falla; solo cuentan como falla la falta de token, la conexion, el tiempo agotado y los errores HTTP.
///
/// Lo usan la pantalla "Sincronizar cuentas", el boton "Sincronizar cuentas" de cada compania y la interfaz de producciones.
///
/// <author>ADG Antonio</author>
/// <created>2026-11-22</created>
/// </summary>
public class SincronizacionCuentasService : ISincronizacionCuentasService
{
    private const int MaximoPendientes = 2000;
    private const int PausaEntreConsultasMs = 200;
    private const int ErroresSeguidosParaDetener = 5;

    private readonly ISapApiService _sapApiService;
    private readonly IEntidadMedicaRepository _entidadMedicaRepository;
    private readonly IEntidadCuentaBancariaRepository _cuentaRepository;
    private readonly IBancoRepository _bancoRepository;
    private readonly IParametroService _parametroService;
    private readonly ISincronizacionCuentasRepository _repository;
    private readonly IBitacoraService _bitacoraService;
    private readonly ILogger<SincronizacionCuentasService> _logger;

    public SincronizacionCuentasService(
        ISapApiService sapApiService,
        IEntidadMedicaRepository entidadMedicaRepository,
        IEntidadCuentaBancariaRepository cuentaRepository,
        IBancoRepository bancoRepository,
        IParametroService parametroService,
        ISincronizacionCuentasRepository repository,
        IBitacoraService bitacoraService,
        ILogger<SincronizacionCuentasService> logger)
    {
        _sapApiService = sapApiService;
        _entidadMedicaRepository = entidadMedicaRepository;
        _cuentaRepository = cuentaRepository;
        _bancoRepository = bancoRepository;
        _parametroService = parametroService;
        _repository = repository;
        _bitacoraService = bitacoraService;
        _logger = logger;
    }

    public async Task<EstadoCatalogoBancosDto> GetEstadoCatalogoAsync()
        => new() { CantidadBancos = await _repository.CountBancosActivosAsync() };

    public Task<List<CuentaPendienteDto>> GetPendientesAsync(DateTime? desde, DateTime? hasta, string? texto)
        => _repository.GetPendientesAsync(desde, hasta, texto, MaximoPendientes);

    public async Task<List<ResultadoCuentasDto>> SincronizarTandaAsync(IEnumerable<string> guids, int idUsuario)
    {
        var resultados = new List<ResultadoCuentasDto>();
        var erroresSeguidos = 0;
        var lista = guids.Where(g => !string.IsNullOrWhiteSpace(g)).Distinct().ToList();

        foreach (var guid in lista)
        {
            if (erroresSeguidos >= ErroresSeguidosParaDetener)
            {
                resultados.Add(new ResultadoCuentasDto
                {
                    GuidRegistro = guid,
                    Estado = EstadoSincronizacionCuenta.ErrorConexion,
                    Detalle = $"No se consultó: SAP no respondió en {ErroresSeguidosParaDetener} consultas seguidas. Reintente más tarde"
                });
                continue;
            }

            var entidad = await _entidadMedicaRepository.GetByGuidAsync(guid);
            if (entidad == null || entidad.Activo != 1)
            {
                resultados.Add(new ResultadoCuentasDto
                {
                    GuidRegistro = guid,
                    Estado = EstadoSincronizacionCuenta.NoEncontrada,
                    Detalle = "No se encontró la compañía o está inactiva"
                });
                continue;
            }

            var r = await SincronizarEntidadAsync(entidad, idUsuario);
            resultados.Add(r);

            if (r.Estado == EstadoSincronizacionCuenta.ErrorConexion) erroresSeguidos++;
            else erroresSeguidos = 0;

            if (lista.Count > 1) await Task.Delay(PausaEntreConsultasMs);
        }

        return resultados;
    }

    public async Task<ResultadoCuentasDto> SincronizarEntidadAsync(int idEntidadMedica, int idUsuario)
    {
        var entidad = await _entidadMedicaRepository.GetByIdAsync(idEntidadMedica);
        if (entidad == null)
        {
            return new ResultadoCuentasDto
            {
                IdEntidadMedica = idEntidadMedica,
                Estado = EstadoSincronizacionCuenta.NoEncontrada,
                Detalle = "No se encontró la compañía"
            };
        }

        return await SincronizarEntidadAsync(entidad, idUsuario);
    }

    private async Task<ResultadoCuentasDto> SincronizarEntidadAsync(EntidadMedica entidad, int idUsuario)
    {
        var resultado = new ResultadoCuentasDto
        {
            IdEntidadMedica = entidad.IdEntidadMedica,
            GuidRegistro = entidad.GuidRegistro,
            Ruc = entidad.Ruc,
            RazonSocial = entidad.RazonSocial
        };

        try
        {
            var acreedor = entidad.CodigoAcreedor?.Trim();
            if (string.IsNullOrEmpty(acreedor))
            {
                resultado.Estado = EstadoSincronizacionCuenta.SinAcreedor;
                resultado.Detalle = "La compañía no tiene código de acreedor: no se consulta a SAP";
                return resultado;
            }

            var consulta = await _sapApiService.ConsultarCuentasBancariasAcreedorAsync(acreedor);
            if (consulta.Error)
            {
                resultado.Estado = EstadoSincronizacionCuenta.ErrorConexion;
                resultado.Detalle = $"SAP no respondió ({consulta.Detalle}). Reintente";
                return resultado;
            }

            if (consulta.Cuentas.Count == 0)
            {
                resultado.Estado = EstadoSincronizacionCuenta.SapSinCuentas;
                resultado.Detalle = $"SAP no devolvió cuentas para el acreedor {acreedor}. Revise el código de acreedor";
                return resultado;
            }

            var excluidos = await GetBancosExcluidosAsync();
            var locales = (await _cuentaRepository.GetByEntidadIdAsync(entidad.IdEntidadMedica)).ToList();

            int creadas = 0, existentes = 0, excluidas = 0;
            var sinBanco = new List<string>();

            foreach (var cuentaSap in consulta.Cuentas)
            {
                var codigoBanco = cuentaSap.CodigoBanco?.Trim() ?? string.Empty;

                if (codigoBanco.Length > 0 && excluidos.Contains(codigoBanco))
                {
                    excluidas++;
                    continue;
                }

                if (locales.Any(c => string.Equals(c.CuentaCorriente, cuentaSap.NroCuenta, StringComparison.OrdinalIgnoreCase)))
                {
                    existentes++;
                    continue;
                }

                // El banco debe estar en el catalogo: si no, la cuenta no se crea
                var banco = codigoBanco.Length > 0 ? await _bancoRepository.GetByCodigoAsync(codigoBanco) : null;
                if (banco == null)
                {
                    sinBanco.Add(string.IsNullOrEmpty(codigoBanco)
                        ? "(sin código de banco)"
                        : (string.IsNullOrWhiteSpace(cuentaSap.DescripcionBanco) ? codigoBanco : $"{codigoBanco} {cuentaSap.DescripcionBanco.Trim()}"));
                    continue;
                }

                var nueva = new EntidadCuentaBancaria
                {
                    IdEntidad = entidad.IdEntidadMedica,
                    IdBanco = banco.IdBanco,
                    CuentaCorriente = cuentaSap.NroCuenta,
                    CuentaCci = string.IsNullOrWhiteSpace(cuentaSap.NroCtaInterbancaria) ? null : cuentaSap.NroCtaInterbancaria,
                    Moneda = cuentaSap.Moneda,
                    Activo = 1,
                    IdCreador = idUsuario
                };
                await _cuentaRepository.CreateAsync(nueva);
                locales.Add(nueva);
                creadas++;

                _logger.LogInformation("Cuenta bancaria creada. EntidadMedica: {IdEntidad}, NroCuenta: {NroCuenta}, Banco: {CodigoBanco}",
                    entidad.IdEntidadMedica, cuentaSap.NroCuenta, codigoBanco);
            }

            resultado.CuentasCreadas = creadas;
            resultado.CuentasSinBanco = sinBanco.Count;
            resultado.CuentasActivas = locales.Count(c => c.Activo == 1);

            var bancosFaltantes = sinBanco.Count == 0 ? string.Empty : string.Join(", ", sinBanco.Distinct());

            if (creadas > 0)
            {
                resultado.Estado = resultado.CuentasActivas > 1 ? EstadoSincronizacionCuenta.VariasActivas : EstadoSincronizacionCuenta.Creadas;
                resultado.Detalle = $"{creadas} cuenta(s) registrada(s)";
                if (resultado.Estado == EstadoSincronizacionCuenta.VariasActivas)
                    resultado.Detalle += $". La compañía queda con {resultado.CuentasActivas} cuentas activas: deje solo una activa para poder solicitar facturas";
                if (sinBanco.Count > 0)
                    resultado.Detalle += $". No se crearon {sinBanco.Count} cuenta(s) por banco no catalogado: {bancosFaltantes}";

                await RegistrarBitacoraAsync(entidad.IdEntidadMedica, resultado.Detalle, idUsuario);
            }
            else if (sinBanco.Count > 0)
            {
                resultado.Estado = EstadoSincronizacionCuenta.BancoNoCatalogado;
                resultado.Detalle = $"La cuenta no se creó: el banco no está en el catálogo ({bancosFaltantes}). Cargue el banco y reintente";
            }
            else if (existentes > 0)
            {
                resultado.Estado = EstadoSincronizacionCuenta.YaExisten;
                resultado.Detalle = "Las cuentas de SAP ya existen en SHM (posiblemente inactivas). No se creó nada: revíselas en la compañía";
            }
            else
            {
                resultado.Estado = EstadoSincronizacionCuenta.BancoExcluido;
                resultado.Detalle = "Todas las cuentas son de bancos excluidos (SHM_EXCLUYE_BANCO). Es lo esperado";
            }

            _logger.LogInformation(
                "Sincronizacion de cuentas. EntidadMedica {IdEntidad}, acreedor {Acreedor}: estado {Estado}, creadas {Creadas}, existentes {Existentes}, excluidas {Excluidas}, sin banco {SinBanco}",
                entidad.IdEntidadMedica, acreedor, resultado.Estado, creadas, existentes, excluidas, sinBanco.Count);

            return resultado;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al sincronizar cuentas bancarias. EntidadMedica {IdEntidad}", entidad.IdEntidadMedica);
            resultado.Estado = EstadoSincronizacionCuenta.Error;
            resultado.Detalle = "Error inesperado al sincronizar. Revise el log";
            return resultado;
        }
    }

    private async Task<HashSet<string>> GetBancosExcluidosAsync()
    {
        var parametro = await _parametroService.GetParametroByCodigoAsync("SHM_EXCLUYE_BANCO");
        return parametro?.Valor?
                   .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                   .ToHashSet(StringComparer.OrdinalIgnoreCase)
               ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>La bitacora nunca debe impedir la sincronizacion.</summary>
    private async Task RegistrarBitacoraAsync(int idEntidad, string descripcion, int idUsuario)
    {
        try
        {
            await _bitacoraService.CreateBitacoraAsync(new CreateBitacoraDto
            {
                Entidad = "SHM_ENTIDAD_MEDICA",
                IdEntidad = idEntidad,
                Accion = "SINCRONIZAR_CUENTAS",
                Descripcion = ("Cuentas bancarias desde SAP: " + descripcion).Length > 500
                    ? ("Cuentas bancarias desde SAP: " + descripcion)[..500]
                    : "Cuentas bancarias desde SAP: " + descripcion,
                FechaAccion = DateTime.Now
            }, idUsuario);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudo registrar la bitacora de la sincronizacion de cuentas. EntidadMedica {IdEntidad}", idEntidad);
        }
    }
}
