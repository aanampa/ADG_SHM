using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using SHM.AppDomain.Constants;
using SHM.AppDomain.DTOs.Bitacora;
using SHM.AppDomain.DTOs.CargaMasiva;
using SHM.AppDomain.Entities;
using SHM.AppDomain.Interfaces.Repositories;
using SHM.AppDomain.Interfaces.Services;

namespace SHM.AppApplication.Services;

/// <summary>
/// Carga masiva de companias medicas y su usuario desde un archivo CSV.
/// Una fila = una compania + un usuario externo (login = RUC, rol COMPANIA_MEDICA)
/// y hasta 2 contactos opcionales (columnas C1_* y C2_*).
/// La compania que ya existe se omite sin modificar nada. No se envian correos:
/// las credenciales se envian en un paso aparte.
///
/// <author>ADG Antonio</author>
/// <created>2026-11-20</created>
/// <modified>ADG Antonio - 2026-11-29 - Carga de 2 contactos por compania</modified>
/// </summary>
public class CargaMasivaCompaniaService : ICargaMasivaCompaniaService
{
    private const string CodigoRol = "COMPANIA_MEDICA";
    private const int LongitudClaveInicial = 16;

    private static readonly Regex RucRegex = new(@"^\d{11}$", RegexOptions.Compiled);
    private static readonly Regex EmailRegex = new(@"^[^\s@]+@[^\s@]+\.[^\s@]+$", RegexOptions.Compiled);

    // Columnas del CSV (nombre normalizado en mayusculas)
    private static readonly string[] ColumnasObligatorias =
    {
        "RUC", "RAZON_SOCIAL", "CODIGO_ENTIDAD", "TIPO_ENTIDAD_MEDICA", "CODIGO_ACREEDOR",
        "EMAIL", "NOMBRES", "APELLIDO_PATERNO"
    };

    private static readonly string[] ColumnasPlantilla =
    {
        "RUC", "RAZON_SOCIAL", "CODIGO_ENTIDAD", "TIPO_ENTIDAD_MEDICA", "CODIGO_ACREEDOR", "CODIGO_CORRENTISTA",
        "DIRECCION", "TELEFONO", "CELULAR", "EMAIL", "NOMBRES", "APELLIDO_PATERNO", "APELLIDO_MATERNO",
        "NUMERO_DOCUMENTO", "CELULAR_USUARIO", "CARGO",
        "C1_NOMBRE", "C1_APELLIDO_PATERNO", "C1_APELLIDO_MATERNO", "C1_EMAIL", "C1_TELEFONO", "C1_CARGO",
        "C2_NOMBRE", "C2_APELLIDO_PATERNO", "C2_APELLIDO_MATERNO", "C2_EMAIL", "C2_TELEFONO", "C2_CARGO"
    };

    private readonly ICargaMasivaCompaniaRepository _repository;
    private readonly ITablaDetalleService _tablaDetalleService;
    private readonly IBitacoraService _bitacoraService;
    private readonly ILogger<CargaMasivaCompaniaService> _logger;

    public CargaMasivaCompaniaService(
        ICargaMasivaCompaniaRepository repository,
        ITablaDetalleService tablaDetalleService,
        IBitacoraService bitacoraService,
        ILogger<CargaMasivaCompaniaService> logger)
    {
        _repository = repository;
        _tablaDetalleService = tablaDetalleService;
        _bitacoraService = bitacoraService;
        _logger = logger;
    }

    public int MaxFilas => 1000;

    // ───────────────────────── Lectura del CSV ─────────────────────────

    public async Task<CargaMasivaArchivoResultadoDto> LeerYValidarAsync(Stream csv)
    {
        var resultado = new CargaMasivaArchivoResultadoDto();

        string texto;
        using (var ms = new MemoryStream())
        {
            await csv.CopyToAsync(ms);
            texto = DecodificarTexto(ms.ToArray());
        }

        var registros = LeerRegistros(texto);
        if (registros.Count == 0)
        {
            resultado.ErrorArchivo = "El archivo está vacío.";
            return resultado;
        }

        // Cabecera: nombre de columna -> posicion
        var indices = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < registros[0].Count; i++)
        {
            var nombre = registros[0][i].Trim().TrimStart('﻿').ToUpperInvariant();
            if (nombre.Length > 0 && !indices.ContainsKey(nombre))
                indices[nombre] = i;
        }

