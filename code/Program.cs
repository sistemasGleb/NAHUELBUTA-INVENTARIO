using glebNehuelbutaInventario;
using glebNehuelbutaInventario.Abstractions;
using glebNehuelbutaInventario.Configuration;
using glebNehuelbutaInventario.Services;
using Serilog;

// Logger inicial para capturar errores críticos durante el arranque del host
Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
    var builder = Host.CreateApplicationBuilder(args);

    // Resuelve la carpeta "Logs" dentro del directorio base donde reside el ejecutable del servicio
    var logDirectory = Path.Combine(AppContext.BaseDirectory, "Logs");
    Directory.CreateDirectory(logDirectory);
    var logFilePath = Path.Combine(logDirectory, "inventario-.log");

    // Sobrescribe dinámicamente la ruta del sink File de Serilog (índice 1 en WriteTo)
    builder.Configuration["Serilog:WriteTo:1:Args:path"] = logFilePath;

    // Configurar Serilog leyendo la sección "Serilog" de appsettings.json
    builder.Services.AddSerilog((services, lc) => lc
        .ReadFrom.Configuration(builder.Configuration)
        .ReadFrom.Services(services));

    // Soporte para ejecución como Servicio de Windows
    builder.Services.AddWindowsService(options =>
    {
        options.ServiceName = "GlebNehuelbutaInventarioService";
    });

    // Vincular secciones de configuración fuertemente tipadas
    builder.Services.Configure<ExportSettings>(
        builder.Configuration.GetSection(ExportSettings.SectionName));

    builder.Services.Configure<EmailSettings>(
        builder.Configuration.GetSection(EmailSettings.SectionName));

    // Configurar HttpClient con timeout extendido para descargas pesadas
    builder.Services.AddHttpClient("YoubimClient", client =>
    {
        client.Timeout = TimeSpan.FromMinutes(5);
    });

    // Registrar servicios de aplicación
    builder.Services.AddSingleton<IExcelConsolidationService, ExcelConsolidationService>();
    builder.Services.AddSingleton<IEmailNotificationService, EmailNotificationService>();
    builder.Services.AddSingleton<IInventoryExportService, YoubimExportService>();

    // Registrar el Worker principal
    builder.Services.AddHostedService<Worker>();

    var host = builder.Build();
    host.Run();
}
catch (Exception ex)
{
    Log.Fatal(ex, "El servicio glebNehuelbutaInventario falló inesperadamente al iniciar.");
}
finally
{
    Log.CloseAndFlush();
}
