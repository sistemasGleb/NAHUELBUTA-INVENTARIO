using System.Net.Http.Json;
using glebNehuelbutaInventario.Abstractions;
using glebNehuelbutaInventario.Configuration;
using glebNehuelbutaInventario.Models;
using Microsoft.Extensions.Options;

namespace glebNehuelbutaInventario.Services;

public class YoubimExportService(
    ILogger<YoubimExportService> logger,
    IHttpClientFactory httpClientFactory,
    IExcelConsolidationService consolidationService,
    IEmailNotificationService emailNotificationService,
    IOptions<ExportSettings> options) : IInventoryExportService
{
    private readonly ExportSettings _settings = options.Value;

    ////////////public async Task ExportAllBuildingsAsync(CancellationToken cancellationToken)
    ////////////{
    ////////////    if (_settings.BuildingIds.Count == 0)
    ////////////    {
    ////////////        logger.LogWarning("No hay BuildingIds configurados en appsettings.json.");
    ////////////        return;
    ////////////    }

    ////////////    logger.LogInformation("Iniciando exportación para {Count} edificios...", _settings.BuildingIds.Count);

    ////////////    var report = new ExportProcessReport { StartTime = DateTime.Now };
    ////////////    var downloadedFiles = new List<(int BuildingId, string FilePath)>();

    ////////////    try
    ////////////    {
    ////////////        var downloadDirectory = Path.Combine(_settings.OutputDirectory, "download");
    ////////////        Directory.CreateDirectory(downloadDirectory);

    ////////////        var client = httpClientFactory.CreateClient("YoubimClient");

    ////////////        client.DefaultRequestHeaders.Remove("x-auth-identifier");
    ////////////        client.DefaultRequestHeaders.Remove("x-auth-secret-key");

    ////////////        if (!string.IsNullOrWhiteSpace(_settings.AuthIdentifier))
    ////////////        {
    ////////////            client.DefaultRequestHeaders.Add("x-auth-identifier", _settings.AuthIdentifier);
    ////////////        }

    ////////////        if (!string.IsNullOrWhiteSpace(_settings.AuthSecretKey))
    ////////////        {
    ////////////            client.DefaultRequestHeaders.Add("x-auth-secret-key", _settings.AuthSecretKey);
    ////////////        }

    ////////////        // FASE 1: Descargar secuencialmente todos los edificios
    ////////////        for (int i = 0; i < _settings.BuildingIds.Count; i++)
    ////////////        {
    ////////////            if (cancellationToken.IsCancellationRequested) break;

    ////////////            var buildingId = _settings.BuildingIds[i];
    ////////////            var detail = new BuildingExecutionDetail { BuildingId = buildingId };
    ////////////            report.BuildingDetails.Add(detail);

    ////////////            var savedFilePath = await DownloadBuildingExcelAsync(client, buildingId, downloadDirectory, detail, cancellationToken);

    ////////////            if (!string.IsNullOrWhiteSpace(savedFilePath))
    ////////////            {
    ////////////                downloadedFiles.Add((buildingId, savedFilePath));
    ////////////            }

    ////////////            bool isLastItem = i == _settings.BuildingIds.Count - 1;
    ////////////            if (!isLastItem && _settings.DelayBetweenRequestsSeconds > 0)
    ////////////            {
    ////////////                logger.LogInformation("Esperando {Seconds}s antes de la siguiente petición...",
    ////////////                    _settings.DelayBetweenRequestsSeconds);

    ////////////                await Task.Delay(TimeSpan.FromSeconds(_settings.DelayBetweenRequestsSeconds), cancellationToken);
    ////////////            }
    ////////////        }

    ////////////        logger.LogInformation("Peticiones a la API finalizadas. Archivos descargados: {Downloaded}/{Expected}.",
    ////////////            downloadedFiles.Count, _settings.BuildingIds.Count);

    ////////////        // FASE 2: Consolidar una vez finalizadas todas las peticiones
    ////////////        if (downloadedFiles.Count > 0 && !cancellationToken.IsCancellationRequested)
    ////////////        {
    ////////////            await consolidationService.ConsolidateFilesAsync(downloadedFiles, report, cancellationToken);
    ////////////        }

    ////////////        logger.LogInformation("Proceso diario finalizado.");
    ////////////    }
    ////////////    catch (TaskCanceledException)
    ////////////    {
    ////////////        logger.LogWarning("Proceso cancelado por detención del servicio.");
    ////////////        report.GeneralErrorMessage = "El proceso fue cancelado por detención del servicio.";
    ////////////    }
    ////////////    catch (Exception ex)
    ////////////    {
    ////////////        logger.LogError(ex, "Ocurrió un error general durante la exportación.");
    ////////////        report.GeneralErrorMessage = ex.Message;
    ////////////    }
    ////////////    finally
    ////////////    {
    ////////////        report.EndTime = DateTime.Now;
    ////////////        if (!cancellationToken.IsCancellationRequested)
    ////////////        {
    ////////////            await emailNotificationService.SendProcessSummaryAsync(report, cancellationToken);
    ////////////        }
    ////////////    }
    ////////////}

    ////////////private async Task<string?> DownloadBuildingExcelAsync(
    ////////////    HttpClient client,
    ////////////    int buildingId,
    ////////////    string downloadDirectory,
    ////////////    BuildingExecutionDetail detail,
    ////////////    CancellationToken cancellationToken)
    ////////////{
    ////////////    try
    ////////////    {
    ////////////        logger.LogInformation("Solicitando exportación para BuildingId: {BuildingId}...", buildingId);

    ////////////        using var request = new HttpRequestMessage(HttpMethod.Post, _settings.ApiUrl)
    ////////////        {
    ////////////            Content = JsonContent.Create(new { buildingId })
    ////////////        };

    ////////////        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

    ////////////        if (!response.IsSuccessStatusCode)
    ////////////        {
    ////////////            var errorContent = await response.Content.ReadAsStringAsync(cancellationToken);
    ////////////            logger.LogError("Error HTTP {StatusCode} al exportar BuildingId {BuildingId}. Detalle: {Error}",
    ////////////                response.StatusCode, buildingId, errorContent);

    ////////////            detail.IsDownloaded = false;
    ////////////            detail.StatusMessage = $"Error API HTTP {(int)response.StatusCode} ({response.StatusCode})";
    ////////////            return null;
    ////////////        }

    ////////////        var serverFileName = response.Content.Headers.ContentDisposition?.FileName?.Trim('"');
    ////////////        var baseName = string.IsNullOrWhiteSpace(serverFileName)
    ////////////            ? "Inventario.xlsx"
    ////////////            : serverFileName;

    ////////////        var fileName = $"Building_{buildingId}_{DateTime.Now:yyyyMMdd_HHmmss}_{baseName}";
    ////////////        var fullPath = Path.Combine(downloadDirectory, fileName);

    ////////////        await using var contentStream = await response.Content.ReadAsStreamAsync(cancellationToken);
    ////////////        await using var fileStream = new FileStream(fullPath, FileMode.Create, FileAccess.Write, FileShare.None, 8192, true);
    ////////////        await contentStream.CopyToAsync(fileStream, cancellationToken);

    ////////////        detail.IsDownloaded = true;
    ////////////        detail.StatusMessage = "Descargado; pendiente de consolidación.";

    ////////////        logger.LogInformation("Archivo descargado en: {FullPath}", fullPath);
    ////////////        return fullPath;
    ////////////    }
    ////////////    catch (Exception ex) when (ex is not TaskCanceledException)
    ////////////    {
    ////////////        logger.LogError(ex, "Fallo al descargar el archivo para BuildingId {BuildingId}", buildingId);
    ////////////        detail.IsDownloaded = false;
    ////////////        detail.StatusMessage = $"Error de conexión: {ex.Message}";
    ////////////        return null;
    ////////////    }
    ////////////}

    private async Task<string?> DownloadBuildingsBatchAsync(HttpClient client, IReadOnlyCollection<int> buildingIds, string downloadDirectory, List<BuildingExecutionDetail> details, CancellationToken cancellationToken)
    {
        try
        {
            logger.LogInformation("Solicitando exportación a {Url} para {Count} edificios...",
                _settings.ApiUrl, buildingIds.Count);

            var payload = new { buildingIds };

            using var request = new HttpRequestMessage(HttpMethod.Post, _settings.ApiUrl)
            {
                Content = JsonContent.Create(payload)
            };

            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync(cancellationToken);
                logger.LogError("Error HTTP {StatusCode} al descargar el reporte. Detalle: {Error}",
                    response.StatusCode, errorContent);

                foreach (var detail in details)
                {
                    detail.IsDownloaded = false;
                    detail.StatusMessage = $"Error API HTTP {(int)response.StatusCode} ({response.StatusCode})";
                }
                return null;
            }
 
            var fileName = $"Inventario_{DateTime.Now:yyyyMMdd}.xlsx";
            var fullPath = Path.Combine(downloadDirectory, fileName);

            await using var contentStream = await response.Content.ReadAsStreamAsync(cancellationToken);
            await using var fileStream = new FileStream(fullPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);
            await contentStream.CopyToAsync(fileStream, cancellationToken);

            foreach (var detail in details)
            {
                detail.IsDownloaded = true;
                detail.StatusMessage = "Descargado correctamente.";
            }

            logger.LogInformation("Archivo guardado en: {FullPath}", fullPath);
            return fullPath;
        }
        catch (Exception ex) when (ex is not TaskCanceledException)
        {
            logger.LogError(ex, "Fallo de conexión al descargar el archivo.");
            foreach (var detail in details)
            {
                detail.IsDownloaded = false;
                detail.StatusMessage = $"Error de conexión: {ex.Message}";
            }
            return null;
        }
    }

    public async Task ExportListBuildingsAsync(CancellationToken cancellationToken)
    {
        if (_settings.BuildingIds == null || _settings.BuildingIds.Count == 0)
        {
            logger.LogWarning("No hay BuildingIds configurados en appsettings.json.");
            return;
        }

        logger.LogInformation("Iniciando descarga masiva para {Count} edificios: [{BuildingIds}]...", _settings.BuildingIds.Count, string.Join(", ", _settings.BuildingIds));

        var report = new ExportProcessReport { StartTime = DateTime.Now };

        var details = _settings.BuildingIds
            .Select(id => new BuildingExecutionDetail { BuildingId = id })
            .ToList();
        report.BuildingDetails.AddRange(details);

        try
        {
            var consolidateDir = Path.Combine(_settings.OutputDirectory, "consolidate");
            Directory.CreateDirectory(consolidateDir);

            var client = httpClientFactory.CreateClient("YoubimClient");

            client.DefaultRequestHeaders.Remove("x-auth-identifier");
            client.DefaultRequestHeaders.Remove("x-auth-secret-key");

            if (!string.IsNullOrWhiteSpace(_settings.AuthIdentifier))
            {
                client.DefaultRequestHeaders.Add("x-auth-identifier", _settings.AuthIdentifier);
            }

            if (!string.IsNullOrWhiteSpace(_settings.AuthSecretKey))
            {
                client.DefaultRequestHeaders.Add("x-auth-secret-key", _settings.AuthSecretKey);
            }

            var savedFilePath = await DownloadBuildingsBatchAsync(
                client,
                _settings.BuildingIds,
                consolidateDir,
                details,
                cancellationToken);

            if (!string.IsNullOrWhiteSpace(savedFilePath) && !cancellationToken.IsCancellationRequested)
            {
                logger.LogInformation("Descarga finalizada exitosamente: {FilePath}", savedFilePath);
            }

            logger.LogInformation("Proceso diario finalizado.");

        }
        catch (TaskCanceledException)
        {
            logger.LogWarning("Proceso cancelado por detención del servicio.");
            report.GeneralErrorMessage = "El proceso fue cancelado por detención del servicio.";
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ocurrió un error general durante la exportación.");
            report.GeneralErrorMessage = ex.Message;
        }
        finally
        {
            report.EndTime = DateTime.Now;
            if (!cancellationToken.IsCancellationRequested)
            {
                await emailNotificationService.SendProcessSummaryAsync(report, cancellationToken);
            }
        }
    }

}
 