        var faltantes = ColumnasObligatorias.Where(c => !indices.ContainsKey(c)).ToList();
        if (faltantes.Count > 0)
        {
            resultado.ErrorArchivo = "Faltan columnas obligatorias en la cabecera: " + string.Join(", ", faltantes) +
                                     ". Descargue la plantilla para ver el formato.";
            return resultado;
        }

        string Valor(List<string> reg, string columna) =>
            indices.TryGetValue(columna, out var pos) && pos < reg.Count ? reg[pos] : string.Empty;

        CargaMasivaContactoDto LeerContacto(List<string> reg, string prefijo) => new()
        {
            Nombre = Valor(reg, prefijo + "NOMBRE"),
            ApellidoPaterno = Valor(reg, prefijo + "APELLIDO_PATERNO"),
            ApellidoMaterno = Valor(reg, prefijo + "APELLIDO_MATERNO"),
            Email = Valor(reg, prefijo + "EMAIL"),
            Telefono = Valor(reg, prefijo + "TELEFONO"),
            Cargo = Valor(reg, prefijo + "CARGO")
        };

        for (var r = 1; r < registros.Count; r++)
        {
            var reg = registros[r];
            if (reg.All(c => string.IsNullOrWhiteSpace(c))) continue; // fila vacia

            resultado.Filas.Add(new CargaMasivaCompaniaFilaDto
            {
                Fila = r + 1,
                Ruc = Valor(reg, "RUC"),
                RazonSocial = Valor(reg, "RAZON_SOCIAL"),
                CodigoEntidad = Valor(reg, "CODIGO_ENTIDAD"),
                TipoEntidadMedica = Valor(reg, "TIPO_ENTIDAD_MEDICA"),
                CodigoAcreedor = Valor(reg, "CODIGO_ACREEDOR"),
                CodigoCorrentista = Valor(reg, "CODIGO_CORRENTISTA"),
                Direccion = Valor(reg, "DIRECCION"),
                Telefono = Valor(reg, "TELEFONO"),
                Celular = Valor(reg, "CELULAR"),
                Email = Valor(reg, "EMAIL"),
                Nombres = Valor(reg, "NOMBRES"),
                ApellidoPaterno = Valor(reg, "APELLIDO_PATERNO"),
                ApellidoMaterno = Valor(reg, "APELLIDO_MATERNO"),
                NumeroDocumento = Valor(reg, "NUMERO_DOCUMENTO"),
                CelularUsuario = Valor(reg, "CELULAR_USUARIO"),
                Cargo = Valor(reg, "CARGO"),
                Contacto1 = LeerContacto(reg, "C1_"),
                Contacto2 = LeerContacto(reg, "C2_")
            });
        }

        if (resultado.Filas.Count == 0)
        {
            resultado.ErrorArchivo = "El archivo no tiene filas de datos debajo de la cabecera.";
            return resultado;
        }

        if (resultado.Filas.Count > MaxFilas)
        {
            resultado.ErrorArchivo = $"El archivo tiene {resultado.Filas.Count} filas. El máximo por archivo es {MaxFilas}.";
            resultado.Filas.Clear();
            return resultado;
        }

