using glebNehuelbutaInventario;
using glebNehuelbutaInventario.Abstractions;
using glebNehuelbutaInventario.Configuration;
using glebNehuelbutaInventario.Services;
using Serilog;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
    var builder = Host.CreateApplicationBuilder(args);

    var logDirectory = Path.Combine(AppContext.BaseDirectory, "Logs");
    Directory.CreateDirectory(logDirectory);
    var logFilePath = Path.Combine(logDirectory, "inventario-.log");

    builder.Configuration["Serilog:WriteTo:1:Args:path"] = logFilePath;

    builder.Services.AddSerilog((services, lc) => lc
        .ReadFrom.Configuration(builder.Configuration)
        .ReadFrom.Services(services));

    builder.Services.AddWindowsService(options =>
    {
        options.ServiceName = "GlebNehuelbutaInventarioService";
    });

    builder.Services.Configure<ExportSettings>(
        builder.Configuration.GetSection(ExportSettings.SectionName));

    builder.Services.Configure<EmailSettings>(
        builder.Configuration.GetSection(EmailSettings.SectionName));

    builder.Services.AddHttpClient("YoubimClient", client =>
    {
        client.Timeout = TimeSpan.FromMinutes(5);
    });

    builder.Services.AddSingleton<IEmailNotificationService, EmailNotificationService>();
    builder.Services.AddSingleton<IInventoryExportService, YoubimExportService>();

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
