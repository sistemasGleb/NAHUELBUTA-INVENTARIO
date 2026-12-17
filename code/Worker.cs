using glebNehuelbutaInventario.Abstractions;
using glebNehuelbutaInventario.Configuration;
using Microsoft.Extensions.Options;

namespace glebNehuelbutaInventario;

public class Worker(
    ILogger<Worker> logger,
    IInventoryExportService exportService,
    IOptions<ExportSettings> options) : BackgroundService
{
    private readonly ExportSettings _settings = options.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Servicio glebNehuelbutaInventario iniciado.");

        if (_settings.RunImmediately)
        {
            logger.LogWarning("Modo prueba activo (RunImmediately = true). Ejecutando exportación inmediata...");
            await exportService.ExportListBuildingsAsync(stoppingToken);
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            var delay = CalculateDelayUntilNextRun();
            logger.LogInformation("Próxima ejecución programada en: {Delay} (Hora objetivo: {Time})",
                delay, _settings.ExecutionTime);

            try
            {
                await Task.Delay(delay, stoppingToken);
            }
            catch (TaskCanceledException)
            {
                break;
            }

            await exportService.ExportListBuildingsAsync(stoppingToken);
        }
    }

    private TimeSpan CalculateDelayUntilNextRun()
    {
        if (!TimeOnly.TryParse(_settings.ExecutionTime, out var targetTime))
        {
            logger.LogWarning("Formato de hora inválido en configuración ('{Time}'). Usando 00:00 por defecto.",
                _settings.ExecutionTime);
            targetTime = new TimeOnly(0, 0);
        }

        var now = DateTime.Now;
        var nextRun = now.Date.Add(targetTime.ToTimeSpan());

        if (nextRun <= now)
        {
            nextRun = nextRun.AddDays(1);
        }

        return nextRun - now;
    }
}