        resultado.Filas = await ValidarAsync(resultado.Filas);
        return resultado;
    }

    /// <summary>
    /// UTF-8 (con o sin BOM); si el archivo no es UTF-8 valido se asume ANSI (Excel suele guardar asi).
    /// </summary>
    private static string DecodificarTexto(byte[] bytes)
    {
        try
        {
            var utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
            return utf8.GetString(bytes).TrimStart('﻿');
        }
        catch (DecoderFallbackException)
        {
            return Encoding.Latin1.GetString(bytes);
        }
    }

    /// <summary>
    /// Lee los registros del CSV. Detecta el separador (; o ,) y respeta comillas.
    /// </summary>
    private static List<List<string>> LeerRegistros(string texto)
    {
        var registros = new List<List<string>>();
        if (string.IsNullOrWhiteSpace(texto)) return registros;

        // Separador: el que mas aparece (fuera de comillas) en la primera linea
        var primeraLinea = texto.Split('\n')[0];
        char delimitador = primeraLinea.Count(c => c == ';') >= primeraLinea.Count(c => c == ',') ? ';' : ',';

        var actual = new List<string>();
        var campo = new StringBuilder();
        var entreComillas = false;

        for (var i = 0; i < texto.Length; i++)
        {
            var c = texto[i];

            if (entreComillas)
            {
                if (c == '"')
                {
                    if (i + 1 < texto.Length && texto[i + 1] == '"') { campo.Append('"'); i++; }
                    else entreComillas = false;
                }
                else campo.Append(c);
                continue;
            }

            if (c == '"') entreComillas = true;
            else if (c == delimitador) { actual.Add(campo.ToString()); campo.Clear(); }
            else if (c == '\r') { /* se ignora, el salto lo marca \n */ }
            else if (c == '\n')
            {
                actual.Add(campo.ToString()); campo.Clear();
                registros.Add(actual); actual = new List<string>();
            }
            else campo.Append(c);
        }

        if (campo.Length > 0 || actual.Count > 0)
        {
            actual.Add(campo.ToString());
            registros.Add(actual);
        }

        return registros;
    }

    public string GenerarPlantillaCsv()
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(";", ColumnasPlantilla));
        sb.AppendLine(string.Join(";", new[]
        {
            "20100012345", "CLINICA EJEMPLO S.A.C.", "C0101", "1", "3000001201", "",
            "AV. EJEMPLO 123", "014445555", "987654321", "admin@ejemplo.pe", "JUAN", "PEREZ", "LOPEZ",
            "12345678", "987654321", "ADMINISTRADOR",
            "MARIA", "TORRES", "RUIZ", "mtorres@ejemplo.pe", "987654321", "CONTADORA",
            "", "", "", "", "", ""
        }));
        return sb.ToString();
    }

    // ───────────────────────── Validacion ─────────────────────────

    public async Task<List<CargaMasivaCompaniaFilaDto>> ValidarAsync(List<CargaMasivaCompaniaFilaDto> filas)
    {
        foreach (var f in filas) Normalizar(f);

        var tipos = (await _tablaDetalleService.ListarTipoEntidadMedicaAsync())
            .Select(t => t.Codigo ?? string.Empty)
            .Where(c => c.Length > 0)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var rucsValidos = filas.Where(f => RucRegex.IsMatch(f.Ruc)).Select(f => f.Ruc).Distinct().ToList();

        var entidadesPorRuc = (await _repository.GetEntidadesPorRucAsync(rucsValidos))
            .GroupBy(e => e.Ruc ?? string.Empty)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(e => e.Activo).First());

        var entidadesPorCodigo = (await _repository.GetEntidadesPorCodigoAsync(filas.Select(f => f.CodigoEntidad)))
            .GroupBy(e => e.CodigoEntidad ?? string.Empty, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var loginsExistentes = await _repository.GetLoginsExistentesAsync(rucsValidos);
        var emailsEnUso = await _repository.GetEmailsEnUsoAsync(
            filas.Where(f => EmailRegex.IsMatch(f.Email)).Select(f => f.Email));
        var idRol = await _repository.GetIdRolPorCodigoAsync(CodigoRol);

        var rucVisto = new Dictionary<string, CargaMasivaCompaniaFilaDto>();
        var codigoVisto = new Dictionary<string, CargaMasivaCompaniaFilaDto>(StringComparer.OrdinalIgnoreCase);

        foreach (var fila in filas)
        {
            fila.Estado = string.Empty;
            fila.Mensaje = string.Empty;

            // 1. Reglas de formato y obligatorios
            var errores = ValidarCampos(fila, tipos);
            if (errores.Count > 0)
            {
                Marcar(fila, EstadoCargaMasiva.Error, string.Join("; ", errores));
                continue;
            }

            // 2. Repetida dentro del mismo archivo
            if (rucVisto.TryGetValue(fila.Ruc, out var primera))
            {
                var dif = Diferencias(primera.RazonSocial, primera.CodigoEntidad, primera.CodigoAcreedor,
                                      fila.RazonSocial, fila.CodigoEntidad, fila.CodigoAcreedor);
                if (dif.Count == 0)
                    Marcar(fila, EstadoCargaMasiva.Existe, $"Repetida en el archivo (fila {primera.Fila}): se omite");
                else
                    Marcar(fila, EstadoCargaMasiva.Error,
                        $"RUC repetido en el archivo (fila {primera.Fila}) con datos distintos: {string.Join(", ", dif)}");
                continue;
            }

            // 3. Codigo de entidad usado por otro RUC dentro del archivo
            if (codigoVisto.TryGetValue(fila.CodigoEntidad, out var otra) && otra.Ruc != fila.Ruc)
            {
                Marcar(fila, EstadoCargaMasiva.Error,
                    $"El código de entidad {fila.CodigoEntidad} ya lo usa el RUC {otra.Ruc} en la fila {otra.Fila}");
                continue;
            }

            // 4. Contra la base de datos
            if (entidadesPorRuc.TryGetValue(fila.Ruc, out var existente))
            {
                if (existente.Activo != 1)
                {
                    Marcar(fila, EstadoCargaMasiva.Error,
                        $"La compañía ya existe pero está inactiva (código {existente.CodigoEntidad}). Actívela desde Entidad Médica");
                    continue;
                }

                var mensaje = $"Ya existe (código {existente.CodigoEntidad}). No se modifica ni se crea otro usuario";
                var dif = Diferencias(existente.RazonSocial, existente.CodigoEntidad, existente.CodigoAcreedor,
                                      fila.RazonSocial, fila.CodigoEntidad, fila.CodigoAcreedor);
                if (dif.Count > 0)
                    mensaje += ". Advertencia: el archivo trae datos distintos a los guardados: " + string.Join(", ", dif);
                if (!loginsExistentes.Contains(fila.Ruc))
                    mensaje += ". Nota: no tiene un usuario con login igual al RUC";

                Marcar(fila, EstadoCargaMasiva.Existe, mensaje);
                rucVisto[fila.Ruc] = fila;
                codigoVisto.TryAdd(fila.CodigoEntidad, fila);
                continue;
            }

            if (entidadesPorCodigo.TryGetValue(fila.CodigoEntidad, out var delCodigo))
            {
                Marcar(fila, EstadoCargaMasiva.Error,
                    $"El código de entidad {fila.CodigoEntidad} ya pertenece a otra compañía (RUC {delCodigo.Ruc})");
                continue;
            }

            if (loginsExistentes.Contains(fila.Ruc))
            {
                Marcar(fila, EstadoCargaMasiva.Error, "Ya existe un usuario cuyo login es igual al RUC");
                continue;
            }

            if (idRol == null)
            {
                Marcar(fila, EstadoCargaMasiva.Error, $"No existe el rol {CodigoRol} activo");
                continue;
            }

            if (emailsEnUso.TryGetValue(fila.Email, out var loginUsa))
                Marcar(fila, EstadoCargaMasiva.Advertencia,
                    $"Se crea. Advertencia: el correo ya lo usa otro usuario (login {loginUsa})");
            else
                Marcar(fila, EstadoCargaMasiva.Lista, "Lista para crear");

            rucVisto[fila.Ruc] = fila;
            codigoVisto.TryAdd(fila.CodigoEntidad, fila);
        }

        return filas;
    }

    private static void Marcar(CargaMasivaCompaniaFilaDto fila, string estado, string mensaje)
    {
        fila.Estado = estado;
        fila.Mensaje = mensaje;
    }

    private static void Normalizar(CargaMasivaCompaniaFilaDto f)
    {
        f.Ruc = (f.Ruc ?? string.Empty).Trim();
        f.RazonSocial = (f.RazonSocial ?? string.Empty).Trim();
        f.CodigoEntidad = (f.CodigoEntidad ?? string.Empty).Trim();
        f.TipoEntidadMedica = (f.TipoEntidadMedica ?? string.Empty).Trim();
        f.CodigoAcreedor = (f.CodigoAcreedor ?? string.Empty).Trim();
        f.CodigoCorrentista = (f.CodigoCorrentista ?? string.Empty).Trim();
        f.Direccion = (f.Direccion ?? string.Empty).Trim();
        f.Telefono = (f.Telefono ?? string.Empty).Trim();
        f.Celular = (f.Celular ?? string.Empty).Trim();
        f.Email = (f.Email ?? string.Empty).Trim();
        f.Nombres = (f.Nombres ?? string.Empty).Trim();
        f.ApellidoPaterno = (f.ApellidoPaterno ?? string.Empty).Trim();
        f.ApellidoMaterno = (f.ApellidoMaterno ?? string.Empty).Trim();
        f.NumeroDocumento = (f.NumeroDocumento ?? string.Empty).Trim();
        f.CelularUsuario = (f.CelularUsuario ?? string.Empty).Trim();
        f.Cargo = (f.Cargo ?? string.Empty).Trim();
        f.Contacto1 = Normalizar(f.Contacto1);
        f.Contacto2 = Normalizar(f.Contacto2);
    }

    private static CargaMasivaContactoDto Normalizar(CargaMasivaContactoDto? c)
    {
        c ??= new CargaMasivaContactoDto();
        c.Nombre = (c.Nombre ?? string.Empty).Trim();
        c.ApellidoPaterno = (c.ApellidoPaterno ?? string.Empty).Trim();
        c.ApellidoMaterno = (c.ApellidoMaterno ?? string.Empty).Trim();
        c.Email = (c.Email ?? string.Empty).Trim();
        c.Telefono = (c.Telefono ?? string.Empty).Trim();
        c.Cargo = (c.Cargo ?? string.Empty).Trim();
        return c;
    }

    /// <summary>
    /// El contacto es opcional. Si tiene nombre, el correo es obligatorio. Si trae otros datos
    /// sin nombre se informa como error para que no se pierdan sin aviso.
    /// </summary>
    private static void ValidarContacto(List<string> errores, CargaMasivaContactoDto c, int numero)
    {
        var valores = new[] { c.Nombre, c.ApellidoPaterno, c.ApellidoMaterno, c.Email, c.Telefono, c.Cargo };
        if (valores.All(v => v.Length == 0)) return;

        var propios = new List<string>();

        if (c.Nombre.Length == 0) propios.Add("tiene datos pero falta el nombre");
        else
        {
            Opcional(propios, c.Nombre, "el nombre", 200);
            if (c.Email.Length == 0) propios.Add("falta el correo");
        }

        if (c.Email.Length > 100) propios.Add("el correo excede 100 caracteres");
        else if (c.Email.Length > 0 && !EmailRegex.IsMatch(c.Email)) propios.Add("correo con formato inválido");

        Opcional(propios, c.ApellidoPaterno, "el apellido paterno", 100);
        Opcional(propios, c.ApellidoMaterno, "el apellido materno", 100);
        Opcional(propios, c.Telefono, "el teléfono", 10);
        Opcional(propios, c.Cargo, "el cargo", 120);

        errores.AddRange(propios.Select(p => $"Contacto {numero}: {p}"));
    }

    private static List<EntidadContacto> ConstruirContactos(CargaMasivaCompaniaFilaDto fila, int idCreador) =>
        new[] { fila.Contacto1, fila.Contacto2 }
            .Where(c => c.Nombre.Length > 0)
            .Select(c => new EntidadContacto
            {
                Nombres = c.Nombre,
                ApellidoPaterno = NullSiVacio(c.ApellidoPaterno),
                ApellidoMaterno = NullSiVacio(c.ApellidoMaterno),
                Email = c.Email,
                Celular = NullSiVacio(c.Telefono),
                Cargo = NullSiVacio(c.Cargo),
                IdCreador = idCreador,
                Activo = 1
            })
            .ToList();

    private static List<string> ValidarCampos(CargaMasivaCompaniaFilaDto f, HashSet<string> tipos)
    {
        var e = new List<string>();

        if (f.Ruc.Length == 0) e.Add("Falta el RUC");
        else if (!RucRegex.IsMatch(f.Ruc))
            e.Add("RUC inválido: debe tener 11 dígitos (si Excel lo muestra en notación científica, dé formato de texto a la columna)");

        Requerido(e, f.RazonSocial, "la razón social", 300);
        Requerido(e, f.CodigoEntidad, "el código de entidad", 100);

        if (f.TipoEntidadMedica.Length == 0) e.Add("Falta el tipo de entidad médica");
        else if (!tipos.Contains(f.TipoEntidadMedica)) e.Add($"El tipo de entidad '{f.TipoEntidadMedica}' no existe");

        if (f.CodigoAcreedor.Length == 0) e.Add("Falta el código de acreedor (obligatorio)");
        else if (f.CodigoAcreedor.Length > 20) e.Add("El código de acreedor excede 20 caracteres");
        else if (f.CodigoAcreedor.Any(char.IsWhiteSpace)) e.Add("El código de acreedor no debe tener espacios");

        Opcional(e, f.CodigoCorrentista, "el código de correntista", 20);
        Opcional(e, f.Direccion, "la dirección", 300);
        Opcional(e, f.Telefono, "el teléfono", 20);
        Opcional(e, f.Celular, "el celular", 20);

        if (f.Email.Length == 0) e.Add("Falta el correo");
        else if (f.Email.Length > 100) e.Add("El correo excede 100 caracteres");
        else if (!EmailRegex.IsMatch(f.Email)) e.Add("Correo con formato inválido");

        Requerido(e, f.Nombres, "los nombres", 100);
        Requerido(e, f.ApellidoPaterno, "el apellido paterno", 100);
        Opcional(e, f.ApellidoMaterno, "el apellido materno", 100);
        Opcional(e, f.NumeroDocumento, "el número de documento", 20);
        Opcional(e, f.CelularUsuario, "el celular del usuario", 10);
        Opcional(e, f.Cargo, "el cargo", 120);

        ValidarContacto(e, f.Contacto1, 1);
        ValidarContacto(e, f.Contacto2, 2);
        if (f.Contacto1.Email.Length > 0 &&
            string.Equals(f.Contacto1.Email, f.Contacto2.Email, StringComparison.OrdinalIgnoreCase))
            e.Add("Los contactos 1 y 2 tienen el mismo correo");

        return e;
    }

    private static void Requerido(List<string> errores, string valor, string nombre, int max)
    {
        if (valor.Length == 0) errores.Add($"Falta {nombre}");
        else if (valor.Length > max) errores.Add($"{Capitalizar(nombre)} excede {max} caracteres");
    }

    private static void Opcional(List<string> errores, string valor, string nombre, int max)
    {
        if (valor.Length > max) errores.Add($"{Capitalizar(nombre)} excede {max} caracteres");
    }

    private static string Capitalizar(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    /// <summary>
    /// Diferencias entre los datos guardados (o de la primera fila) y los de la fila actual.
    /// </summary>
    private static List<string> Diferencias(string? razonA, string? codigoA, string? acreedorA,
                                            string razonB, string codigoB, string acreedorB)
    {
        var dif = new List<string>();
        if (!Igual(codigoA, codigoB)) dif.Add($"código de entidad '{codigoB}' (guardado '{codigoA}')");
        if (!Igual(acreedorA, acreedorB)) dif.Add($"código de acreedor '{acreedorB}' (guardado '{acreedorA}')");
        if (!Igual(razonA, razonB)) dif.Add($"razón social '{razonB}' (guardada '{razonA}')");
        return dif;
    }

    private static bool Igual(string? a, string? b)
        => string.Equals((a ?? string.Empty).Trim(), (b ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase);

    // ───────────────────────── Creacion ─────────────────────────

    public async Task<List<CargaMasivaCompaniaFilaDto>> CrearAsync(List<CargaMasivaCompaniaFilaDto> filas, int idCreador)
    {
        // Se valida de nuevo: no se confia en el estado que envia el navegador
        var validadas = await ValidarAsync(filas);
        var idRol = await _repository.GetIdRolPorCodigoAsync(CodigoRol);

        foreach (var fila in validadas.Where(f => f.Estado == EstadoCargaMasiva.Lista || f.Estado == EstadoCargaMasiva.Advertencia))
        {
            try
            {
                var entidad = new EntidadMedica
                {
                    CodigoEntidad = fila.CodigoEntidad,
                    RazonSocial = fila.RazonSocial,
                    Ruc = fila.Ruc,
                    TipoEntidadMedica = fila.TipoEntidadMedica,
                    CodigoAcreedor = fila.CodigoAcreedor,
                    CodigoCorrentista = NullSiVacio(fila.CodigoCorrentista),
                    Direccion = NullSiVacio(fila.Direccion),
                    Telefono = NullSiVacio(fila.Telefono),
                    Celular = NullSiVacio(fila.Celular),
                    IdCreador = idCreador,
                    Activo = 1
                };

                var usuario = new Usuario
                {
                    TipoUsuario = "E",
                    Login = fila.Ruc,
                    // Clave inicial aleatoria que nadie conoce: las credenciales reales se generan al enviarlas
                    Password = BCrypt.Net.BCrypt.HashPassword(GenerarClaveAleatoria()),
                    Email = fila.Email,
                    NumeroDocumento = NullSiVacio(fila.NumeroDocumento),
                    Nombres = fila.Nombres,
                    ApellidoPaterno = fila.ApellidoPaterno,
                    ApellidoMaterno = NullSiVacio(fila.ApellidoMaterno),
                    Celular = NullSiVacio(fila.CelularUsuario),
                    Cargo = NullSiVacio(fila.Cargo),
                    IdRol = idRol,
                    IdCreador = idCreador,
                    Activo = 1,
                    FlagPasswordTemporal = 1
                };

                var contactos = ConstruirContactos(fila, idCreador);
                var (idEntidad, _) = await _repository.CrearCompaniaYUsuarioAsync(entidad, usuario, contactos);

                var advertencia = fila.Estado == EstadoCargaMasiva.Advertencia ? fila.Mensaje : string.Empty;
                Marcar(fila, EstadoCargaMasiva.Creada,
                    advertencia.Length > 0 ? advertencia.Replace("Se crea. ", "Creada. ") : "Creada");

                await RegistrarBitacoraAsync(idEntidad, fila, contactos.Count, idCreador);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Carga masiva: error al crear la compañia. Fila {Fila}, RUC {Ruc}", fila.Fila, fila.Ruc);
                Marcar(fila, EstadoCargaMasiva.Error, "Error inesperado al crear la compañía y el usuario (ver el log)");
            }
        }

        var creadas = validadas.Count(f => f.Estado == EstadoCargaMasiva.Creada);
        _logger.LogInformation("Carga masiva de companias: tanda de {Total} filas, creadas {Creadas}, usuario {IdUsuario}",
            validadas.Count, creadas, idCreador);

        return validadas;
    }

    private async Task RegistrarBitacoraAsync(int idEntidad, CargaMasivaCompaniaFilaDto fila, int totalContactos, int idCreador)
    {
        try
        {
            await _bitacoraService.CreateBitacoraAsync(new CreateBitacoraDto
            {
                Entidad = "SHM_ENTIDAD_MEDICA",
                IdEntidad = idEntidad,
                Accion = "CARGA_MASIVA",
                Descripcion = $"Carga masiva: compañía {fila.CodigoEntidad} (RUC {fila.Ruc}) y usuario creados. Contactos: {totalContactos}",
                FechaAccion = DateTime.Now
            }, idCreador);
        }
        catch (Exception ex)
        {
            // La bitacora no debe impedir la carga
            _logger.LogError(ex, "Carga masiva: no se pudo registrar la bitácora. RUC {Ruc}", fila.Ruc);
        }
    }

    private static string? NullSiVacio(string valor) => string.IsNullOrWhiteSpace(valor) ? null : valor;

    private static string GenerarClaveAleatoria()
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghjkmnpqrstuvwxyz23456789";
        var sb = new StringBuilder(LongitudClaveInicial);
        for (var i = 0; i < LongitudClaveInicial; i++)
            sb.Append(chars[RandomNumberGenerator.GetInt32(chars.Length)]);
        return sb.ToString();
    }
}
