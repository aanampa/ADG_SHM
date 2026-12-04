using NLog;
using NLog.Extensions.Logging;
using SHM.AppApplication.Services;
using SHM.AppDomain.Configurations;
using SHM.AppDomain.DTOs.SapApi;
using SHM.AppDomain.Interfaces.Repositories;
using SHM.AppDomain.Interfaces.Services;
using SHM.AppInfrastructure.Configurations;
using SHM.AppInfrastructure.Repositories;
using SHM.AppServicioPagos;

// Windows Service: sincronizacion de pagos con SAP y aviso de pago a las companias medicas.
// Tambien se puede ejecutar como consola (dotnet SHM.AppServicioPagos.dll) para pruebas.
// Como Windows Service el directorio de trabajo es System32: el nlog.config se busca SIEMPRE en la carpeta
// de la aplicacion. Si no esta, se usa una configuracion de emergencia para que siempre haya log.
var carpetaApp = AppContext.BaseDirectory;
var archivoNLog = Path.Combine(carpetaApp, "nlog.config");
var layoutLog = "${longdate}|${level:uppercase=true}|${logger}|${message} ${exception:format=tostring}";

var logger = File.Exists(archivoNLog)
    ? LogManager.Setup().LoadConfigurationFromFile(archivoNLog).GetCurrentClassLogger()
    : LogManager.Setup().LoadConfiguration(cfg =>
      {
          cfg.ForLogger("Microsoft.*").FilterMaxLevel(NLog.LogLevel.Info).WriteToNil(finalMinLevel: NLog.LogLevel.Off);
          cfg.ForLogger().FilterMinLevel(NLog.LogLevel.Info)
              .WriteToFile(Path.Combine(carpetaApp, "Logs", "ServicioPagos_${date:format=yyyyMMdd}.txt"), layoutLog)
              .WriteToConsole(layoutLog);
      }).GetCurrentClassLogger();

try
{
    logger.Info("Iniciando SHM.ServicioPagos. Carpeta de la aplicacion: {Carpeta}. nlog.config: {NLog}",
        carpetaApp, File.Exists(archivoNLog) ? "encontrado" : "NO encontrado (se usa configuracion de emergencia)");
    logger.Info("Carpeta de logs: {Logs} (alterna: {Alterna})",
        Path.Combine(carpetaApp, "Logs"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "SHM", "ServicioPagos", "Logs"));

    // Mismo formato numerico y de fecha que los portales, sin depender del idioma del servidor
    var cultura = new System.Globalization.CultureInfo("en-US");
    System.Globalization.CultureInfo.DefaultThreadCurrentCulture = cultura;
    System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = cultura;

    // Como Windows Service el directorio de trabajo es System32: se fija la carpeta de la aplicacion
    var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
    {
        Args = args,
        ContentRootPath = AppContext.BaseDirectory
    });

    var instancia = (builder.Configuration["AppSettings:InstanceName"] ?? "").Trim();
    logger.Info("Ambiente (InstanceName): {Instancia}. Avisos de pago a companias: {Modo}",
        string.IsNullOrEmpty(instancia) ? "(vacio)" : instancia,
        string.Equals(instancia, "PROD", StringComparison.OrdinalIgnoreCase) ? "REALES" : "a correos demo (AppSettings:EmailsDemo)");

    builder.Services.AddWindowsService(options => options.ServiceName = "SHM.ServicioPagos");

    builder.Logging.ClearProviders();
    builder.Logging.AddNLog();

    // Infraestructura
    builder.Services.AddSingleton<DatabaseConfig>();
    builder.Services.AddScoped<IProduccionRepository, ProduccionRepository>();
    builder.Services.AddScoped<IUsuarioRepository, UsuarioRepository>();
    builder.Services.AddScoped<IEntidadContactoRepository, EntidadContactoRepository>();
    builder.Services.AddScoped<IEmailLogRepository, EmailLogRepository>();
    builder.Services.AddScoped<IParametroRepository, ParametroRepository>();
    builder.Services.AddScoped<IPagoSincronizacionRepository, PagoSincronizacionRepository>();
    builder.Services.AddScoped<IProduccionPagoRepository, ProduccionPagoRepository>();
    builder.Services.AddScoped<IOrdenPagoRepository, OrdenPagoRepository>();
    builder.Services.AddScoped<IBitacoraRepository, BitacoraRepository>();

    // Aplicacion
    builder.Services.AddScoped<IParametroService, ParametroService>();
    builder.Services.AddScoped<IBitacoraService, BitacoraService>();
    builder.Services.AddScoped<IPagoBitacoraService, PagoBitacoraService>();
    builder.Services.AddScoped<IAvisoPagoService, AvisoPagoService>();
    builder.Services.Configure<SmtpSettings>(builder.Configuration.GetSection("SmtpSettings"));
    builder.Services.AddScoped<IEmailService, EmailService>();
    builder.Services.AddScoped<ISincronizacionPagosService, SincronizacionPagosService>();

    // SAP
    builder.Services.Configure<SapApiSettings>(builder.Configuration.GetSection("SapApi"));
    builder.Services.AddHttpClient<ISapApiService, SapApiService>()
        .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
        {
            ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
        });

    builder.Services.AddHostedService<PagosWorker>();

    var host = builder.Build();
    host.Run();
}
catch (Exception ex)
{
    logger.Fatal(ex, "SHM.ServicioPagos se detuvo por un error");
    throw;
}
finally
{
    LogManager.Shutdown();
}
